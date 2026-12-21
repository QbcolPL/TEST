using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Rozkazy OPORD w pliku projektu .fthproj (etap 1 modułu OPORD). Do etapu 1 rozkaz żył tylko w
    /// %LOCALAPPDATA%\FieldTakHub\opord_&lt;strona&gt;.json, wspólny dla wszystkich projektów: otwarcie innego projektu
    /// zostawiało stary rozkaz, a plik projektu przeniesiony na inny komputer przychodził bez rozkazu.
    /// Teraz rozkazy wszystkich stron są w polu „opord” projektu — w pliku .fthproj i w autozapisie sesji:
    /// <code>"opord": { "format": 1, "sides": [ rozkaz strony, … ], "images": { "&lt;sha256&gt;": { "mime", "data" } } }</code>
    /// Rozkaz strony ma te same pola co opord.json w paczce. Obrazy map z Załącznika 3 leżą raz, pod skrótem treści —
    /// dzień trzyma tylko skrót (kopia dnia nie podwaja obrazu w pliku).
    /// </summary>
    internal static class OpordProjectStore
    {
        public const string JsonKey = "opord";
        public const int FormatVersion = 1;

        private sealed record StoredImage(string Mime, string Base64, int Bytes);

        private static readonly Dictionary<string, StoredImage> Images = new Dictionary<string, StoredImage>(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<string, string> Stamps = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<FactionProfileModel, string> SideKeys = new Dictionary<FactionProfileModel, string>();

        /// <summary>
        /// Ostatnio wydany rozkaz każdej strony (kopia z OpordFrago.Snapshot) — z nim porównuje „Wydaj FRAGO”. W projekcie
        /// w polu „opord.issued” (nazwa strony → kopia), poza rozkazem strony, więc nie trafia do opord.json w paczce.
        /// </summary>
        private static readonly Dictionary<string, JsonObject> Issued = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Rozkazy zastąpione (otwarty projekt, nowy projekt, przywrócona sesja) — ekran rysuje się od nowa.</summary>
        internal static event Action? Replaced;

        // ------------------------------------------------------------------ zapis w projekcie

        /// <summary>Pole „opord” projektu: rozkaz każdej strony z karty generatora paczek (strona bez rozkazu dostaje nowy).</summary>
        public static JsonObject ToProjectJson()
        {
            var sides = new JsonArray();
            var usedImages = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var fac in TacticalConfigPanel.GetInternalFactionsList())
            {
                string name = (fac?.Name ?? "").Trim();
                if (fac == null || name.Length == 0) continue;
                SideKeys.TryAdd(fac, name);
                if (sides.OfType<JsonObject>().Any(n => string.Equals(n["TargetFaction"]?.ToString(), name, StringComparison.OrdinalIgnoreCase)))
                    continue;

                var model = OpordBuilderManager.GetOrCreateModel(name);
                if (JsonSerializer.SerializeToNode(model) is not JsonObject node) continue;
                RememberStamp(name, node);
                sides.Add(node);
                foreach (var day in model.Days)
                    if (!string.IsNullOrEmpty(day.Annex3MapImageId)) usedImages.Add(day.Annex3MapImageId);
            }

            var images = new JsonObject();
            foreach (string id in usedImages)
            {
                if (Images.TryGetValue(id, out var image))
                    images[id] = new JsonObject { ["mime"] = image.Mime, ["data"] = image.Base64 };
            }

            // Wydane rozkazy (FRAGO) tylko stron, które są w projekcie.
            var issued = new JsonObject();
            foreach (var side in sides.OfType<JsonObject>())
            {
                string name = Text(side[nameof(OpordParagraphModel.TargetFaction)]).Trim();
                if (name.Length == 0 || issued.ContainsKey(name) || !Issued.TryGetValue(name, out var snapshot)) continue;
                issued[name] = snapshot.DeepClone();
            }
            return new JsonObject { ["format"] = FormatVersion, ["sides"] = sides, ["images"] = images, ["issued"] = issued };
        }

        /// <summary>Pole „opord” pustego projektu (nowy projekt) — bez szukania dawnych rozkazów.</summary>
        public static JsonObject EmptyProjectJson() =>
            new JsonObject { ["format"] = FormatVersion, ["sides"] = new JsonArray(), ["images"] = new JsonObject(), ["issued"] = new JsonObject() };

        // ------------------------------------------------------------------ wydany rozkaz (FRAGO)

        /// <summary>Kopia ostatnio wydanego rozkazu strony (paczka 2.2). Null — Builder nie zna jeszcze wydanego rozkazu tej strony.</summary>
        public static JsonObject? IssuedSnapshot(string? sideName)
        {
            string key = (sideName ?? "").Trim();
            return key.Length > 0 && Issued.TryGetValue(key, out var snapshot) ? (JsonObject)snapshot.DeepClone() : null;
        }

        /// <summary>Zapamiętuje wydany rozkaz strony (budowa paczki przed pierwszym FRAGO, każde FRAGO). Null — zapomina.</summary>
        public static void SetIssued(string? sideName, JsonObject? snapshot)
        {
            string key = (sideName ?? "").Trim();
            if (key.Length == 0) return;
            if (snapshot == null) Issued.Remove(key);
            else Issued[key] = (JsonObject)snapshot.DeepClone();
        }

        // ------------------------------------------------------------------ odczyt z projektu

        /// <summary>
        /// Rozkazy z otwieranego projektu albo z autozapisu sesji. Projekt bez pola „opord” (zapisany przed etapem 1) dostaje
        /// dawne rozkazy z %LOCALAPPDATA%\FieldTakHub\opord_*.json — te same, które widział wtedy każdy projekt. Builder
        /// tych plików już nie zapisuje, więc odczyt daje zawsze to samo (otwarcie projektu stosuje stan projektu dwa razy:
        /// wprost i przez autozapis sesji).
        /// </summary>
        public static void ReadFrom(JsonObject? root)
        {
            if (root == null) return;
            SideKeys.Clear();
            Images.Clear();
            Issued.Clear();

            var models = new List<OpordParagraphModel>();
            if (root[JsonKey] is JsonObject opord)
            {
                if (opord["issued"] is JsonObject issued)
                {
                    foreach (var entry in issued)
                    {
                        string name = (entry.Key ?? "").Trim();
                        if (name.Length > 0 && entry.Value is JsonObject snapshot) Issued[name] = (JsonObject)snapshot.DeepClone();
                    }
                }
                if (opord["images"] is JsonObject images)
                {
                    foreach (var entry in images)
                    {
                        if (entry.Value is not JsonObject image || !IsImageId(entry.Key)) continue;
                        string data = Text(image["data"]);
                        if (data.Length == 0) continue;
                        string mime = Text(image["mime"]);
                        Images[entry.Key] = new StoredImage(mime.Length == 0 ? "image/png" : mime, data, data.Length / 4 * 3);
                    }
                }
                if (opord["sides"] is JsonArray sides)
                {
                    foreach (var node in sides.OfType<JsonObject>())
                    {
                        var model = ReadSide(node);
                        if (model != null) models.Add(model);
                    }
                }
            }
            else
            {
                models.AddRange(ReadLegacyAppDataFiles());
            }

            OpordBuilderManager.ReplaceModels(models);
            RefreshStamps();
            Replaced?.Invoke();
        }

        /// <summary>Nowy projekt: bez rozkazów i obrazów. Dawne kopie rozkazów Buildera w source\factions\ znikają z paczek.</summary>
        public static void Reset(Window? win)
        {
            SideKeys.Clear();
            Images.Clear();
            Issued.Clear();
            OpordBuilderManager.ClearModels();
            RefreshStamps();
            RemoveLegacySourceCopies(win);
            Replaced?.Invoke();
        }

        internal static OpordParagraphModel? ReadSide(JsonObject node)
        {
            OpordParagraphModel? model;
            try { model = node.Deserialize<OpordParagraphModel>(); }
            catch (Exception) { return null; }
            if (model == null || string.IsNullOrWhiteSpace(model.TargetFaction)) return null;

            // Dzień z bardzo starego pliku bez tabel dostaje tabele nowego dnia; pusta tabela zapisana w pliku zostaje pusta.
            if (node["Days"] is JsonArray days && model.Days != null)
            {
                for (int i = 0; i < days.Count && i < model.Days.Count; i++)
                {
                    if (days[i] is not JsonObject dayNode || model.Days[i] == null) continue;
                    if (!dayNode.ContainsKey(nameof(OpordDayPlanModel.SquadRoster))) model.Days[i].SquadRoster = OpordSamples.DefaultRoster();
                    if (!dayNode.ContainsKey(nameof(OpordDayPlanModel.CustomRolesAnnex))) model.Days[i].CustomRolesAnnex = OpordBuilderManager.DefaultRolesAnnex();
                    if (!dayNode.ContainsKey(nameof(OpordDayPlanModel.CodewordsTable))) model.Days[i].CodewordsTable = OpordSamples.DefaultCodewords();
                }
                model.Days.RemoveAll(d => d == null);
            }
            return model;
        }

        /// <summary>Dawne rozkazy opord_&lt;strona&gt;.json z %LOCALAPPDATA%\FieldTakHub (tylko odczyt — pliki zostają na miejscu).</summary>
        private static List<OpordParagraphModel> ReadLegacyAppDataFiles()
        {
            var models = new List<OpordParagraphModel>();
            try
            {
                string appData = AppDataFolder();
                if (!Directory.Exists(appData)) return models;
                foreach (string file in Directory.GetFiles(appData, "opord_*.json", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        if (JsonNode.Parse(File.ReadAllText(file, Encoding.UTF8)) is JsonObject node && ReadSide(node) is OpordParagraphModel model)
                            models.Add(model);
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            return models;
        }

        /// <summary>
        /// Kopie rozkazu, które Builder zapisywał do etapu 1 w source\factions\&lt;strona&gt;\ (opord_&lt;strona&gt;.json
        /// i OPORD_&lt;STRONA&gt;.html). Trafiały do paczki strony jako drugi, nieaktualny rozkaz i liczyły się w „Pliki strony”.
        /// Inne pliki z „opord” w nazwie zostają.
        /// </summary>
        public static int RemoveLegacySourceCopies(Window? win)
        {
            int removed = 0;
            try
            {
                string factions = Path.Combine(TacticalConfigPanel.GetPrimarySourceDirectory(win), "factions");
                if (!Directory.Exists(factions)) return 0;
                foreach (string folder in Directory.GetDirectories(factions))
                {
                    string slug = Path.GetFileName(folder);
                    foreach (string name in new[] { "opord_" + slug + ".json", "OPORD_" + slug.ToUpperInvariant() + ".html" })
                    {
                        string? actual = Directory.GetFiles(folder).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase));
                        if (actual == null) continue;
                        try { File.Delete(actual); removed++; } catch (Exception) { }
                    }
                }
            }
            catch (Exception) { }
            return removed;
        }

        // ------------------------------------------------------------------ zmiana nazwy strony

        /// <summary>
        /// Karta strony zmieniła nazwę (każdy znak w polu nazwy). Rozkaz przechodzi pod nową nazwę, o ile nie nosi jej
        /// inna strona — wtedy czeka pod ostatnią własną nazwą, aż nazwy znów będą różne.
        /// </summary>
        public static void RenameSide(FactionProfileModel? side, string? oldName)
        {
            if (side == null) return;
            string newName = (side.Name ?? "").Trim();
            string key = SideKeys.TryGetValue(side, out string? known) ? known : (oldName ?? "").Trim();
            if (newName.Length == 0 || key.Length == 0) return;
            if (string.Equals(key, newName, StringComparison.Ordinal)) { SideKeys[side] = newName; return; }

            bool usedByOther = TacticalConfigPanel.GetInternalFactionsList()
                .Any(f => !ReferenceEquals(f, side) && string.Equals((f?.Name ?? "").Trim(), newName, StringComparison.OrdinalIgnoreCase));
            if (usedByOther) return;

            if (OpordBuilderManager.RenameModel(key, newName))
            {
                Stamps.TryRemove(key, out _);
                if (Issued.Remove(key, out var issued)) Issued[newName] = issued;
                var model = OpordBuilderManager.AllModels.FirstOrDefault(m => string.Equals(m.TargetFaction, newName, StringComparison.OrdinalIgnoreCase));
                if (model != null) RefreshStamp(model);
                OpordView.Refresh();
            }
            SideKeys[side] = newName;
        }

        // ------------------------------------------------------------------ obrazy Załącznika 3

        /// <summary>Obraz mapy pod skrótem treści (ten sam obraz w kilku dniach leży w projekcie raz).</summary>
        public static string AddImage(byte[] bytes, string mime)
        {
            if (bytes == null || bytes.Length == 0) return "";
            string id = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (!Images.ContainsKey(id))
                Images[id] = new StoredImage(string.IsNullOrWhiteSpace(mime) ? "image/png" : mime, Convert.ToBase64String(bytes), bytes.Length);
            return id;
        }

        public static bool TryGetImage(string? id, out string mime, out string base64)
        {
            mime = "";
            base64 = "";
            if (string.IsNullOrEmpty(id) || !Images.TryGetValue(id, out var image)) return false;
            mime = image.Mime;
            base64 = image.Base64;
            return true;
        }

        public static byte[]? ImageBytes(string? id)
        {
            if (!TryGetImage(id, out _, out string base64)) return null;
            try { return Convert.FromBase64String(base64); }
            catch (Exception) { return null; }
        }

        private static bool IsImageId(string id) =>
            !string.IsNullOrEmpty(id) && id.Length == 64 && id.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        // ------------------------------------------------------------------ znacznik rozkazu w skrócie wejścia paczki

        /// <summary>
        /// Znacznik treści rozkazu strony w skrócie wejścia paczki (etap 5 modułu 1): ta sama treść — ten sam znacznik, także
        /// po ponownym uruchomieniu. Bez dnia otwartego na ekranie (przełączenie dnia nie zmienia paczki). „-” — brak rozkazu.
        /// Czytany także w wątku budowania paczek, dlatego w ConcurrentDictionary.
        /// </summary>
        public static string Stamp(string? sideName)
        {
            string key = (sideName ?? "").Trim();
            return key.Length > 0 && Stamps.TryGetValue(key, out string? stamp) ? stamp : "-";
        }

        public static void RefreshStamps()
        {
            var current = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var model in OpordBuilderManager.AllModels.ToList())
            {
                current.Add(model.TargetFaction);
                RefreshStamp(model);
            }
            foreach (string key in Stamps.Keys.ToList())
                if (!current.Contains(key)) Stamps.TryRemove(key, out _);
        }

        public static void RefreshStamp(OpordParagraphModel? model)
        {
            if (model == null || string.IsNullOrWhiteSpace(model.TargetFaction)) return;
            if (JsonSerializer.SerializeToNode(model) is JsonObject node) RememberStamp(model.TargetFaction, node);
        }

        /// <summary>Znacznik treści rozkazu strony (bez dnia otwartego na ekranie).</summary>
        internal static string StampOf(OpordParagraphModel model) =>
            JsonSerializer.SerializeToNode(model) is JsonObject node ? StampOf(node) : "-";

        private static string StampOf(JsonObject node)
        {
            if (node.DeepClone() is not JsonObject copy) return "-";
            copy.Remove(nameof(OpordParagraphModel.ActiveDayIndex));
            // Pola dodane później (FRAGO, elementy na ptaszek) w stanie domyślnym nie zmieniają znacznika — paczka
            // zbudowana starszym Builderem z tego samego rozkazu zostaje aktualna.
            if (copy[nameof(OpordParagraphModel.Frago)] == null) copy.Remove(nameof(OpordParagraphModel.Frago));
            if (copy[nameof(OpordParagraphModel.HiddenItems)] is JsonArray { Count: 0 }) copy.Remove(nameof(OpordParagraphModel.HiddenItems));
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(copy.ToJsonString()));
            return "sha256:" + Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static void RememberStamp(string sideName, JsonObject node) => Stamps[sideName.Trim()] = StampOf(node);

        // ------------------------------------------------------------------ pomocnicze

        private static string AppDataFolder() =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FieldTakHub");

        private static string Text(JsonNode? node)
        {
            try { return node is JsonValue value && value.TryGetValue(out string? text) && text != null ? text : ""; }
            catch (Exception) { return ""; }
        }
    }
}
