#pragma warning disable CS0414, CS0649, CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8619, CS8625
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FieldTakHub.Builder.Services
{
    internal sealed class CleanVoiceChannelItem
    {
        public string RoleName { get; set; } = "";
        public string BandType { get; set; } = "PMR";
        public string FreqMhz { get; set; } = "";
        public string ToneOrCode { get; set; } = "";
    }

    internal sealed class RequiredApkRequirementModel
    {
        public string Role { get; set; } = "ATAK-CIV"; // ATAK-CIV | MESHTASTIC | PLUGIN
        public string PackageName { get; set; } = "com.atakmap.app.civ";
        public string DisplayName { get; set; } = "ATAK-CIV";
        public string RequiredVersion { get; set; } = "";
        public string BundledZipPath { get; set; } = "";
        public string Sha256Short { get; set; } = "";
        public long FileSizeBytes { get; set; }
    }

    internal sealed class CleanFactionProfileModel
    {
        public string Name { get; set; } = "BLUFOR";
        public string ColorHex { get; set; } = "#2684FF";
        public string ChannelName { get; set; } = "BLUFOR-MESH";
        public string Psk { get; set; } = "";
        public string ChannelUrl { get; set; } = "";
        public string LoraRegion { get; set; } = "EU_868";
        public string LoraModemPreset { get; set; } = "SHORT_FAST";
        public int HopLimit { get; set; } = 3;
        public string OtsHost { get; set; } = "";
        public string EnrollmentUri { get; set; } = "";
        public string EmergencyPhone { get; set; } = "";
        public string PliProfile { get; set; } = "ConstRateUnreliable";
        public string MeshProfile { get; set; } = "StationaryMesh";
        public List<CleanVoiceChannelItem> VoiceChannels { get; set; } = new List<CleanVoiceChannelItem>();
    }

    internal sealed class CleanWorkspaceSnapshot
    {
        public string EventName { get; set; } = "NOWA OPERACJA";
        public List<CleanFactionProfileModel> Factions { get; set; } = new List<CleanFactionProfileModel>();
    }

    internal static class CleanFactionPackageEngine
    {
        private static volatile TcpListener _pcHotspotListener;
        private static volatile bool _pcServerRunning;
        private static int _pcServerPort = 8766;
        // Czytany z wątków serwera HTTP, zapisywany z wątku UI przy budowie paczek – stąd ConcurrentDictionary.
        private static readonly ConcurrentDictionary<string, string> ServedFtakPathsByFaction = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Adresy paczek i rozkazów w sieci Wi-Fi: losowy token strony zamiast jej nazwy, którą każdy mógł zgadnąć (etap 1).
        private static readonly Shell.LanShareTokens LanTokens = new Shell.LanShareTokens();
        private static Window _lastWinRef;

        // =========================================================================
        // 1. BUDOWANIE PACZEK .FTAK v3.0 (JEDNA STRONA = JEDEN FOLDER out/<STRONA>/)
        // =========================================================================
        public static async Task<string> BuildIsolatedFactionPackagesAsync(
            Window win,
            string onlyFactionName,
            bool openDistributionAfter,
            Action<string> onStatusUpdated = null,
            bool openFolderAfter = true)
        {
            _lastWinRef = win;
            try
            {
                // Upewnij się, że wspólny folder source/ ma strukturę (apk, plugins, datapackage, maps, certs, factions)
                BuilderCoreSidebarAndProjectEngine.EnsureUnifiedSourceDirectoryStructure(win);

                // Rozkaz OPORD każdej strony powstaje przed zapisem na dysk: plik rozkazu nowej strony w source\factions\
                // jest od razu w paczce i w jej skrócie wejścia, a nie dopiero po następnym zapisie projektu.
                foreach (var side in TacticalConfigPanel.GetConfiguredFactions())
                    OpordBuilderManager.GetOrCreateModel(side.Name);

                // Zapisz aktualny stan wszystkich rozkazów OPORD do folderów frakcji
                OpordBuilderManager.SaveAllOpordsToDisk(win);

                // Paczki powstają z tego, co jest na ekranie (ten sam stan, który zapisuje autozapis),
                // a nie z pliku projektu na dysku — patrz WorkspaceSnapshotSpec.
                var snapshot = ExtractWorkspaceSnapshot(win);
                string eventName = snapshot.EventName;
                string sourceDir = TacticalConfigPanel.GetPrimarySourceDirectory(win);
                string outBaseDir = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(sourceDir)) ?? AppDomain.CurrentDomain.BaseDirectory;
                string outRootDir = Path.Combine(outBaseDir, "out");
                Directory.CreateDirectory(outRootDir);

                // Wyczyść wszystkie stare, niepotrzebne podfoldery w out/ (np. release_factions, temp, staging, work)
                PurgeLegacyOutputFolders(outRootDir, snapshot.Factions.Select(f => TacticalConfigPanel.SanitizeFileName(f.Name)).ToList());

                var targetFactions = snapshot.Factions;
                if (!string.IsNullOrWhiteSpace(onlyFactionName))
                {
                    var filtered = targetFactions
                        .Where(f => f.Name.Equals(onlyFactionName.Trim(), StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (filtered.Count > 0) targetFactions = filtered;
                }

                if (targetFactions.Count == 0)
                {
                    onStatusUpdated?.Invoke(BuilderI18n.T("⚠️ Brak skonfigurowanych stron konfliktu!", "⚠️ No factions configured!"));
                    return "";
                }

                if (!ConfirmSideProblems(win, targetFactions, onStatusUpdated))
                    return "";

                string lastBuiltFtakPath = "";
                string lastBuiltFactionFolder = "";
                CleanFactionProfileModel lastBuiltFaction = null;
                int builtCount = 0;
                string signedFingerprint = null;
                string signingProblem = null;

                // Skrót ustawień i plików, z których powstaje paczka strony (etap 5) — po nim karta „Paczki stron” pozna,
                // że paczka jest nieaktualna. Ustawienia z ekranu (wątek UI), pliki z folderu source — w tle, raz dla wszystkich stron.
                var settingsTexts = TacticalConfigPanel.PackageSettingsTexts(win);

                await Task.Run(() =>
                {
                    // Klucz organizatora do podpisu paczek (etap 4). Bez klucza paczki powstają jak dawniej — bez podpisu.
                    PackageSigner signer = PackageSigner.TryCreate(out string signerProblem);
                    if (signer == null) signingProblem = signerProblem;
                    var sourceFiles = TacticalConfigPanel.ListSourceFiles(sourceDir);

                    foreach (var fac in targetFactions)
                    {
                        string safeEv = TacticalConfigPanel.SanitizeFileName(eventName);
                        string safeFac = TacticalConfigPanel.SanitizeFileName(fac.Name).ToUpperInvariant();

                        // ZASADA: JEDNA STRONA = JEDEN FOLDER WYJŚCIOWY -> out/<STRONA>/
                        string factionOutDir = Path.Combine(outRootDir, safeFac);
                        Directory.CreateDirectory(factionOutDir);

                        // Usuń stare pliki .ftak w folderze tej strony przed zapisem nowej wersji
                        foreach (string oldFtak in Directory.GetFiles(factionOutDir, "*.ftak", SearchOption.TopDirectoryOnly))
                        {
                            try { File.Delete(oldFtak); } catch { }
                        }

                        string ftakPath = Path.Combine(factionOutDir, safeEv + "_" + safeFac + ".ftak");

                        // Zapisz w tym samym folderze wyjściowym strony również samodzielny rozkaz OPORD (HTML + JSON)
                        var opordModel = OpordBuilderManager.GetOrCreateModel(fac.Name);
                        string opordHtml = OpordBuilderManager.GeneratePrintableOpordHtml(win, fac.Name, opordModel);
                        string opordJson = JsonSerializer.Serialize(opordModel, new JsonSerializerOptions { WriteIndented = true });
                        File.WriteAllText(Path.Combine(factionOutDir, "OPORD_" + safeFac + ".html"), opordHtml, Encoding.UTF8);
                        File.WriteAllText(Path.Combine(factionOutDir, "opord_" + safeFac.ToLowerInvariant() + ".json"), opordJson, Encoding.UTF8);

                        string buildInput = TacticalConfigPanel.PackageInputFingerprint(settingsTexts, fac.Name, sourceFiles);
                        var buildRes = WriteSingleAuditedFactionFtakArchive(ftakPath, eventName, fac, sourceDir, opordModel, opordHtml, opordJson, signer, buildInput);
                        ServedFtakPathsByFaction[fac.Name] = ftakPath;
                        lastBuiltFtakPath = ftakPath;
                        lastBuiltFactionFolder = factionOutDir;
                        lastBuiltFaction = fac;
                        builtCount++;
                        if (buildRes.Fingerprint != null) signedFingerprint = buildRes.Fingerprint;
                        if (!string.IsNullOrEmpty(buildRes.SignProblem)) signingProblem ??= buildRes.SignProblem;
                    }
                });

                // Serwer Wi-Fi (jeśli działa) wydaje od razu nowe paczki — także po zmianie nazwy strony.
                SyncLanTokens();
                RegisterExistingPackages(win);
                _ = PackageSigningView.RefreshAsync(win);

                if (lastBuiltFaction != null)
                {
                    string packageRelative = "out\\" + TacticalConfigPanel.SanitizeFileName(lastBuiltFaction.Name).ToUpperInvariant() + "\\" + Path.GetFileName(lastBuiltFtakPath);
                    onStatusUpdated?.Invoke(Shell.BuildResultSpec.Message(builtCount, lastBuiltFaction.Name, packageRelative,
                        signingProblem == null ? signedFingerprint : null, BuilderShell.IsEnglish));
                }

                if (signingProblem != null && lastBuiltFaction != null)
                {
                    // Paczki da się rozdać i bez podpisu (telefon pokaże „BEZ PODPISU”), ale organizator musi o tym wiedzieć.
                    MessageBox.Show(win,
                        BuilderI18n.T("Paczki zbudowano BEZ PODPISU — telefon pokaże przy nich „BEZ PODPISU”.\n\nPowód: ",
                                      "The packages were built WITHOUT A SIGNATURE — the phone will mark them “UNSIGNED”.\n\nReason: ") + signingProblem,
                        "Field TAK Hub Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                if (openDistributionAfter && lastBuiltFaction != null)
                {
                    // Okno „Rozdaj paczkę” (etap 2) zamiast kodu QR samej ostatniej strony. Serwer Wi-Fi włącza się w oknie.
                    PackageDistributionWindow.Show(win, targetFactions[0].Name);
                }
                else if (openFolderAfter && !string.IsNullOrEmpty(lastBuiltFactionFolder) && Directory.Exists(lastBuiltFactionFolder))
                {
                    TacticalConfigPanel.TryOpenFolderInExplorer(lastBuiltFactionFolder);
                }

                return lastBuiltFtakPath;
            }
            catch (Exception ex)
            {
                onStatusUpdated?.Invoke("⚠️ Błąd budowy .FTAK: " + ex.Message);
                return "";
            }
        }

        /// <summary>
        /// Uwagi do ustawień stron przed budowaniem (te same reguły co karta „Gotowość”). Błąd blokujący —
        /// np. dwie strony z tą samą nazwą, które nadpisałyby sobie paczki — przerywa budowanie. Pozostałe uwagi
        /// (np. brak klucza kanału: paczka dostałaby publiczny klucz Meshtastic) — pytanie, czy budować mimo to.
        /// </summary>
        private static bool ConfirmSideProblems(Window win, List<CleanFactionProfileModel> factions, Action<string> onStatusUpdated)
        {
            bool english = string.Equals(BuilderI18n.CurrentLang, "EN", StringComparison.OrdinalIgnoreCase);
            var problems = Shell.SideSettingsSpec.Check(factions.Select(f => new Shell.SideSettings(
                f.Name ?? "", f.Psk ?? "", f.OtsHost ?? "", f.EnrollmentUri ?? "", f.ChannelUrl ?? "", f.ChannelName ?? "")), english);
            if (problems.Count == 0) return true;

            string lines = string.Join("\n", problems.Take(10).Select(p => "• " + p.Side + ": " + p.Message));
            if (problems.Count > 10) lines += "\n• …";

            if (problems.Any(p => p.Blocking))
            {
                MessageBox.Show(win,
                    BuilderI18n.T("Paczek nie da się zbudować:\n\n", "The packages cannot be built:\n\n") + lines,
                    "Field TAK Hub Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
                onStatusUpdated?.Invoke(BuilderI18n.T("⚠️ Popraw ustawienia stron i zbuduj ponownie.", "⚠️ Fix the faction settings and build again."));
                return false;
            }

            var answer = MessageBox.Show(win,
                BuilderI18n.T("Uwagi do ustawień stron:\n\n", "Faction settings need attention:\n\n") + lines
                + BuilderI18n.T("\n\nZbudować paczki mimo to?", "\n\nBuild the packages anyway?"),
                "Field TAK Hub Builder", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer == MessageBoxResult.Yes) return true;

            onStatusUpdated?.Invoke(BuilderI18n.T("Budowanie przerwane — popraw uwagi w kartach stron.", "Build cancelled — fix the notes in the faction cards."));
            return false;
        }

        private static void PurgeLegacyOutputFolders(string outRootDir, List<string> validFactionFolderNames)
        {
            try
            {
                if (!Directory.Exists(outRootDir)) return;
                string[] legacyNames = new string[]
                {
                    "release_factions", "temp", "staging", "work", "cache", "legacy", "bundles", "packages", "default"
                };

                foreach (string subDir in Directory.GetDirectories(outRootDir, "*", SearchOption.TopDirectoryOnly))
                {
                    string dirName = Path.GetFileName(subDir);
                    if (legacyNames.Any(ln => ln.Equals(dirName, StringComparison.OrdinalIgnoreCase)))
                    {
                        try { Directory.Delete(subDir, true); } catch { }
                    }
                }
            }
            catch { }
        }

        // =========================================================================
        // 2. SKANER WSPÓLNEGO FOLDERU SOURCE/ I MANIFESTU KOMPATYBILNOŚCI APK
        // =========================================================================
        public static List<RequiredApkRequirementModel> ScanSourceApksAndBuildCompatibilityManifest(string sourceDir)
        {
            var list = new List<RequiredApkRequirementModel>();
            var seenPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                if (Directory.Exists(sourceDir))
                {
                    var apkFiles = Directory.GetFiles(sourceDir, "*.apk", SearchOption.AllDirectories)
                        .OrderByDescending(File.GetLastWriteTimeUtc)
                        .ToList();

                    foreach (string apkPath in apkFiles)
                    {
                        string fileName = Path.GetFileName(apkPath);
                        string relPath = Path.GetRelativePath(sourceDir, apkPath).Replace('\\', '/').TrimStart('/');
                        string lowerName = fileName.ToLowerInvariant();

                        string role = "PLUGIN";
                        string pkgName = "com.atakmap.android.plugin." + Regex.Replace(Path.GetFileNameWithoutExtension(lowerName), @"[^a-z0-9]", "");
                        string displayName = Path.GetFileNameWithoutExtension(fileName);

                        if (lowerName.Contains("atak") && !lowerName.Contains("plugin") && !lowerName.Contains("meshtastic"))
                        {
                            role = "ATAK-CIV";
                            pkgName = "com.atakmap.app.civ";
                            displayName = "ATAK-CIV";
                        }
                        else if (lowerName.Contains("meshtastic") && !lowerName.Contains("plugin") && !lowerName.Contains("atak"))
                        {
                            role = "MESHTASTIC";
                            pkgName = "com.geeksville.mesh";
                            displayName = "Meshtastic";
                        }
                        else if (lowerName.Contains("meshtastic") && (lowerName.Contains("plugin") || lowerName.Contains("atak")))
                        {
                            role = "PLUGIN";
                            pkgName = "com.atakmap.android.meshtastic.plugin";
                            displayName = "Meshtastic ATAK Plugin";
                        }
                        else if (lowerName.Contains("datasync"))
                        {
                            role = "PLUGIN";
                            pkgName = "com.atakmap.android.datasync.plugin";
                            displayName = "ATAK DataSync Plugin";
                        }

                        if (!seenPackages.Add(pkgName)) continue;

                        string versionStr = ExtractVersionFromFilename(fileName);
                        string shaShort = ComputeFileSha256Short(apkPath);
                        long fSize = new FileInfo(apkPath).Length;

                        list.Add(new RequiredApkRequirementModel
                        {
                            Role = role,
                            PackageName = pkgName,
                            DisplayName = displayName,
                            RequiredVersion = versionStr,
                            BundledZipPath = relPath,
                            Sha256Short = shaShort,
                            FileSizeBytes = fSize
                        });
                    }
                }
            }
            catch { }

            // Jeśli w folderze source/apk/ nie umieszczono jeszcze plików .apk, dodaj wpisy referencyjne ATAK-CIV i Meshtastic,
            // aby aplikacja Android zawsze weryfikowała ich obecność i wersję pod kątem kompatybilności z OpenTAKServer!
            if (!list.Any(x => x.Role == "ATAK-CIV"))
            {
                list.Insert(0, new RequiredApkRequirementModel
                {
                    Role = "ATAK-CIV",
                    PackageName = "com.atakmap.app.civ",
                    DisplayName = "ATAK-CIV (OpenTAKServer Ready)",
                    RequiredVersion = "5.0+",
                    BundledZipPath = "",
                    Sha256Short = "",
                    FileSizeBytes = 0
                });
            }
            if (!list.Any(x => x.Role == "MESHTASTIC"))
            {
                list.Add(new RequiredApkRequirementModel
                {
                    Role = "MESHTASTIC",
                    PackageName = "com.geeksville.mesh",
                    DisplayName = "Meshtastic Android",
                    RequiredVersion = "2.5+",
                    BundledZipPath = "",
                    Sha256Short = "",
                    FileSizeBytes = 0
                });
            }

            return list;
        }

        private static string ExtractVersionFromFilename(string fileName)
        {
            string nameNoExt = Path.GetFileNameWithoutExtension(fileName);
            var m = Regex.Match(nameNoExt, @"v?([0-9]+\.[0-9]+(?:\.[0-9]+)?(?:\.[0-9]+)?)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : "Zgodna z paczką .FTAK";
        }

        private static string ComputeFileSha256Short(string filePath)
        {
            try
            {
                using var sha = SHA256.Create();
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                byte[] hash = sha.ComputeHash(fs);
                return BitConverter.ToString(hash).Replace("-", "").Substring(0, 12).ToLowerInvariant();
            }
            catch
            {
                return "";
            }
        }

        /// <param name="signer">Klucz organizatora; null — paczka bez podpisu (jak przed etapem 4).</param>
        /// <param name="buildInput">Skrót ustawień i plików strony (PackageInputSpec, etap 5) do config.json; null — bez niego.</param>
        private static FactionArchiveResult WriteSingleAuditedFactionFtakArchive(
            string ftakZipPath,
            string eventName,
            CleanFactionProfileModel fac,
            string sourceDir,
            OpordParagraphModel opordModel,
            string opordHtml,
            string opordJson,
            PackageSigner signer,
            string buildInput)
        {
            var result = WriteFactionArchive(ftakZipPath, eventName, fac, sourceDir, opordModel, opordHtml, opordJson, signer, buildInput);
            if (signer == null || result.SignProblem == null) return result;

            // Podpis się nie udał: paczka nie może zapowiadać w config.json klucza, którego podpisu w niej nie ma
            // (telefon uznałby ją za podrobioną). Zapisz ją jeszcze raz — bez podpisu i bez bloku „security”.
            return WriteFactionArchive(ftakZipPath, eventName, fac, sourceDir, opordModel, opordHtml, opordJson, null, buildInput) with { SignProblem = result.SignProblem };
        }

        private static FactionArchiveResult WriteFactionArchive(
            string ftakZipPath,
            string eventName,
            CleanFactionProfileModel fac,
            string sourceDir,
            OpordParagraphModel opordModel,
            string opordHtml,
            string opordJson,
            PackageSigner signer,
            string buildInput)
        {
            if (File.Exists(ftakZipPath)) File.Delete(ftakZipPath);

            string deepLinkUrl = BuildMeshtasticChannelSetUrl(fac);
            fac.ChannelUrl = deepLinkUrl;

            var voiceArray = new JsonArray();
            foreach (var vc in fac.VoiceChannels)
            {
                voiceArray.Add(new JsonObject
                {
                    ["roleName"] = vc.RoleName,
                    ["bandType"] = vc.BandType,
                    ["freqMhz"] = vc.FreqMhz,
                    ["toneOrCode"] = vc.ToneOrCode
                });
            }

            // Zbuduj manifest wymaganych wersji APK (ATAK-CIV, Meshtastic, Pluginy) pod serwer OpenTAKServer
            var apkReqs = ScanSourceApksAndBuildCompatibilityManifest(sourceDir);
            var reqApksArray = new JsonArray();
            foreach (var req in apkReqs)
            {
                reqApksArray.Add(new JsonObject
                {
                    ["role"] = req.Role,
                    ["packageName"] = req.PackageName,
                    ["displayName"] = req.DisplayName,
                    ["requiredVersion"] = req.RequiredVersion,
                    ["bundledZipPath"] = req.BundledZipPath,
                    ["sha256Short"] = req.Sha256Short,
                    ["fileSizeBytes"] = req.FileSizeBytes
                });
            }

            var opordSummaryNode = new JsonObject
            {
                ["operationNumber"] = opordModel.OperationNumber,
                ["operationDate"] = opordModel.OperationDateIso,
                ["locationName"] = opordModel.LocationName,
                ["locationLat"] = opordModel.LocationLat,
                ["locationLon"] = opordModel.LocationLon,
                ["missionStatement"] = string.IsNullOrWhiteSpace(opordModel.MissionFullStatement)
                    ? OpordBuilderManager.Compose5WMissionText(opordModel)
                    : opordModel.MissionFullStatement,
                ["weatherCondition"] = opordModel.MetocCondition,
                ["temperature"] = opordModel.MetocTemperature,
                ["wind"] = opordModel.MetocWind,
                ["sunTimes"] = opordModel.MetocSunTimes,
                ["moonPhase"] = opordModel.MetocMoonPhase,
                ["sarnegKey"] = opordModel.SarnegKeyWord10,
                ["challengePassword"] = opordModel.ChallengeAndPassword
            };

            JsonObject MakeFactionNode() => new JsonObject
            {
                ["Name"] = fac.Name,
                ["ColorHex"] = fac.ColorHex,
                ["ChannelName"] = fac.ChannelName,
                ["Psk"] = fac.Psk,
                ["ChannelUrl"] = deepLinkUrl,
                ["LoraRegion"] = fac.LoraRegion,
                ["LoraModemPreset"] = fac.LoraModemPreset,
                ["HopLimit"] = fac.HopLimit,
                ["OtsHost"] = fac.OtsHost,
                ["EnrollmentUri"] = fac.EnrollmentUri,
                ["EmergencyPhone"] = fac.EmergencyPhone,
                ["PliProfile"] = fac.PliProfile,
                ["MeshProfile"] = fac.MeshProfile,
                ["VoiceChannels"] = JsonNode.Parse(voiceArray.ToJsonString()),
                ["RequiredPackages"] = JsonNode.Parse(reqApksArray.ToJsonString()),
                ["OpordSummary"] = JsonNode.Parse(opordSummaryNode.ToJsonString())
            };

            var rootJson = new JsonObject
            {
                ["schemaVersion"] = "3.0",
                ["packageValidityHours"] = TacticalConfigPanel.Current.PackageValidityHours,
                ["qrValidityHours"] = TacticalConfigPanel.Current.QrValidityHours,
                ["neverExpires"] = (TacticalConfigPanel.Current.PackageValidityHours <= 0),
                ["expiresAt"] = (TacticalConfigPanel.Current.PackageValidityHours <= 0 ? DateTimeOffset.UtcNow.AddYears(100).ToString("o") : DateTimeOffset.UtcNow.AddHours(TacticalConfigPanel.Current.PackageValidityHours).ToString("o")),
                ["eventName"] = eventName,
                ["activeFaction"] = fac.Name,
                ["Name"] = fac.Name,
                ["ColorHex"] = fac.ColorHex,
                ["ChannelName"] = fac.ChannelName,
                ["Psk"] = fac.Psk,
                ["ChannelUrl"] = deepLinkUrl,
                ["LoraRegion"] = fac.LoraRegion,
                ["LoraModemPreset"] = fac.LoraModemPreset,
                ["HopLimit"] = fac.HopLimit,
                ["OtsHost"] = fac.OtsHost,
                ["EnrollmentUri"] = fac.EnrollmentUri,
                ["EmergencyPhone"] = fac.EmergencyPhone,
                ["PliProfile"] = fac.PliProfile,
                ["MeshProfile"] = fac.MeshProfile,
                ["VoiceChannels"] = voiceArray,
                ["RequiredPackages"] = reqApksArray,
                ["OpordSummary"] = opordSummaryNode,
                ["factions"] = new JsonArray { MakeFactionNode() }
            };
            if (signer != null)
            {
                // Odcisk klucza także w treści paczki (jak w .ftak v2) — telefon sprawdza, że zgadza się z META-INF/publisher.pub.
                rootJson["security"] = new JsonObject
                {
                    ["hash"] = "SHA-256",
                    ["signature"] = "Ed25519",
                    ["publisherFingerprintSha256"] = signer.Fingerprint
                };
            }
            if (!string.IsNullOrEmpty(buildInput))
            {
                // Skrót tego, z czego powstała paczka (etap 5). Builder porównuje go z ekranem w karcie „Paczki stron”;
                // telefon go pomija.
                rootJson[Shell.PackageInputSpec.JsonKey] = buildInput;
            }

            string jsonFormatted = rootJson.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            byte[] jsonBytes = Encoding.UTF8.GetBytes(jsonFormatted);

            int includedAssetsCount = 0;
            string facSlug = TacticalConfigPanel.SanitizeFileName(fac.Name).ToLowerInvariant();

            using var fs = new FileStream(ftakZipPath, FileMode.CreateNew, FileAccess.Write);
            using var zip = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8);
            // Każdy plik przechodzi przez writer: suma SHA-256 do listy podpisu i jedna nazwa = jeden plik w paczce.
            var writer = new FtakArchiveWriter(zip);

            // 1. Zapisz config.json oraz manifest.json
            foreach (string metaName in new[] { "config.json", "manifest.json" })
                writer.Add(metaName, jsonBytes, CompressionLevel.Optimal);

            // 2. Zapisz bezpośrednio w głównym katalogu paczki .ftak pełny rozkaz OPORD (HTML oraz JSON) dla aplikacji Android
            writer.Add("opord.html", Encoding.UTF8.GetBytes(opordHtml), CompressionLevel.Optimal);
            writer.Add("opord.json", Encoding.UTF8.GetBytes(opordJson), CompressionLevel.Optimal);
            includedAssetsCount += 2;

            // 3. Spakuj pliki ze wspólnego folderu source/ (apk, plugins, datapackage, maps, certs) oraz dedykowanego source/factions/<strona>/.
            //    Reguły wyboru plików są w PackageInputSpec.Includes — tych samych używa karta „Paczki stron” (etap 5):
            //    lista rozszerzeń jak w karcie „Pliki wspólne”, z factions/ tylko folder tej strony (izolacja stron),
            //    a strona z własnymi nakładkami .kmz / .gpx nie bierze wspólnych spoza maps/ i datapackage/.
            if (Directory.Exists(sourceDir))
            {
                var allSourceFiles = Directory.GetFiles(sourceDir, "*.*", SearchOption.AllDirectories);
                var relativePaths = allSourceFiles.Select(f => Path.GetRelativePath(sourceDir, f).Replace('\\', '/').TrimStart('/')).ToList();
                bool hasFactionSpecificVectors = Shell.PackageInputSpec.SideHasOwnVectors(relativePaths, facSlug);
                for (int i = 0; i < allSourceFiles.Length; i++)
                {
                    string filePath = allSourceFiles[i];
                    string relPath = relativePaths[i];
                    if (!Shell.PackageInputSpec.Includes(relPath, facSlug, hasFactionSpecificVectors)) continue;
                    string ext = Path.GetExtension(filePath).ToLowerInvariant();

                    // Ta sama nazwa już jest w paczce (np. opord.html w folderze source) — zostaje plik Buildera.
                    if (!writer.CanAdd(relPath)) continue;

                    // Dla plików binarnych (.apk, .zip, .kmz) użyj FastCompression
                    var compLevel = (ext == ".apk" || ext == ".zip" || ext == ".kmz")
                        ? CompressionLevel.Fastest
                        : CompressionLevel.Optimal;

                    using var srcStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    if (writer.Add(relPath, srcStream, compLevel)) includedAssetsCount++;
                }
            }

            // 4. Podpis (etap 4): lista sum wszystkich plików, podpis Ed25519 i klucz publiczny organizatora.
            string fingerprint = null;
            string signProblem = null;
            if (signer != null)
            {
                try { fingerprint = writer.WriteSignature(signer.Sign); }
                catch (Exception ex) { signProblem = ex.Message; }
            }

            return new FactionArchiveResult(includedAssetsCount, apkReqs.Count, fingerprint, signProblem);
        }

        /// <summary>Wynik zapisu paczki strony. Fingerprint null — paczka bez podpisu (SignProblem mówi dlaczego, jeśli był błąd).</summary>
        private sealed record FactionArchiveResult(int AssetsCount, int ApkRequirementsCount, string Fingerprint, string SignProblem);

        // =========================================================================
        // 3. KODER BINARNY MESHTASTIC PROTOBUF (CHANNELSET -> DEEP LINK URL)
        // =========================================================================
        public static string BuildMeshtasticChannelSetUrl(CleanFactionProfileModel fac)
        {
            // Własny link kanału — te same warunki co w telefonie (MeshChannel.isChannelUrl).
            if (Shell.MeshChannelLinkSpec.IsChannelLink(fac.ChannelUrl))
            {
                return fac.ChannelUrl.Trim();
            }

            byte[] pskBytes;
            try
            {
                pskBytes = !string.IsNullOrWhiteSpace(fac.Psk) ? Convert.FromBase64String(fac.Psk.Trim()) : new byte[] { 1 };
            }
            catch
            {
                pskBytes = new byte[] { 1 };
            }

            // Najwyżej 11 bajtów UTF-8 (limit Meshtastic) — wcześniej cięte po 11 znakach, co z polskimi literami dawało więcej.
            string cleanChName = Shell.ChannelNameSpec.Effective(fac.ChannelName ?? fac.Name ?? "TAK");
            byte[] nameBytes = Encoding.UTF8.GetBytes(cleanChName);

            using var chSettings = new MemoryStream();
            WriteProtoBytes(chSettings, 0x12, pskBytes);
            if (nameBytes.Length > 0) WriteProtoBytes(chSettings, 0x1A, nameBytes);
            WriteProtoVarintField(chSettings, 0x28, 1);
            WriteProtoVarintField(chSettings, 0x30, 1);

            using var loraCfg = new MemoryStream();
            WriteProtoVarintField(loraCfg, 0x08, 1);
            int presetEnum = (fac.LoraModemPreset ?? "SHORT_FAST").ToUpperInvariant() switch
            {
                "LONG_FAST" => 0,
                "LONG_SLOW" => 1,
                "VERY_LONG_SLOW" => 2,
                "MEDIUM_SLOW" => 3,
                "MEDIUM_FAST" => 4,
                "SHORT_SLOW" => 5,
                "SHORT_FAST" => 6,
                "LONG_MODERATE" => 7,
                "SHORT_TURBO" => 8,
                _ => 6
            };
            if (presetEnum != 0) WriteProtoVarintField(loraCfg, 0x10, presetEnum);

            // Numer regionu z jednej tabeli (LoraRegionSpec) — „US_915” i „ANZ_915” z dawnej listy dawały tu EU_868.
            int regionEnum = Shell.LoraRegionSpec.Code(fac.LoraRegion);
            WriteProtoVarintField(loraCfg, 0x38, regionEnum);
            WriteProtoVarintField(loraCfg, 0x40, Math.Clamp(fac.HopLimit, 1, 7));
            WriteProtoVarintField(loraCfg, 0x48, 1);

            using var channelSet = new MemoryStream();
            WriteProtoBytes(channelSet, 0x0A, chSettings.ToArray());
            WriteProtoBytes(channelSet, 0x12, loraCfg.ToArray());

            string b64Url = Convert.ToBase64String(channelSet.ToArray())
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');

            return "https://meshtastic.org/e/#" + b64Url;
        }

        private static void WriteProtoVarint(Stream s, int val)
        {
            uint v = (uint)val;
            while ((v & ~0x7Fu) != 0)
            {
                s.WriteByte((byte)((v & 0x7Fu) | 0x80u));
                v >>= 7;
            }
            s.WriteByte((byte)(v & 0x7Fu));
        }

        private static void WriteProtoVarintField(Stream s, byte tag, int val)
        {
            s.WriteByte(tag);
            WriteProtoVarint(s, val);
        }

        private static void WriteProtoBytes(Stream s, byte tag, byte[] data)
        {
            s.WriteByte(tag);
            WriteProtoVarint(s, data.Length);
            s.Write(data, 0, data.Length);
        }

        // =========================================================================
        // 4. LOKALNY SERWER HTTP WI-FI (:8766) DLA PACZEK .FTAK ORAZ OPORD
        // =========================================================================
        /// <summary>Pobrania paczek przez Wi-Fi od uruchomienia Buildera, osobno dla każdej strony (okno „Rozdaj paczkę”).</summary>
        private static readonly ConcurrentDictionary<string, int> DownloadsByFaction = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public static bool IsPcServerRunning => _pcServerRunning && _pcHotspotListener != null;

        /// <summary>Port serwera: 8766, a gdy zajmuje go inny program — 8767 albo 8768 (kody na plakatach mają 8766).</summary>
        public static int PcServerPort => _pcServerPort;

        public static int DownloadCount(string faction) =>
            !string.IsNullOrWhiteSpace(faction) && DownloadsByFaction.TryGetValue(faction.Trim(), out int n) ? n : 0;

        public static int TotalDownloads => DownloadsByFaction.Values.Sum();

        /// <summary>Bieżący adres LAN komputera albo null, gdy nie ma sieci dostępnej dla telefonów.</summary>
        public static string CurrentLanAddress() => LanAddressHelper.GetBestLanIPv4();

        /// <summary>
        /// Tokeny Wi-Fi stron z projektu → serwer (wątek interfejsu). Strona bez tokenu nie ma jeszcze adresu Wi-Fi;
        /// strona usunięta z projektu traci swój adres.
        /// </summary>
        public static void SyncLanTokens()
        {
            var sides = TacticalConfigPanel.GetInternalFactionsList()
                .Where(f => f != null && !string.IsNullOrWhiteSpace(f.Name) && Shell.LanShareTokens.IsWellFormed(f.LanToken))
                .Select(f => (f.Name.Trim(), f.LanToken))
                .ToList();
            LanTokens.ReplaceAll(sides);
        }

        /// <summary>
        /// Paczki zbudowane wcześniej, także przed ponownym uruchomieniem Buildera: serwer wydaje je bez przebudowy.
        /// Wcześniej serwer znał tylko paczki zbudowane w tej sesji. Strony usunięte z projektu przestają być wydawane.
        /// </summary>
        public static void RegisterExistingPackages(Window win)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var fac in TacticalConfigPanel.GetInternalFactionsList())
            {
                if (fac == null || string.IsNullOrWhiteSpace(fac.Name)) continue;
                string name = fac.Name.Trim();
                names.Add(name);
                string latest = Shell.PackageFiles.FindLatest(TacticalConfigPanel.GetFactionOutputDirectory(win, name));
                if (latest != null) ServedFtakPathsByFaction[name] = latest;
                else ServedFtakPathsByFaction.TryRemove(name, out _);
            }
            foreach (string key in ServedFtakPathsByFaction.Keys.ToList())
            {
                if (!names.Contains(key)) ServedFtakPathsByFaction.TryRemove(key, out _);
            }
        }

        public static string EnsurePcFtakHttpServerStarted()
        {
            if (!_pcServerRunning || _pcHotspotListener == null)
            {
                foreach (int port in new[] { Shell.WifiServerSpec.PreferredPort, 8767, 8768 })
                {
                    try
                    {
                        var listener = new TcpListener(IPAddress.Any, port);
                        listener.Start();
                        _pcHotspotListener = listener;
                        _pcServerPort = port;
                        _pcServerRunning = true;
                        _ = Task.Run(() => AcceptPcHttpClientsLoop(listener));
                        break;
                    }
                    catch { }
                }
            }

            return "http://" + GetBestLocalLanIpAddress() + ":" + _pcServerPort;
        }

        public static void StopPcFtakHttpServer()
        {
            _pcServerRunning = false;
            try { _pcHotspotListener?.Stop(); } catch { }
            _pcHotspotListener = null;
        }

        private static async Task AcceptPcHttpClientsLoop(TcpListener listener)
        {
            // Pętla kończy się po zatrzymaniu serwera i po jego ponownym włączeniu (nowy listener). Wcześniej po
            // „Wyłącz → Włącz” (okno „Rozdaj paczkę”) stara pętla kręciłaby się bez końca na zamkniętym gnieździe.
            while (_pcServerRunning && ReferenceEquals(_pcHotspotListener, listener))
            {
                try
                {
                    var client = await listener.AcceptTcpClientAsync();
                    _ = Task.Run(() => HandlePcHttpClient(client));
                }
                catch
                {
                    if (!_pcServerRunning || !ReferenceEquals(_pcHotspotListener, listener)) break;
                }
            }
        }

        private static void HandlePcHttpClient(TcpClient client)
        {
            using (client)
            {
                try
                {
                    using var stream = client.GetStream();
                    using var reader = new StreamReader(stream, Encoding.UTF8, false, 4096, true);
                    string reqLine = reader.ReadLine();
                    if (string.IsNullOrEmpty(reqLine)) return;

                    string path = LanHttp.DecodeRequestPath(reqLine);

                    // Sam rozkaz OPORD przez Wi-Fi / LAN: /opord/<token>.html lub .json. Token strony jest losowy —
                    // wcześniej w adresie była nazwa strony, więc każdy w tej samej sieci mógł pobrać rozkaz przeciwnika.
                    if (path.StartsWith("/opord/", StringComparison.OrdinalIgnoreCase))
                    {
                        string? requestedToken = LanHttp.ResourceName(path, "/opord/", ".html", ".json");
                        string? facKey = null;
                        if (requestedToken != null && LanTokens.TryResolve(requestedToken, out string tokenFaction) &&
                            ServedFtakPathsByFaction.ContainsKey(tokenFaction))
                        {
                            facKey = tokenFaction;
                        }
                        if (facKey == null)
                        {
                            LanHttp.WritePlainResponse(stream, "404 Not Found", "Nieznany adres rozkazu OPORD: " + path);
                            return;
                        }

                        bool isJson = path.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
                        var (opBytes, cType) = OpordBuilderManager.BuildOpordLanPayloadOnUiThread(_lastWinRef, facKey, isJson);
                        string opHdr =
                            "HTTP/1.1 200 OK\r\n" +
                            "Content-Type: " + cType + "\r\n" +
                            "Content-Length: " + opBytes.Length + "\r\n" +
                            "Connection: close\r\n\r\n";
                        byte[] opHdrBytes = Encoding.UTF8.GetBytes(opHdr);
                        stream.Write(opHdrBytes, 0, opHdrBytes.Length);
                        stream.Write(opBytes, 0, opBytes.Length);
                        stream.Flush();
                        return;
                    }

                    // Paczka tylko dla strony z adresu /deploy/<token>.ftak. Wcześniej przy braku dopasowania
                    // serwer oddawał pierwszą dostępną paczkę – czyli cudzą, razem z jej kluczem PSK – a potem
                    // wydawał ją pod adresem z nazwą strony, który dało się zgadnąć.
                    string? targetFile = null;
                    string servedFaction = "";
                    string? requestedPackage = LanHttp.ResourceName(path, "/deploy/", ".ftak");
                    if (requestedPackage != null &&
                        LanTokens.TryResolve(requestedPackage, out string packageFaction) &&
                        ServedFtakPathsByFaction.TryGetValue(packageFaction, out var servedPath) &&
                        File.Exists(servedPath))
                    {
                        targetFile = servedPath;
                        servedFaction = packageFaction;
                    }

                    if (targetFile == null)
                    {
                        LanHttp.WritePlainResponse(stream, "404 Not Found", "Brak paczki pod adresem: " + path);
                        return;
                    }

                    // Plik wysyłany strumieniem — wcześniej każde pobranie wczytywało całą paczkę (z APK nawet setki MB)
                    // do pamięci, więc kilkanaście telefonów naraz mogło zapchać laptop. FileShare.Delete: przebudowa
                    // paczki w trakcie pobierania nie czeka na telefon (pobierający dostaje całą starą wersję).
                    using var file = new FileStream(targetFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    // Nazwa bez polskich liter: telefon czyta nagłówek jako ISO-8859-1 i pokazywał krzaczki.
                    string fileName = Shell.AsciiText.FileName(Path.GetFileName(targetFile));
                    string headers =
                        "HTTP/1.1 200 OK\r\n" +
                        "Content-Type: application/octet-stream\r\n" +
                        "Content-Disposition: attachment; filename=\"" + fileName + "\"\r\n" +
                        "Content-Length: " + file.Length + "\r\n" +
                        "Connection: close\r\n\r\n";
                    byte[] hdrBytes = Encoding.ASCII.GetBytes(headers);
                    stream.Write(hdrBytes, 0, hdrBytes.Length);
                    file.CopyTo(stream, 81920);
                    stream.Flush();
                    DownloadsByFaction.AddOrUpdate(servedFaction, 1, (_, n) => n + 1);
                }
                catch { }
            }
        }

        // 127.0.0.1 zostaje tylko jako znacznik „brak sieci” – okno QR pokazuje wtedy ostrzeżenie.
        private static string GetBestLocalLanIpAddress() => LanAddressHelper.GetBestLanIPv4() ?? "127.0.0.1";

        /// <summary>
        /// Kod „bez sieci” (okno „Rozdaj paczkę”): same ustawienia strony — kanał i klucz Meshtastic, serwer TAK,
        /// kanały głosowe, SOS — bez map, wtyczek i APK. Ten sam format co dawny tryb „QR Offline (JSON)”.
        /// </summary>
        public static string BuildOfflineSettingsJson(string eventName, CleanFactionProfileModel fac)
        {
            var offlineJsonObj = new JsonObject
            {
                ["schemaVersion"] = "3.0",
                ["packageValidityHours"] = TacticalConfigPanel.Current.PackageValidityHours,
                ["qrValidityHours"] = TacticalConfigPanel.Current.QrValidityHours,
                ["neverExpires"] = (TacticalConfigPanel.Current.PackageValidityHours <= 0),
                ["expiresAt"] = (TacticalConfigPanel.Current.PackageValidityHours <= 0 ? DateTimeOffset.UtcNow.AddYears(100).ToString("o") : DateTimeOffset.UtcNow.AddHours(TacticalConfigPanel.Current.PackageValidityHours).ToString("o")),
                ["eventName"] = eventName,
                ["activeFaction"] = fac.Name,
                ["factions"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["Name"] = fac.Name,
                        ["ColorHex"] = fac.ColorHex,
                        ["ChannelName"] = fac.ChannelName,
                        ["Psk"] = fac.Psk,
                        ["ChannelUrl"] = BuildMeshtasticChannelSetUrl(fac),
                        ["LoraRegion"] = fac.LoraRegion,
                        ["LoraModemPreset"] = fac.LoraModemPreset,
                        ["HopLimit"] = fac.HopLimit,
                        ["OtsHost"] = fac.OtsHost,
                        ["EmergencyPhone"] = fac.EmergencyPhone,
                        ["VoiceChannels"] = new JsonArray(
                            fac.VoiceChannels.Select(v => (JsonNode)new JsonObject
                            {
                                ["roleName"] = v.RoleName,
                                ["bandType"] = v.BandType,
                                ["freqMhz"] = v.FreqMhz,
                                ["toneOrCode"] = v.ToneOrCode
                            }).ToArray())
                    }
                }
            };
            return offlineJsonObj.ToJsonString();
        }

        /// <summary>
        /// Stan do budowania paczek: bieżące strony konfliktu i nazwa wydarzenia z pamięci (ten sam JSON, który
        /// zapisuje autozapis). Wcześniej czytany był plik projektu z dysku — bez zapisanego projektu szablon
        /// nowego projektu („NOWA OPERACJA”, domyślne strony, pusty klucz), a z zapisanym — jego ostatnia wersja.
        /// </summary>
        public static CleanWorkspaceSnapshot ExtractWorkspaceSnapshot(Window win)
        {
            try { TacticalConfigPanel.SaveSessionStateAuto(win); } catch { }

            JsonObject current = null;
            try { current = TacticalConfigPanel.BuildFullWorkspaceStateJson(win); } catch { }
            var state = Shell.WorkspaceSnapshotSpec.FromWorkspaceJson(current, TacticalConfigPanel.GetEventNameFromWindow(win));

            if (state.Factions.Count == 0)
            {
                foreach (var basic in TacticalConfigPanel.GetConfiguredFactions())
                {
                    state.Factions.Add(new CleanFactionProfileModel
                    {
                        Name = basic.Name,
                        ChannelName = basic.Channel,
                        ColorHex = basic.ColorHex,
                        Psk = basic.Psk
                    });
                }
            }

            return state;
        }
    }

    // =========================================================================
    // 5. POWŁOKA GŁÓWNA BUILDERA v3.0 (POŁĄCZENIE Z SIDEBAREM I OPORD v3.0)
    // =========================================================================
    internal static class BuilderUiSimplifier
    {
        private static readonly HashSet<int> AttachedWindows = new HashSet<int>();
        private static bool _isApplyingSimplification;

        public static void Attach(Window win)
        {
            if (win == null) return;
            int hash = win.GetHashCode();
            if (!AttachedWindows.Add(hash))
            {
                EnforceSimplification(win);
                return;
            }

            win.Loaded += (_, __) => EnforceSimplification(win);
            win.ContentRendered += (_, __) => EnforceSimplification(win);
            // [CLEAN_V34] LayoutUpdated removed
            win.Closed += (_, __) => CleanFactionPackageEngine.StopPcFtakHttpServer();

            _ = win.Dispatcher.BeginInvoke(new Action(() => EnforceSimplification(win)), DispatcherPriority.Loaded);
            _ = win.Dispatcher.BeginInvoke(new Action(() => EnforceSimplification(win)), DispatcherPriority.Background);
        }

        public static void EnforceSimplification(Window win)
        {
            if (win == null || _isApplyingSimplification) return;
            _isApplyingSimplification = true;
            try
            {
                BuilderCoreSidebarAndProjectEngine.Attach(win);

                // Sekcja stron konfliktu stoi w FactionsHost (MainWindow.xaml). Do etapu 3 Builder szukał jej po napisach
                // i przy każdym wywołaniu chował po napisach przyciski i karty ukrytego układu 2.3.
                FrameworkElement factionsSection = TacticalConfigPanel.FactionsSectionElement;
                if (factionsSection == null) return;

                InjectOpordTabAndLanguageToggle(win, GetAllVisualDescendants(win).ToList());

                if (string.Equals(BuilderI18n.CurrentLang, "EN", StringComparison.OrdinalIgnoreCase))
                {
                    BuilderI18n.ApplyLanguageToVisualTree(win);
                }
            }
            catch { }
            finally
            {
                _isApplyingSimplification = false;
            }
        }

        private static void InjectOpordTabAndLanguageToggle(Window win, List<DependencyObject> allElements)
        {
            var opordOverlay = OpordBuilderManager.CreateOrGetOpordOverlayView(win);

            FrameworkElement mapOverlay = allElements
                .OfType<FrameworkElement>()
                .FirstOrDefault(fe => string.Equals(fe.Tag?.ToString(), "INJECTED_MAP_OVERLAY", StringComparison.Ordinal));

            if (mapOverlay != null && VisualTreeHelper.GetParent(mapOverlay) is Grid hostGrid)
            {
                if (!hostGrid.Children.Contains(opordOverlay))
                {
                    Grid.SetRow(opordOverlay, Grid.GetRow(mapOverlay));
                    Grid.SetColumn(opordOverlay, Grid.GetColumn(mapOverlay));
                    Grid.SetRowSpan(opordOverlay, Math.Max(1, Grid.GetRowSpan(mapOverlay)));
                    Grid.SetColumnSpan(opordOverlay, Math.Max(1, Grid.GetColumnSpan(mapOverlay)));
                    Panel.SetZIndex(opordOverlay, 10); Grid.SetColumn(opordOverlay, 1);
                    hostGrid.Children.Add(opordOverlay);
                }
            }
            else if (win.Content is Grid rootGrid && !rootGrid.Children.Contains(opordOverlay))
            {
                if (rootGrid.RowDefinitions.Count > 1)
                {
                    Grid.SetRow(opordOverlay, 1);
                    Grid.SetRowSpan(opordOverlay, rootGrid.RowDefinitions.Count - 1);
                }
                Panel.SetZIndex(opordOverlay, 10); Grid.SetColumn(opordOverlay, 1);
                rootGrid.Children.Add(opordOverlay);
            }
        }

        public static void ShowOpordView(Window win, bool showOpord)
        {
            var opordOverlay = OpordBuilderManager.CreateOrGetOpordOverlayView(win);
            if (showOpord)
            {
                foreach (var fe in GetAllVisualDescendants(win).OfType<FrameworkElement>())
                {
                    if (string.Equals(fe.Tag?.ToString(), "INJECTED_MAP_OVERLAY", StringComparison.Ordinal) ||
                        string.Equals(fe.Tag?.ToString(), "INJECTED_USB_OVERLAY", StringComparison.Ordinal))
                    {
                        fe.Visibility = Visibility.Collapsed;
                    }
                }
                opordOverlay.Visibility = Visibility.Visible;
            }
            else
            {
                opordOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private static IEnumerable<DependencyObject> GetAllVisualDescendants(DependencyObject root)
        {
            if (root == null) yield break;
            var queue = new Queue<DependencyObject>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                int count = 0;
                try { count = VisualTreeHelper.GetChildrenCount(current); } catch { }
                for (int i = 0; i < count; i++)
                {
                    DependencyObject child = null;
                    try { child = VisualTreeHelper.GetChild(current, i); } catch { }
                    if (child != null)
                    {
                        yield return child;
                        queue.Enqueue(child);
                    }
                }
            }
        }
    }
}