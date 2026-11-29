#pragma warning disable CS0414, CS0649, CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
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
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    // =========================================================================
    // 1. PEŁNY SŁOWNIK LOKALIZACJI INTERFEJSU (PL <-> ENG)
    // =========================================================================
    internal static class BuilderI18n
    {
        public static string CurrentLang { get; private set; } = LoadSavedLanguage();
        public static event Action<string> LanguageChanged;

        private static readonly DependencyProperty OriginalPlTextProperty =
            DependencyProperty.RegisterAttached("OriginalPlText", typeof(string), typeof(BuilderI18n), new PropertyMetadata(null));

        private static readonly DependencyProperty LastAppliedI18nTextProperty =
            DependencyProperty.RegisterAttached("LastAppliedI18nText", typeof(string), typeof(BuilderI18n), new PropertyMetadata(null));

        private static readonly DependencyProperty OriginalPlToolTipProperty =
            DependencyProperty.RegisterAttached("OriginalPlToolTip", typeof(string), typeof(BuilderI18n), new PropertyMetadata(null));

        private static readonly Dictionary<string, string> PlToEn = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Pasek boczny i nawigacja
            ["MODUŁY OPERACYJNE"] = "OPERATIONAL MODULES",
            ["ZARZĄDZANIE PROJEKTEM"] = "PROJECT WORKSPACE",
            ["Generator Paczek (.ftak)"] = "Package Builder (.ftak)",
            ["Generator Map 1:1"] = "1:1 Map Generator",
            ["Generator OPORD"] = "OPORD Builder",
            ["Programator Płytek USB"] = "USB Board Programmer",
            ["Nowy projekt (Stan zerowy)"] = "New Project (Zero-State)",
            ["Otwórz projekt (.fthproj)"] = "Open Project (.fthproj)",
            ["Zapisz projekt (.fthproj)"] = "Save Project (.fthproj)",
            ["Folder Source (APK / Mapy)"] = "Source Folder (APK / Maps)",
            ["☕ Wesprzyj twórcę"] = "☕ Support Creator",
            ["Zamknij"] = "Close",
            ["Anuluj"] = "Cancel",
            ["Zapisz"] = "Save",
            ["Wczytaj"] = "Load",
            ["Odśwież"] = "Refresh",
            ["Kopiuj"] = "Copy",
            ["Usuń"] = "Delete",
            ["Dodaj"] = "Add",

            ["Skróty klawiszowe"] = "Keyboard shortcuts",

            // Generator Paczek (.ftak) — ekran z etapu 5: nagłówek, 1. Wydarzenie, 2. Strony konfliktu, 3. Pliki wspólne, Gotowość, Paczki stron
            ["Generator paczek .ftak"] = ".ftak Package Builder",
            ["Każda strona konfliktu dostaje własną paczkę. Telefon wczytuje ją z kodu QR i sam ustawia ATAK oraz Meshtastic."] = "Each faction gets its own package. The phone loads it from a QR code and sets up ATAK and Meshtastic by itself.",
            ["1. WYDARZENIE"] = "1. EVENT",
            ["Nazwa i ważność są wspólne dla paczek wszystkich stron."] = "The name and validity are shared by every faction's package.",
            ["Ważność paczek"] = "Package validity",
            ["bez limitu"] = "no limit",
            ["własna"] = "custom",
            ["Własna liczba godzin od zbudowania paczki"] = "Your own number of hours from building the package",
            ["h od zbudowania"] = "h after building",
            ["2. STRONY KONFLIKTU"] = "2. FACTIONS",
            ["Każda strona dostaje własną paczkę, kanał Meshtastic i plakat. Kliknij stronę, żeby zmienić jej ustawienia."] = "Each faction gets its own package, Meshtastic channel and poster. Click a faction to change its settings.",
            ["3. PLIKI WSPÓLNE"] = "3. SHARED FILES",
            ["Pliki z folderu source trafiają do paczek wszystkich stron, a pliki z source\\factions\\<strona>\\ — tylko do paczki swojej strony."] = "Files from the source folder go into every faction's package; files from source\\factions\\<faction>\\ go only into that faction's package.",
            // Strefa upuszczania plików w sekcji 3 (etap 6)
            ["Upuść tu APK, mapy offline, nakładki i certyfikaty — Builder sam rozłoży je do folderów"] = "Drop APKs, offline maps, overlays and certificates here — Builder sorts them into the right folders",
            ["albo kliknij, żeby wybrać pliki. Pliki tylko dla jednej strony upuść na jej kartę w sekcji 2."] = "or click to choose files. Drop files for one faction only on its card in section 2.",
            ["📂 Otwórz folder source"] = "📂 Open source folder",
            ["Wrzuć tu pliki APK, mapy offline i nakładki — Builder sam je rozpozna."] = "Put APK files, offline maps and overlays here — Builder recognises them by itself.",
            ["GOTOWOŚĆ"] = "READINESS",
            ["💾 Kopia klucza"] = "💾 Key backup",
            ["Zapisuje klucz podpisu do pliku .fthkey chronionego hasłem."] = "Saves the signing key to a password-protected .fthkey file.",
            ["Wczytuje klucz z kopii .fthkey, np. z innego komputera."] = "Loads the key from a .fthkey backup, e.g. from another computer.",
            ["Buduje paczki wszystkich stron z tego, co widać na ekranie."] = "Builds every faction's package from what is on screen.",
            ["PACZKI STRON"] = "FACTION PACKAGES",
            ["Rozdaj paczkę przez Wi-Fi z tego komputera, link z chmury, plik albo plakat A4 z kodem QR."] = "Hand out a package over Wi-Fi from this computer, a cloud link, the file or an A4 poster with a QR code.",
            ["📂 Otwórz folder paczek"] = "📂 Open packages folder",
            ["Paczka nie wygasa"] = "The package never expires",
            ["Liczba godzin od zbudowania paczki. 0 — paczka nie wygasa."] = "Hours from building the package. 0 — the package never expires.",
            ["Nazwa wydarzenia"] = "Event name",
            ["Podpis paczek"] = "Package signature",
            ["📥 Wczytaj klucz"] = "📥 Load key",
            ["Stałe — co 5 s (przez mesh co 15 s)"] = "Constant — every 5 s (mesh every 15 s)",
            ["Dynamiczne — od 2 do 20 s, zależnie od ruchu"] = "Dynamic — 2 to 20 s, depending on movement",
            ["Brak kanałów — dodaj je, jeśli mają trafić do paczki i na plakat."] = "No channels — add them if they should go into the package and onto the poster.",
            ["Np. CH 1 (446.00625) albo 446.006 MHz"] = "E.g. CH 1 (446.00625) or 446.006 MHz",
            ["Np. CTCSS 67.0 Hz, DCS 023 albo CC1 TS1 TG99"] = "E.g. CTCSS 67.0 Hz, DCS 023 or CC1 TS1 TG99",
            ["Kanał Meshtastic"] = "Meshtastic channel",
            ["Nowy losowy klucz AES-256. Telefony i płytki z poprzednim kluczem przestaną słyszeć ten kanał."] = "A new random AES-256 key. Phones and boards with the previous key will stop hearing this channel.",
            ["🔌 Programuj płytki USB tej strony"] = "🔌 Program this faction's USB boards",
            ["📤 Rozdaj paczkę"] = "📤 Hand out package",
            ["Region LoRa"] = "LoRa Region",
            ["Telefon alarmowy ORGA / MEDEVAC"] = "Emergency Phone (ORGA / MEDEVAC)",
            ["Rola / Przeznaczenie"] = "Role / Purpose",
            ["Pasmo"] = "Band",
            ["Częstotliwość / Kanał"] = "Frequency / Channel",
            ["Ton CTCSS / DCS / Kod DMR"] = "CTCSS / DCS Tone / DMR Code",

            // Generator Map 1:1
            ["Szukaj miejscowości lub współrzędnych"] = "Search town or coordinates",
            ["🔍 Szukaj"] = "🔍 Search",
            ["🎯 Wyśrodkuj na AO"] = "🎯 Center on AO",
            ["Skala mapy"] = "Map Scale",
            ["Orientacja arkusza"] = "Sheet Orientation",
            ["Format arkusza"] = "Sheet Format",
            ["Warstwa podkładowa"] = "Base Map Layer",
            ["Pokaż cieniowanie LiDAR (ISOK)"] = "Show LiDAR Hillshade (ISOK)",
            ["Przezroczystość LiDAR"] = "LiDAR Opacity",
            ["System współrzędnych siatki"] = "Grid Coordinate System",
            ["Eksportuj Mapę A4 (HTML / Druk PDF)"] = "Export A4 Map (HTML / Print PDF)",
            ["Eksportuj KMZ (ATAK Overlay)"] = "Export KMZ (ATAK Overlay)",
            ["Eksportuj GPX (Garmin / Suunto)"] = "Export GPX (Garmin / Suunto)",
            ["Buduj Mapę Offline (.mbtiles / .sqlitedb)"] = "Build Offline Map (.mbtiles / .sqlitedb)"
        };

        // Kompleksowy słownik fraz (od najdłuższych do najkrótszych) tłumaczący całe widoki Generatora Paczek, Map 1:1, USB i OPORD
        private static readonly Dictionary<string, string> PhraseReplacementsPlToEn = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Kanały Głosowe (PMR / VHF / UHF / DMR) — Ściąga Operacyjna"] = "Voice Radio Channels (PMR / VHF / UHF / DMR) — Field Cheat Sheet",
            ["Pokaż Kod QR aktywnej strony (Wi-Fi / Offline)"] = "Show Active Faction QR (Wi-Fi / Offline)",
            ["Buduj .FTAK dla WSZYSTKICH stron"] = "Build .FTAK for ALL Factions",
            ["Buduj .FTAK dla aktywnej strony"] = "Build .FTAK for Active Faction",
            ["Otwórz folder z plikiem .FTAK"] = "Open .FTAK Output Folder",
            ["Generuj nowy PSK (AES-256)"] = "Generate New PSK (AES-256)",
            ["Plakat A4 Safezone (HTML)"] = "A4 Safezone Poster (HTML)",
            ["Konfigurator Paczek (.ftak)"] = "Faction & Package Builder (.ftak)",
            ["Generator Map Taktycznych 1:1"] = "1:1 Tactical Map Studio",
            ["Generator Map 1:1"] = "1:1 Map Generator",
            ["Generator Rozkazu (OPORD)"] = "NATO / MilSim OPORD Builder",
            ["Programator Płytek USB"] = "USB Board Programmer",
            ["Masowy Programator USB"] = "Bulk USB Programmer",
            ["Nowy projekt (Stan zerowy)"] = "New Project (Zero-State)",
            ["Projekt: Nowy (Stan zerowy)"] = "Project: New (Zero-State)",
            ["Projekt: "] = "Project: ",
            ["Otwórz projekt"] = "Open Project",
            ["Zapisz projekt roboczy"] = "Save Workspace Project",
            ["Zapisz projekt"] = "Save Project",
            ["Wczytaj projekt"] = "Load Project",
            ["Folder Source (APK / Mapy)"] = "Source Folder (APK / Maps)",
            ["Wesprzyj twórcę"] = "Support Creator",

            // Etykiety i sekcje Generatora Paczek (.ftak)
            ["Strona konfliktu — "] = "Faction — ",
            ["Nazwa wydarzenia / operacji"] = "Event / Operation Name",
            ["Nazwa wydarzenia"] = "Event Name",
            ["Nazwa operacji"] = "Operation Name",
            ["Strony konfliktu i konfiguracja frakcji"] = "Conflict Sides & Faction Configuration",
            ["Strony konfliktu"] = "Conflict Sides",
            ["Nazwa strony konfliktu"] = "Faction / Side Name",
            ["Nazwa strony"] = "Faction Name",
            ["Aktywna strona"] = "Active Faction",
            ["Dodaj stronę"] = "Add Faction",
            ["Usuń stronę"] = "Remove Faction",
            ["Kolor taktyczny (HEX)"] = "Tactical Color (HEX)",
            ["Kolor taktyczny"] = "Tactical Color",
            ["Kolor strony"] = "Faction Color",
            ["Nazwa kanału Meshtastic"] = "Meshtastic Channel Name",
            ["Nazwa kanału"] = "Channel Name",
            ["Klucz szyfrowania PSK (Base64)"] = "Encryption Key PSK (Base64)",
            ["Klucz szyfrowania PSK"] = "PSK Encryption Key",
            ["Klucz szyfrowania"] = "Encryption Key",
            ["URL kanału Meshtastic"] = "Meshtastic Channel URL",
            ["Region LoRa"] = "LoRa Region",
            ["Preset modemu LoRa"] = "LoRa Modem Preset",
            ["Preset modemu"] = "Modem Preset",
            ["Limit skoków (Hop Limit)"] = "Hop Limit",
            ["Limit skoków"] = "Hop Limit",
            ["Adres serwera OpenTAK (OTS Host)"] = "OpenTAKServer Address (OTS Host)",
            ["Adres serwera OpenTAK"] = "OpenTAKServer Address",
            ["Serwer OpenTAK"] = "OpenTAKServer",
            ["Adres serwera"] = "Server Address",
            ["URI subskrypcji / Enrollment"] = "Enrollment / Subscription URI",
            ["Telefon alarmowy ORGA / MEDEVAC"] = "Emergency Phone (ORGA / MEDEVAC)",
            ["Telefon alarmowy"] = "Emergency Phone",
            ["Profil raportowania PLI"] = "PLI Reporting Profile",
            ["Strategia PLI"] = "PLI Strategy",
            ["Profil sieci Mesh"] = "Mesh Network Profile",
            ["Tryb pracy Mesh"] = "Mesh Mode",
            ["Rola urządzenia"] = "Device Role",
            ["Model sprzętowy"] = "Hardware Model",
            ["Dodaj kanał"] = "Add Channel",
            ["Usuń kanał"] = "Remove Channel",
            ["Kanały Głosowe"] = "Voice Channels",
            ["Ściąga Operacyjna"] = "Field Cheat Sheet",
            ["Rola / Kanał"] = "Role / Channel",
            ["Rola / Przeznaczenie"] = "Role / Purpose",
            ["Częstotliwość / Kanał"] = "Frequency / Channel",
            ["Częstotliwość"] = "Frequency",
            ["Ton CTCSS / Kod DMR"] = "CTCSS Tone / DMR Code",
            ["Ton / Kod"] = "Tone / Code",
            ["Brak tonu"] = "No Tone",
            ["Dowodzenie HQ"] = "HQ Command",
            ["Ratunkowy ORGA"] = "ORGA Emergency",
            ["Taktyczny"] = "Tactical",
            ["Pliki źródłowe"] = "Source Files",
            ["Katalog źródłowy"] = "Source Directory",
            ["Katalog wyjściowy"] = "Output Directory",
            ["Otwórz folder"] = "Open Folder",

            // Etykiety i sekcje Generatora Map Taktycznych 1:1
            ["Generator Map Taktycznych"] = "Tactical Map Generator",
            ["Szukaj miejscowości lub współrzędnych"] = "Search town or coordinates",
            ["Wyszukaj miejscowość"] = "Search town",
            ["Szukaj miejscowości"] = "Search town",
            ["Szukaj"] = "Search",
            ["Wyśrodkuj na AO"] = "Center on AO",
            ["Wyśrodkuj"] = "Center",
            ["Skala mapy"] = "Map Scale",
            ["Skala arkusza"] = "Sheet Scale",
            ["Skala"] = "Scale",
            ["Orientacja arkusza"] = "Sheet Orientation",
            ["Orientacja"] = "Orientation",
            ["Format arkusza"] = "Sheet Format",
            ["Format papieru"] = "Paper Format",
            ["Warstwa podkładowa"] = "Base Map Layer",
            ["Podkład mapowy"] = "Base Map Layer",
            ["Pokaż cieniowanie LiDAR (ISOK)"] = "Show LiDAR Hillshade (ISOK)",
            ["Pokaż cieniowanie LiDAR"] = "Show LiDAR Hillshade",
            ["Cieniowanie LiDAR"] = "LiDAR Hillshade",
            ["Nakładka LiDAR"] = "LiDAR Overlay",
            ["Przezroczystość LiDAR"] = "LiDAR Opacity",
            ["Przezroczystość głównej siatki"] = "Main Grid Opacity",
            ["Przezroczystość podsiatki"] = "Sub-grid Opacity",
            ["Przezroczystość tła etykiet"] = "Label Box Opacity",
            ["Przezroczystość maski poza AO"] = "Outside AO Mask Opacity",
            ["Przyciemnienie mapy"] = "Map Dimmer Opacity",
            ["Przezroczystość"] = "Opacity",
            ["System współrzędnych siatki"] = "Grid Coordinate System",
            ["Układ współrzędnych"] = "Coordinate System",
            ["Podział kwadratów 100 m"] = "100 m Square Subdivision",
            ["Podział kwadratów"] = "Square Subdivision",
            ["Tryb etykiet siatki"] = "Grid Labels Mode",
            ["Styl tła etykiet"] = "Label Background Style",
            ["Grubość linii siatki"] = "Grid Line Thickness",
            ["Grubość siatki"] = "Grid Thickness",
            ["Skala czcionki"] = "Font Scale",
            ["Kolor głównej siatki"] = "Main Grid Color",
            ["Kolor podsiatki"] = "Sub-grid Color",
            ["Kolor tekstu etykiet"] = "Label Text Color",
            ["Kolor tła etykiet"] = "Label Background Color",
            ["Obrys tekstu (Halo)"] = "Text Halo / Outline",
            ["Maska poza AO"] = "Outside AO Mask",
            ["Pokaż wszystkie etykiety obiektów"] = "Show all object labels",
            ["Pokaż etykiety"] = "Show labels",
            ["Pokaż uchwyty obrotu"] = "Show rotation handles",
            ["Pokaż strzałkę północy"] = "Show North Arrow",
            ["Strzałka północy"] = "North Arrow",
            ["Pokaż podziałkę skali"] = "Show Scale Bar",
            ["Podziałka skali"] = "Scale Bar",
            ["Pokaż legendę"] = "Show Legend",
            ["Legenda taktyczna"] = "Tactical Legend",
            ["Pokaż znaki NATO w legendzie"] = "Show NATO symbols in legend",
            ["Granica Terenu Gry (AO)"] = "Game Area Boundary (AO)",
            ["Granica AO"] = "AO Boundary",
            ["Rysuj granicę AO"] = "Draw AO Boundary",
            ["Zakończ rysowanie"] = "Finish Drawing",
            ["Obiekty na mapie"] = "Map Objects",
            ["Obiekty taktyczne"] = "Tactical Objects",
            ["Dodaj punkt"] = "Add Point",
            ["Dodaj obiekt"] = "Add Object",
            ["Usuń obiekt"] = "Delete Object",
            ["Wyczyść obiekty"] = "Clear Objects",
            ["Wyczyść wszystko"] = "Clear All",
            ["Nazwa obiektu"] = "Object Name",
            ["Domyślna nazwa"] = "Default Name",
            ["Rozmiar punktu"] = "Dot Size",
            ["Skala znaku NATO"] = "NATO Symbol Scale",
            ["Obrót"] = "Rotation",
            ["Eksportuj Mapę A4 (HTML / Druk PDF)"] = "Export A4 Map (HTML / Print PDF)",
            ["Eksportuj Mapę"] = "Export Map",
            ["Drukuj Mapę"] = "Print Map",
            ["Eksportuj KMZ"] = "Export KMZ",
            ["Eksportuj GPX"] = "Export GPX",
            ["Buduj Mapę Offline"] = "Build Offline Map",
            ["Generuj Mapę Offline"] = "Generate Offline Map",
            ["Mapa Offline"] = "Offline Map",
            ["Minimalny zoom"] = "Min Zoom",
            ["Maksymalny zoom"] = "Max Zoom",
            ["Wypal LiDAR w mapie offline"] = "Bake LiDAR into offline map",
            ["Dołącz wektory (KMZ/GPX)"] = "Include vectors (KMZ/GPX)",

            // Programator USB
            ["Masowy Programator Płytek USB"] = "Bulk USB Board Programmer",
            ["Skanuj porty COM"] = "Scan COM Ports",
            ["Wykryte urządzenia"] = "Detected Devices",
            ["Programuj wybraną płytkę"] = "Flash Selected Board",
            ["Programuj wszystkie"] = "Flash All Boards"
        };

        private static readonly List<KeyValuePair<string, string>> SortedPhrasesPlToEn = PhraseReplacementsPlToEn
            .OrderByDescending(kv => kv.Key.Length)
            .ToList();

        public static string T(string plText, string enText) =>
            string.Equals(CurrentLang, "EN", StringComparison.OrdinalIgnoreCase) ? enText : plText;

        public static void ToggleLanguage(Window win)
        {
            SetLanguage(string.Equals(CurrentLang, "EN", StringComparison.OrdinalIgnoreCase) ? "PL" : "EN", win);
        }

        public static void SetLanguage(string langCode, Window win)
        {
            CurrentLang = string.Equals(langCode, "EN", StringComparison.OrdinalIgnoreCase) ? "EN" : "PL";
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FieldTakHub");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "ui_lang.txt"), CurrentLang, Encoding.UTF8);
            }
            catch { }

            if (win != null)
            {
                ApplyLanguageToVisualTree(win);
            }
            LanguageChanged?.Invoke(CurrentLang);
        }

        public static string TranslateTextSmart(string inputPlText, bool toEn)
        {
            if (string.IsNullOrWhiteSpace(inputPlText)) return inputPlText;
            if (!toEn) return inputPlText;

            string trimmed = inputPlText.Trim();
            if (PlToEn.TryGetValue(trimmed, out string exact))
            {
                return exact;
            }

            string result = inputPlText;
            foreach (var kv in SortedPhrasesPlToEn)
            {
                if (result.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    result = Regex.Replace(result, Regex.Escape(kv.Key), kv.Value, RegexOptions.IgnoreCase);
                }
            }
            return result;
        }

        public static void ApplyLanguageToVisualTree(DependencyObject root)
        {
            if (root == null) return;
            bool toEn = string.Equals(CurrentLang, "EN", StringComparison.OrdinalIgnoreCase);

            var queue = new Queue<DependencyObject>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                var curr = queue.Dequeue();

                if (curr is FrameworkElement fe && fe.ToolTip is string tipStr && !string.IsNullOrWhiteSpace(tipStr))
                {
                    string origTip = fe.GetValue(OriginalPlToolTipProperty) as string;
                    if (origTip == null)
                    {
                        origTip = tipStr;
                        fe.SetValue(OriginalPlToolTipProperty, origTip);
                    }
                    string targetTip = toEn ? TranslateTextSmart(origTip, true) : origTip;
                    if (!string.Equals(tipStr, targetTip, StringComparison.Ordinal))
                    {
                        fe.ToolTip = targetTip;
                    }
                }

                if (curr is TextBlock tb)
                {
                    if (tb.Inlines != null && tb.Inlines.Count > 1)
                    {
                        foreach (var inline in tb.Inlines)
                        {
                            if (inline is System.Windows.Documents.Run run && !string.IsNullOrWhiteSpace(run.Text))
                            {
                                string origRun = run.GetValue(OriginalPlTextProperty) as string;
                                if (origRun == null)
                                {
                                    origRun = run.Text;
                                    run.SetValue(OriginalPlTextProperty, origRun);
                                }
                                string targetRun = toEn ? TranslateTextSmart(origRun, true) : origRun;
                                if (!string.Equals(run.Text, targetRun, StringComparison.Ordinal))
                                {
                                    run.Text = targetRun;
                                }
                            }
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(tb.Text) && !string.Equals(tb.Tag?.ToString(), "DYNAMIC_NO_I18N", StringComparison.Ordinal))
                    {
                        string origTb = tb.GetValue(OriginalPlTextProperty) as string;
                        string lastApplied = tb.GetValue(LastAppliedI18nTextProperty) as string;
                        if (origTb == null || (lastApplied != null && !string.Equals(tb.Text, lastApplied, StringComparison.Ordinal)))
                        {
                            origTb = tb.Text;
                            tb.SetValue(OriginalPlTextProperty, origTb);
                        }
                        string targetTb = toEn ? TranslateTextSmart(origTb, true) : origTb;
                        tb.SetValue(LastAppliedI18nTextProperty, targetTb);
                        if (!string.Equals(tb.Text, targetTb, StringComparison.Ordinal))
                        {
                            tb.Text = targetTb;
                        }
                    }
                }
                else if (curr is HeaderedContentControl hcc && hcc.Header is string hdrStr && !string.IsNullOrWhiteSpace(hdrStr))
                {
                    string origHdr = hcc.GetValue(OriginalPlTextProperty) as string;
                    if (origHdr == null)
                    {
                        origHdr = hdrStr;
                        hcc.SetValue(OriginalPlTextProperty, origHdr);
                    }
                    string targetHdr = toEn ? TranslateTextSmart(origHdr, true) : origHdr;
                    if (!string.Equals(hdrStr, targetHdr, StringComparison.Ordinal))
                    {
                        hcc.Header = targetHdr;
                    }
                }
                else if (curr is ContentControl cc && !(curr is ComboBoxItem) && !(curr is ComboBox) && cc.Content is string s && !string.IsNullOrWhiteSpace(s))
                {
                    string origContent = cc.GetValue(OriginalPlTextProperty) as string;
                    if (origContent == null)
                    {
                        origContent = s;
                        cc.SetValue(OriginalPlTextProperty, origContent);
                    }
                    string targetContent = toEn ? TranslateTextSmart(origContent, true) : origContent;
                    if (!string.Equals(s, targetContent, StringComparison.Ordinal))
                    {
                        cc.Content = targetContent;
                    }
                }

                int count = 0;
                try { count = VisualTreeHelper.GetChildrenCount(curr); } catch { }
                for (int i = 0; i < count; i++)
                {
                    DependencyObject child = null;
                    try { child = VisualTreeHelper.GetChild(curr, i); } catch { }
                    if (child != null) queue.Enqueue(child);
                }
            }
        }

        private static string LoadSavedLanguage()
        {
            try
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FieldTakHub", "ui_lang.txt");
                if (File.Exists(p))
                {
                    string raw = File.ReadAllText(p, Encoding.UTF8).Trim().ToUpperInvariant();
                    if (raw == "EN" || raw == "PL") return raw;
                }
            }
            catch { }
            return "PL";
        }
    }

    internal static class SarnegDictionaryService
    {
        private static readonly Random Rng = new Random();
        private static int _lastWordIndex = -1;

        public static readonly string[] AttachedSarnegWordsList = new string[]
        {
            "absolutnie", "dostaniemy", "dwukrotnie", "faktycznie", "informacje",
            "instrukcje", "miasteczko", "miasteczku", "najgorszym", "najlepszym",
            "obrzydliwe", "obserwacji", "pierwszych", "podejrzany", "porucznika",
            "potwierdza", "prowadzimy", "prysznicem", "przeciwnym", "przedmioty",
            "przekonamy", "przyjaciel", "przystanek", "publicznej", "spodziewam",
            "sprawdzimy", "stworzenia", "stypendium", "szacunkiem", "tajemniczy",
            "trzymajcie", "utrzymanie", "zachodniej", "zostaniemy",
            "aftershock", "algorithms", "artichokes", "background", "bankruptcy",
            "beachfront", "benchmarks", "binoculars", "birthplace", "blacksmith",
            "blockheads", "blueprints", "boyfriends", "breakdowns", "campground",
            "compatible", "complaints", "cornfields", "decorating", "downstream",
            "earthlings", "exhausting", "flavorings", "flowcharts", "fruitcakes",
            "harvesting", "headstrong", "hyperlinks", "hypocrites", "importance",
            "journalism", "journalist", "lifeguards", "lumberjack", "manuscript",
            "matchboxes", "methodical", "microwaves", "misfortune", "nightclubs",
            "nightmares", "overtaking", "paintbrush", "pathfinder", "playground",
            "playthings", "podcasting", "precaution", "previously", "productive",
            "profitable", "purchasing", "regulation", "scheduling", "scrambling",
            "smartphone", "soundtrack", "stampeding", "stockpiled", "superwoman",
            "tambourine", "timberland", "trampoline", "truckloads", "wanderlust",
            "workplaces"
        };

        public static string NormalizePolishChars(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            return input.ToUpperInvariant()
                .Replace('Ą', 'A').Replace('Ć', 'C').Replace('Ę', 'E')
                .Replace('Ł', 'L').Replace('Ń', 'N').Replace('Ó', 'O')
                .Replace('Ś', 'S').Replace('Ź', 'Z').Replace('Ż', 'Z');
        }

        public static bool Has10UniqueLetters(string word)
        {
            string clean = NormalizePolishChars(word).Trim();
            if (clean.Length != 10) return false;
            return clean.Distinct().Count() == 10 && clean.All(char.IsLetter);
        }

        public static string DrawRandomSarnegWord(string avoidWord = null)
        {
            string[] pool = AttachedSarnegWordsList;
            if (pool.Length == 0) return "PRZEDMIOTY";

            for (int attempt = 0; attempt < 12; attempt++)
            {
                int idx = Rng.Next(pool.Length);
                if (pool.Length > 1 && idx == _lastWordIndex)
                {
                    idx = (idx + 1) % pool.Length;
                }
                _lastWordIndex = idx;
                string candidate = NormalizePolishChars(pool[idx]);
                if (string.IsNullOrEmpty(avoidWord) || !string.Equals(candidate, NormalizePolishChars(avoidWord), StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }
            return NormalizePolishChars(pool[Rng.Next(pool.Length)]);
        }

    }

    // =========================================================================
    // 3. POGODA I ŚWIATŁO DNIA (METOC): prognoza Open-Meteo, Słońce i Księżyc liczone w Builderze
    // =========================================================================
    internal static class OpordMetocWeatherService
    {
        public static readonly HttpClient Http = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "FieldTakHub-OPORD-METOC/3.3");
            return c;
        }

        public static async Task<(bool Ok, double Lat, double Lon, string DisplayName)> GeocodeLocationAsync(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return (false, 0, 0, "");
            try
            {
                string langParam = BuilderI18n.CurrentLang == "EN" ? "en" : "pl";
                string url = "https://geocoding-api.open-meteo.com/v1/search?name=" +
                             Uri.EscapeDataString(query.Trim()) + "&count=1&language=" + langParam + "&format=json";
                string json = await Http.GetStringAsync(url);
                if (JsonNode.Parse(json) is JsonObject root &&
                    root["results"] is JsonArray arr && arr.Count > 0 &&
                    arr[0] is JsonObject first)
                {
                    double lat = first["latitude"]?.GetValue<double>() ?? 0;
                    double lon = first["longitude"]?.GetValue<double>() ?? 0;
                    string name = first["name"]?.ToString() ?? query;
                    string admin = first["admin1"]?.ToString() ?? "";
                    string country = first["country_code"]?.ToString() ?? "";
                    string label = string.IsNullOrWhiteSpace(admin) ? name : (name + " (" + admin + ", " + country + ")");
                    return (true, lat, lon, label);
                }
            }
            catch { }
            return (false, 0, 0, "");
        }

        /// <summary>
        /// Pogoda dnia w punkcie. Bez internetu, bez danych na ten dzień albo dalej niż 16 dni naprzód wynik ma tylko Słońce
        /// i Księżyc (liczone w Builderze) i opis problemu. Wcześniej rozkaz dostawał wtedy wymyślone „umiarkowane
        /// zachmurzenie” i temperatury domyślne, nieodróżnialne od prawdziwej prognozy.
        /// </summary>
        public static async Task<(MetocValues Values, string Problem)> FetchAsync(double lat, double lon, string dateIso)
        {
            DateTime date = OpordScreenSpec.TryIsoDate(dateIso, out DateTime parsed) ? parsed : DateTime.Today;
            var sun = CalculateAstronomicalSunTimes(date, lat, lon);
            var moon = OpordScreenSpec.Moon(date);
            var values = new MetocValues(false, null, null, null, null, null, null, null, null, null, null, null, null, null,
                sun.Sunrise, sun.Sunset, sun.Bmnt, sun.Eent, moon.Phase, moon.Pct);
            string day = OpordScreenSpec.DateInputText(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            double daysAhead = (date.Date - DateTime.Today).TotalDays;
            if (daysAhead > 15)
            {
                return (values, BuilderI18n.T(
                    "Prognoza pogody sięga 16 dni naprzód — na " + day + " Builder wpisał tylko Słońce i Księżyc.",
                    "The forecast covers 16 days ahead — for " + day + " the Builder filled in only the Sun and the Moon."));
            }

            try
            {
                // Archiwum Open-Meteo (ERA5) ma dane z kilkudniowym opóźnieniem — ostatni tydzień daje API prognozy,
                // które sięga do 92 dni wstecz.
                bool archive = daysAhead < -7;
                string daily = "weather_code,temperature_2m_max,temperature_2m_min,apparent_temperature_max,apparent_temperature_min," +
                               "sunrise,sunset,precipitation_sum,wind_speed_10m_max,wind_gusts_10m_max,wind_direction_10m_dominant" +
                               (archive ? "" : ",precipitation_probability_max");
                string isoDay = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                string url = (archive ? "https://archive-api.open-meteo.com/v1/archive" : "https://api.open-meteo.com/v1/forecast") +
                    "?latitude=" + lat.ToString("0.0000", CultureInfo.InvariantCulture) +
                    "&longitude=" + lon.ToString("0.0000", CultureInfo.InvariantCulture) +
                    "&daily=" + daily +
                    "&hourly=relative_humidity_2m,cloud_cover,surface_pressure" +
                    "&timezone=auto&start_date=" + isoDay + "&end_date=" + isoDay;

                string raw = await Http.GetStringAsync(url);
                if (JsonNode.Parse(raw) is not JsonObject root || root["daily"] is not JsonObject days)
                {
                    return (values, BuilderI18n.T(
                        "Open-Meteo nie zwróciło prognozy na " + day + " — Builder wpisał tylko Słońce i Księżyc.",
                        "Open-Meteo returned no forecast for " + day + " — the Builder filled in only the Sun and the Moon."));
                }

                int? code = FirstInt(days["weather_code"] ?? days["weathercode"]);
                double? tMax = First(days["temperature_2m_max"]);
                double? tMin = First(days["temperature_2m_min"]);
                if (code == null && tMax == null && tMin == null)
                {
                    return (values, BuilderI18n.T(
                        "Open-Meteo nie ma jeszcze danych na " + day + " — Builder wpisał tylko Słońce i Księżyc.",
                        "Open-Meteo has no data for " + day + " yet — the Builder filled in only the Sun and the Moon."));
                }

                string sunrise = values.Sunrise, sunset = values.Sunset, bmnt = values.Bmnt, eent = values.Eent;
                if (DateTime.TryParse(FirstText(days["sunrise"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime sr))
                {
                    sunrise = sr.ToString("HH:mm", CultureInfo.InvariantCulture);
                    bmnt = sr.AddMinutes(-34).ToString("HH:mm", CultureInfo.InvariantCulture);
                }
                if (DateTime.TryParse(FirstText(days["sunset"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime ss))
                {
                    sunset = ss.ToString("HH:mm", CultureInfo.InvariantCulture);
                    eent = ss.AddMinutes(34).ToString("HH:mm", CultureInfo.InvariantCulture);
                }

                int? humidity = null, clouds = null;
                double? pressure = null;
                if (root["hourly"] is JsonObject hourly)
                {
                    double? h = Average(hourly["relative_humidity_2m"] ?? hourly["relativehumidity_2m"]);
                    double? c = Average(hourly["cloud_cover"] ?? hourly["cloudcover"]);
                    humidity = h.HasValue ? (int)Math.Round(h.Value) : null;
                    clouds = c.HasValue ? (int)Math.Round(c.Value) : null;
                    pressure = Average(hourly["surface_pressure"]);
                }
                double? windKmh = First(days["wind_speed_10m_max"] ?? days["windspeed_10m_max"]);
                double? gustKmh = First(days["wind_gusts_10m_max"] ?? days["windgusts_10m_max"]);

                var forecast = values with
                {
                    ForecastOk = true,
                    WeatherCode = code,
                    CloudsPct = clouds,
                    PressureHpa = pressure,
                    TempMin = tMin,
                    TempMax = tMax,
                    FeelsMin = First(days["apparent_temperature_min"]),
                    FeelsMax = First(days["apparent_temperature_max"]),
                    HumidityPct = humidity,
                    PrecipMm = First(days["precipitation_sum"]),
                    PrecipChancePct = FirstInt(days["precipitation_probability_max"]),
                    WindDeg = FirstInt(days["wind_direction_10m_dominant"] ?? days["winddirection_10m_dominant"]),
                    WindMs = windKmh / 3.6,
                    GustMs = gustKmh / 3.6,
                    Sunrise = sunrise,
                    Sunset = sunset,
                    Bmnt = bmnt,
                    Eent = eent
                };
                return (forecast, "");
            }
            catch (Exception)
            {
                return (values, BuilderI18n.T(
                    "Nie udało się pobrać prognozy — sprawdź połączenie z internetem. Builder wpisał tylko Słońce i Księżyc.",
                    "Could not download the forecast — check the internet connection. The Builder filled in only the Sun and the Moon."));
            }
        }

        private static (string Bmnt, string Sunrise, string Sunset, string Eent) CalculateAstronomicalSunTimes(DateTime date, double lat, double lon)
        {
            try
            {
                int dayOfYear = date.DayOfYear;
                double gamma = 2.0 * Math.PI / 365.0 * (dayOfYear - 1);
                double eqTime = 229.18 * (0.000075 + 0.001868 * Math.Cos(gamma) - 0.032077 * Math.Sin(gamma) - 0.014615 * Math.Cos(2 * gamma) - 0.040849 * Math.Sin(2 * gamma));
                double decl = 0.006918 - 0.399912 * Math.Cos(gamma) + 0.070257 * Math.Sin(gamma) - 0.006758 * Math.Cos(2 * gamma) + 0.000907 * Math.Sin(2 * gamma);
                double latRad = lat * Math.PI / 180.0;
                double zenithRad = 90.833 * Math.PI / 180.0;
                double cosHa = Math.Clamp((Math.Cos(zenithRad) / (Math.Cos(latRad) * Math.Cos(decl))) - Math.Tan(latRad) * Math.Tan(decl), -1.0, 1.0);
                double haDeg = Math.Acos(cosHa) * 180.0 / Math.PI;
                double tzOffsetHours = TimeZoneInfo.Local.GetUtcOffset(date).TotalHours;
                double srMinutes = 720.0 - 4.0 * (lon + haDeg) - eqTime + tzOffsetHours * 60.0;
                double ssMinutes = 720.0 - 4.0 * (lon - haDeg) - eqTime + tzOffsetHours * 60.0;

                TimeSpan srTs = TimeSpan.FromMinutes(Math.Clamp(srMinutes, 0, 1439));
                TimeSpan ssTs = TimeSpan.FromMinutes(Math.Clamp(ssMinutes, 0, 1439));
                TimeSpan bmntTs = TimeSpan.FromMinutes(Math.Clamp(srMinutes - 34, 0, 1439));
                TimeSpan eentTs = TimeSpan.FromMinutes(Math.Clamp(ssMinutes + 34, 0, 1439));

                return (
                    string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", bmntTs.Hours, bmntTs.Minutes),
                    string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", srTs.Hours, srTs.Minutes),
                    string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", ssTs.Hours, ssTs.Minutes),
                    string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", eentTs.Hours, eentTs.Minutes)
                );
            }
            catch { return ("", "", "", ""); }
        }

        private static double? First(JsonNode n)
        {
            try
            {
                if (n is JsonArray a && a.Count > 0 && a[0] is JsonNode v &&
                    double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    return d;
            }
            catch { }
            return null;
        }

        private static int? FirstInt(JsonNode n)
        {
            double? d = First(n);
            return d.HasValue ? (int)Math.Round(d.Value) : null;
        }

        private static string FirstText(JsonNode n)
        {
            try { if (n is JsonArray a && a.Count > 0 && a[0] is JsonNode v) return v.ToString(); } catch { }
            return "";
        }

        private static double? Average(JsonNode n)
        {
            try
            {
                if (n is JsonArray a && a.Count > 0)
                {
                    var v = new List<double>();
                    foreach (var x in a)
                        if (x != null && double.TryParse(x.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) v.Add(d);
                    if (v.Count > 0) return v.Average();
                }
            }
            catch { }
            return null;
        }
    }

    // =========================================================================
    // 4. MODELE DANYCH OPORD v3.3 — 100% NIEZALEŻNOŚCI KAŻDEGO DNIA OPERACJI
    // =========================================================================
    internal sealed class OpordRosterRow
    {
        public string Callsign { get; set; } = "ALFA-1";
        public string GearAndTasks { get; set; } = "Radio + ATAK";

        public string OperatorOrTeam { get; set; } = "ALFA-1";
        public string PrimaryRole { get; set; } = "Lider (Dowódca polowy)";
        public string SecondaryRole { get; set; } = "RTO (Radiooperator)";
        public string WeaponAndGear { get; set; } = "Szturm (Karabinek) + ATAK + Radio VHF";
    }

    internal sealed class OpordRoleDefinitionRow
    {
        public string RoleName { get; set; } = "Lider (Dowódca polowy)";
        public string Description { get; set; } = "Dowodzi zespołem w trakcie działań, podejmuje kluczowe decyzje, odpowiada za wykonanie zadań.";
        public string DutyMode { get; set; } = "Full-time";
    }

    internal sealed class OpordCodewordRow
    {
        public string CodeWord { get; set; } = "";
        public string CodeLetter { get; set; } = "";
        public string CodeDigit { get; set; } = "";
        public string DuressWord { get; set; } = "";
    }

    /// <summary>Kanał łączności z własnej tabeli dnia („Własne kanały w tym rozkazie”) — te same pola co kanał w karcie strony.</summary>
    internal sealed class OpordChannelRow
    {
        public string RoleName { get; set; } = "";
        public string BandType { get; set; } = "";
        public string FreqMhz { get; set; } = "";
        public string ToneOrCode { get; set; } = "";
    }

    // Każdy dzień operacji posiada własny, w 100% niezależny zestaw wszystkich sekcji rozkazu OPORD.
    // Pola z komentarzem „telefon” czyta aplikacja Android z opord.json (Opord.kt) — nazw nie zmieniać.
    internal sealed class OpordDayPlanModel
    {
        public string MetocQuickSummary { get; set; } = "";
        public string CoordinationMeasures { get; set; } = "";

        // Telefon: kanały dnia. Builder wypełnia je przy eksporcie z tabeli kanałów (karta strony albo własne kanały dnia).
        public string PrimaryChannel { get; set; } = "";
        public string AlternateChannel { get; set; } = "";
        public string HqChannel { get; set; } = "";
        public string SyncedCommsMatrixSummary { get; set; } = "";
        public bool IncludeCustomChannelsTable { get; set; } = false;
        public string CustomChannelsTableText { get; set; } = "";
        public List<OpordChannelRow> CustomChannels { get; set; } = new List<OpordChannelRow>();

        // Załącznik 3 (mapa) dnia. Obraz leży w pliku projektu raz (OpordProjectStore), dzień trzyma tylko jego skrót.
        public bool IncludeAnnex3Map { get; set; } = false;
        public string Annex3MapTitle { get; set; } = "Mapa taktyczna rejonu działań (AO)";
        public string Annex3MapNotes { get; set; } = "Mapa taktyczna z siatką współrzędnych i granicą AO.";
        public string Annex3MapImageId { get; set; } = "";
        public string Annex3MapSource { get; set; } = "";

        public string DayTitle { get; set; } = "Dzień 1";
        public bool IncludeInExport { get; set; } = true;
        public string DateIso { get; set; } = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // 0. Nagłówek i klauzula dnia
        public bool IsSecretClassification { get; set; } = false;
        public string Classification { get; set; } = "JAWNE / UNCLASSIFIED — MILSIM DRUŻYNOWY OPORD";
        public string OperationNumber { get; set; } = "OPORD 01-2026";
        public string DtgIssued { get; set; } = DateTime.Now.ToString("ddHHmm'Z' MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
        public string IssuingHq { get; set; } = "TOC / SZTAB DRUŻYNY";
        public string MapReferences { get; set; } = "Mapa Taktyczna MGRS 1:5000 (W załączeniu .FTAK / .KMZ / .GPX)";
        public string DaySpecificTasks { get; set; } = "• 08:30 — Odprawa sztabowa i sprawdzenie łączności\n• 09:00 — Wejście w rejon działań\n• 14:00 — Rotacja i realizacja zadań głównych";

        // I. Sytuacja i METOC dnia. Pusta miejscowość = rejon to obszar AO zaznaczony w generatorze map.
        public string LocationName { get; set; } = "";
        public string LocationLat { get; set; } = "";
        public string LocationLon { get; set; } = "";
        public string AreaOfInterestPoiDesc { get; set; } = "Punkty kluczowe (FOB, Respawn, OBJ ALPHA, LZ) zdefiniowane w załączonym pliku .KMZ (ATAK) oraz .GPX (Garmin/Suunto).";
        public string TerrainAndWeather { get; set; } = "Wielkość AO: ok. 2x2 km. Rodzaj: las mieszany, polany, zabudowania leśne. Ukształtowanie: pagórkowate ze skarpami.";
        public string MetocCondition { get; set; } = "";
        public string MetocTemperature { get; set; } = "";
        public string MetocWind { get; set; } = "";
        public string MetocHumidityPrecip { get; set; } = "";
        public string MetocSunTimes { get; set; } = "";
        public string MetocMoonPhase { get; set; } = "";
        /// <summary>Skąd i kiedy jest pogoda dnia („Open-Meteo · pobrano 29.11 14:31”).</summary>
        public string MetocSource { get; set; } = "";
        /// <summary>Dzień, na który pobrano pogodę — po zmianie daty dnia ekran prosi o nową prognozę.</summary>
        public string MetocForDate { get; set; } = "";
        public string EnemyForces { get; set; } = "1. Skład, dyspozycja i siła: Pluton lekki przeciwnika podzielony na patrole 4-6 osobowe.\n2. Lokalizacje i możliwości: Posterunki na skrzyżowaniach dróg.\n3. Kursy działań wroga (COA): Obrona rejonu centralnego i zasadzki.";
        public string FriendlyForces { get; set; } = "1. Misja i zamiar wyższego dowództwa (HQ): Opanowanie i kontrola sektora przed zmrokiem.\n2. Misja sąsiednich jednostek: Wsparcie na skrzydłach.";

        // II. Misja (5W) dnia
        public string MissionLoreDesc { get; set; } = "Opis fabularny (opcjonalnie): Działania rozpoznawczo-dywersyjne na zapleczu ugrupowania przeciwnika.";
        public string MissionWho { get; set; } = "Drużyna zadaniowa BLUFOR";
        public string MissionWhat { get; set; } = "zlokalizuje i zabezpieczy kody sektorowe oraz utrzyma obiekt OBJ ALPHA";
        public string MissionWhen { get; set; } = "w godzinach operacyjnych 09:00 - 17:00";
        public string MissionWhere { get; set; } = "w wyznaczonym obszarze AO (siatka MGRS)";
        public string MissionWhy { get; set; } = "w celu uzyskania przewagi punktowej i odcięcia zaopatrzenia przeciwnika.";
        public string MissionFullStatement { get; set; } = "";
        public string AdditionalTasksSummary { get; set; } = "• Zadanie poboczne 1: Rozpoznanie stanowisk dowodzenia wroga (Foto).\n• Zadanie poboczne 2: Przejęcie pojemnika fabularnego (szczegóły w Załączniku 2).";

        // III. Wykonanie, Skład, Łączność, SARNEG i Hasła dnia
        public string CommandersIntent { get; set; } = "Jedziemy działać zespołowo, przećwiczyć nawigację MGRS/ATAK i zrealizować 100% zadań głównych bez zbędnych strat.";
        public string ConceptOfOperations { get; set; } = "Priorytety i styl działania: Skryte przemieszczanie czujką z przodu. Unikamy niepotrzebnego kontaktu ogniowego podczas marszu do celu.";
        public string TasksToSubordinateUnits { get; set; } = "• Sekcja Szturmowa: Wejście na obiekt i czyszczenie przedpola.\n• Wsparcie / DMR: Osłona skrzydeł.";
        public string CoordinatingAndRoe { get; set; } = "• Obowiązkowa ochrona wzroku przez cały czas trwania gry.\n• Weryfikacja pozycji sojuszników w ATAK.";
        public string SuccessionOfCommand { get; set; } = "Dowódca (Lider)  ->  1. Zastępca (Navi / RTO)  ->  2. Zastępca (Dowódca sekcji)";

        public bool EnableSquadRosterTable { get; set; } = true;
        public List<OpordRosterRow> SquadRoster { get; set; } = new List<OpordRosterRow>();

        public string PrimaryRadioFreq { get; set; } = "446.00625 MHz (PMR CH 1)";
        public string BackupRadioFreq { get; set; } = "446.03125 MHz (PMR CH 3)";
        public string HqRadioFreq { get; set; } = "446.09375 MHz (PMR CH 8)";

        public string TargetCodeNames { get; set; } = "• OBJ ALPHA = 'ZAMEK'   |   • Punkt Zbiórki (RP) = 'KUŹNIA'   |   • FOB / Respawn = 'BAZA'";
        public string SarnegKeyWord10 { get; set; } = "PRZEDMIOTY";
        public List<OpordCodewordRow> CodewordsTable { get; set; } = new List<OpordCodewordRow>();
        public string ChallengeAndPassword { get; set; } = "a) Werbalne (Wywołanie - Odpowiedź - Potwierdzenie): GROM - BŁYSK - TARCZA (Suma cyfr: 7)\nb) Niewerbalne (Wywołanie - Odzew): 2 błyski czerwonym światłem - 1 błysk + podniesienie lewej ręki";
        public string MedevacRules { get; set; } = "Pierwsze trafienie: opatrunek przez medyka lub członka drużyny (czas 2 min). Drugie trafienie: odejście na Respawn. W razie wypadku: przycisk 🚨 SOS MGRS w Field TAK Hub.";

        // IV. Logistyka i Załączniki dnia
        public string RespawnAndSupply { get; set; } = "Styl wyposażenia: Na 12h w terenie (woda min. 2L, racja żywnościowa, zapasowe baterie do radia i powerbank do ATAK).";
        public string SquadGearChecklist { get; set; } = "SZPEJLISTA: Okulary ochronne, czerwona szmatka (dead-rag), latarka czerwona, radio PMR/VHF, telefon z Field TAK Hub & ATAK-CIV, kompas.";
        public string SpecialEquipment { get; set; } = "Wyposażenie specjalne: Rekwizyty misyjne ze sztabu, znaczniki chemiczne (lightstick), aparat/telefon dla Fotografa.";
        public string TravelAndParking { get; set; } = "1. Parking: Zgodnie z pinezką zbiórki w paczce .GPX / .KMZ.\n2. Odległość z parkingu na miejsce gry: ok. 300 m.\n3. Transport: Auto 1, Auto 2.";
        public string GameRulesLink { get; set; } = "https://";

        public bool EnableRolesAnnex { get; set; } = false;
        public List<OpordRoleDefinitionRow> CustomRolesAnnex { get; set; } = new List<OpordRoleDefinitionRow>();
        public string Annex2TasksAnalysis { get; set; } = "ZAŁĄCZNIK 2 — OPRACOWANIE ZADAŃ:\n• Analiza priorytetów punktowych, okna czasowe na wykonanie misji specjalnych oraz podział zespołów na zadania równoległe.";
    }

    internal sealed class OpordParagraphModel
    {
        public string EventName { get; set; } = "Operacja Taktyczna";

        public string TargetFaction { get; set; } = "BLUFOR";
        public List<OpordDayPlanModel> Days { get; set; } = new List<OpordDayPlanModel>();
        public int ActiveDayIndex { get; set; } = 0;
        public string MetocCondition { get; set; } = "-";
        public string MetocTemperature { get; set; } = "-";
        public string MetocWind { get; set; } = "-";
        public string MetocHumidityPrecip { get; set; } = "-";
        public string MetocSunTimes { get; set; } = "-";
        public string MetocMoonPhase { get; set; } = "-";
        public string TasksToSubordinateUnits { get; set; } = "";
        public string CoordinatingAndRoe { get; set; } = "";
        public List<OpordCodewordRow> CodewordsTable { get; set; } = new List<OpordCodewordRow>();

        // Pola zachowane dla kompatybilności wstecznej przy odczycie starszych plików JSON
        public bool IsSecretClassification { get; set; } = false;
        public string Classification { get; set; } = "JAWNE / UNCLASSIFIED — MILSIM DRUŻYNOWY OPORD";
        public string OperationNumber { get; set; } = "OPORD 01-2026";
        public string OperationDateIso { get; set; } = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public string LocationName { get; set; } = "";
        public string LocationLat { get; set; } = "49.8494";
        public string LocationLon { get; set; } = "18.8127";
        public string DtgIssued { get; set; } = DateTime.Now.ToString("ddHHmm'Z' MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
        public string IssuingHq { get; set; } = "TOC / SZTAB DRUŻYNY";
        public string MapReferences { get; set; } = "Mapa Taktyczna MGRS 1:5000 (W załączeniu .FTAK / .KMZ / .GPX)";
        public string AreaOfInterestPoiDesc { get; set; } = "";
        public string TerrainAndWeather { get; set; } = "";
        public string EnemyForces { get; set; } = "";
        public string FriendlyForces { get; set; } = "";
        public string MissionLoreDesc { get; set; } = "";
        public string MissionWho { get; set; } = "Drużyna zadaniowa BLUFOR";
        public string MissionWhat { get; set; } = "zlokalizuje i zabezpieczy kody sektorowe oraz utrzyma obiekt OBJ ALPHA";
        public string MissionWhen { get; set; } = "w godzinach operacyjnych 09:00 - 17:00";
        public string MissionWhere { get; set; } = "w wyznaczonym obszarze AO (siatka MGRS)";
        public string MissionWhy { get; set; } = "w celu uzyskania przewagi punktowej i odcięcia zaopatrzenia przeciwnika.";
        public string MissionFullStatement { get; set; } = "";
        public string AdditionalTasksSummary { get; set; } = "";
        public string CommandersIntent { get; set; } = "";
        public string ConceptOfOperations { get; set; } = "";
        public string SuccessionOfCommand { get; set; } = "";
        public bool EnableSquadRosterTable { get; set; } = true;
        public List<OpordRosterRow> SquadRoster { get; set; } = new List<OpordRosterRow>();
        public string PrimaryRadioFreq { get; set; } = "446.00625 MHz (PMR CH 1)";
        public string BackupRadioFreq { get; set; } = "446.03125 MHz (PMR CH 3)";
        public string HqRadioFreq { get; set; } = "446.09375 MHz (PMR CH 8)";
        public string TargetCodeNames { get; set; } = "";
        public string SarnegKeyWord10 { get; set; } = "PRZEDMIOTY";
        public string ChallengeAndPassword { get; set; } = "";
        public string MedevacRules { get; set; } = "";
        public string RespawnAndSupply { get; set; } = "";
        public string SquadGearChecklist { get; set; } = "";
        public string SpecialEquipment { get; set; } = "";
        public string TravelAndParking { get; set; } = "";
        public string GameRulesLink { get; set; } = "https://";
        public bool EnableRolesAnnex { get; set; } = false;
        public List<OpordRoleDefinitionRow> CustomRolesAnnex { get; set; } = new List<OpordRoleDefinitionRow>();
        public string Annex2TasksAnalysis { get; set; } = "";
    }

    // =========================================================================
    // 5. ROZKAZY STRON: MODELE W PAMIĘCI, NOWE DNI, WZORY PL/EN I SERWER LAN OPORD
    //    Zapis do pliku projektu — OpordProjectStore, wydruk i Discord — OpordExport, ekran — OpordView.
    // =========================================================================
    internal static partial class OpordBuilderManager
    {
        private static readonly Dictionary<string, OpordParagraphModel> ModelsByFaction = new Dictionary<string, OpordParagraphModel>(StringComparer.OrdinalIgnoreCase);
        private static string _activeOpordFaction = "BLUFOR";

        private static TcpListener _opordLanListener;
        private static volatile bool _opordLanServerRunning;
        private static int _opordLanPort = 8769;
        private static Window _lastActiveWindowRef;

        public static readonly (string RoleName, string Mode, string Description)[] DefaultMilsimRolesCatalog = new[]
        {
            ("Lider (Dowódca polowy)", "Full-time", "Dowodzi zespołem w trakcie działań, podejmuje kluczowe decyzje, odpowiada za wykonanie zadań."),
            ("Navi (Nawigator)", "Full-time", "Nadzoruje mapę, informacje o POI, wyznacza trasy, nadzoruje kierunek marszu."),
            ("RTO (Radiooperator)", "Full-time", "Odpowiada za kontakt ze sztabem, odbieranie rozkazów i podawanie kluczowych informacji, zna szyfrowanie."),
            ("Med (Medyk)", "Sytuacyjne", "Odpowiada za sprawy medyczne: leczenie, opatrunki, ilość dostępnych respów, karty ran itp."),
            ("Adiutant", "Sytuacyjne", "Szczegółowo analizuje treść zadań oraz dodatkowych informacji, spisuje kluczowe dane i punkty, przekazuje dowódcy."),
            ("LARP (Aktor)", "Sytuacyjne", "Osoba do larpowania, kontaktu z NPC oraz innymi osobami larpującymi, znająca fabułę gry."),
            ("Foto (Fotograf)", "Sytuacyjne", "Osoba odpowiedzialna za dokumentowanie działań (np. zdjęcia celów, kodów), wypełnianie dokumentów dot. misji."),
            ("Tragarz", "Sytuacyjne", "Osoba odpowiedzialna za przedmioty wymagane do zadań: transport i przygotowanie przedmiotów fabularnych."),
            ("O-O (Organizator Obrony)", "Sytuacyjne", "Odpowiada za ustanawianie obrony w trakcie postoju: rozstawienie na sektory, wysunięcie czujki, obstawianie wzgórz."),
            ("Czujka", "Przechodnie", "Przewodzi podczas marszu, koryguje trasę, szuka przejścia, wypatruje zagrożenia z przodu.")
        };

        /// <summary>Strona, której rozkaz jest na ekranie. Serwer LAN wydaje go dla adresu bez nazwy strony.</summary>
        internal static string ActiveOpordFactionName
        {
            get => _activeOpordFaction;
            set => _activeOpordFaction = string.IsNullOrWhiteSpace(value) ? "BLUFOR" : value.Trim();
        }

        /// <summary>Ekran „Rozkaz OPORD” — jeden na okno. Pasek boczny i dawny wtryskiwacz modułów pytają o niego przy przełączaniu.</summary>
        public static Border CreateOrGetOpordOverlayView(Window win)
        {
            if (win != null) _lastActiveWindowRef = win;
            return OpordView.GetOrCreate(win);
        }

        internal static IReadOnlyCollection<OpordParagraphModel> AllModels => ModelsByFaction.Values;

        /// <summary>Rozkazy z pliku projektu albo z autozapisu sesji — zastępują wszystkie dotychczasowe.</summary>
        internal static void ReplaceModels(IEnumerable<OpordParagraphModel> models)
        {
            ModelsByFaction.Clear();
            foreach (var model in models ?? Enumerable.Empty<OpordParagraphModel>())
            {
                string key = (model?.TargetFaction ?? "").Trim();
                if (key.Length == 0 || ModelsByFaction.ContainsKey(key)) continue;
                model.TargetFaction = key;
                EnsureDefaultCollectionsInitialized(model);
                ModelsByFaction[key] = model;
            }
        }

        internal static void ClearModels() => ModelsByFaction.Clear();

        /// <summary>
        /// Zmiana nazwy strony w karcie generatora paczek: rozkaz idzie za stroną (wcześniej strona po zmianie nazwy dostawała
        /// nowy, pusty rozkaz, a stary zostawał pod dawną nazwą). Wywołujący sprawdza, że żadna inna strona nie nosi nowej nazwy.
        /// </summary>
        internal static bool RenameModel(string oldName, string newName)
        {
            string from = (oldName ?? "").Trim();
            string to = (newName ?? "").Trim();
            if (from.Length == 0 || to.Length == 0 || string.Equals(from, to, StringComparison.Ordinal)) return false;
            if (!ModelsByFaction.TryGetValue(from, out var model)) return false;

            ModelsByFaction.Remove(from);
            ModelsByFaction.Remove(to);
            foreach (var day in model.Days ?? new List<OpordDayPlanModel>())
            {
                string who = (day.MissionWho ?? "").Trim();
                if (string.Equals(who, "Drużyna " + from, StringComparison.OrdinalIgnoreCase)) day.MissionWho = "Drużyna " + to;
                else if (string.Equals(who, "Squad " + from, StringComparison.OrdinalIgnoreCase)) day.MissionWho = "Squad " + to;
                day.MissionFullStatement = MissionSentence(day);
            }
            model.TargetFaction = to;
            ModelsByFaction[to] = model;
            if (string.Equals(_activeOpordFaction, from, StringComparison.OrdinalIgnoreCase)) _activeOpordFaction = to;
            return true;
        }

        internal static readonly (string Pl, string En)[] OpordBilingualPairs = new (string Pl, string En)[]
        {
            // Nazwy ról drużynowych i trybów pracy
            ("Lider (Dowódca polowy)", "Leader (Field Commander)"),
            ("Navi (Nawigator)", "Navi (Navigator)"),
            ("RTO (Radiooperator)", "RTO (Radio Operator)"),
            ("Med (Medyk)", "Med (Medic)"),
            ("Adiutant", "Adjutant"),
            ("LARP (Aktor)", "LARP (Roleplayer)"),
            ("Foto (Fotograf)", "Photo (Photographer)"),
            ("Tragarz", "Carrier (Mission Props)"),
            ("O-O (Organizator Obrony)", "D-O (Defense Organizer)"),
            ("Czujka", "Pointman (Scout)"),
            ("Szturmowiec", "Rifleman (Assault)"),
            ("Strzelec wyborowy (DMR)", "Designated Marksman (DMR)"),
            ("Snajper", "Sniper"),
            ("Wsparcie (KM)", "Support (LMG)"),
            ("Brak", "None"),
            ("Sytuacyjne", "Situational"),
            ("Przechodnie", "Rotational"),

            // Opisy ról w Załączniku 1
            ("Dowodzi zespołem w trakcie działań, podejmuje kluczowe decyzje, odpowiada za wykonanie zadań.", "Commands the squad during operations, makes key tactical decisions, responsible for mission accomplishment."),
            ("Nadzoruje mapę, informacje o POI, wyznacza trasy, nadzoruje kierunek marszu.", "Monitors the map and POI data, plots routes, and maintains marching azimuth."),
            ("Odpowiada za kontakt ze sztabem, odbieranie rozkazów i podawanie kluczowych informacji, zna szyfrowanie.", "Maintains comms with HQ, receives orders, relays key sitreps, handles SARNEG encryption."),
            ("Odpowiada za sprawy medyczne: leczenie, opatrunki, ilość dostępnych respów, karty ran itp.", "Handles squad medical procedures: bandages, respawn counters, and MEDEVAC rules."),
            ("Szczegółowo analizuje treść zadań oraz dodatkowych informacji, spisuje kluczowe dane i punkty, przekazuje dowódcy.", "Analyzes mission briefs and intel, logs key points and time windows, advises the squad leader."),
            ("Osoba do larpowania, kontaktu z NPC oraz innymi osobami larpującymi, znająca fabułę gry.", "Handles in-character roleplay, interacts with NPCs, and tracks game lore."),
            ("Osoba odpowiedzialna za dokumentowanie działań (np. zdjęcia celów, kodów), wypełnianie dokumentów dot. misji.", "Documents mission objectives (photos of targets/codes) and completes field paperwork."),
            ("Osoba odpowiedzialna za przedmioty wymagane do zadań: transport i przygotowanie przedmiotów fabularnych.", "Carries, secures, and prepares mission props and special equipment."),
            ("Odpowiada za ustanawianie obrony w trakcie postoju: rozstawienie na sektory, wysunięcie czujki, obstawianie wzgórz.", "Establishes 360° perimeter defense during halts, assigns sectors and outposts."),
            ("Przewodzi podczas marszu, koryguje trasę, szuka przejścia, wypatruje zagrożenia z przodu.", "Leads the formation on the move, picks safe terrain paths, and spots forward threats."),

            // Domyślny sprzęt w tabeli składu
            ("Karabinek szturmowy + ATAK", "Assault Rifle + ATAK"),
            ("Karabinek szturmowy + Garmin/ATAK", "Assault Rifle + Garmin/ATAK"),
            ("Karabinek szturmowy + Radio DualBand + LoRa", "Assault Rifle + DualBand Radio + LoRa"),
            ("DMR / Wsparcie + Pakiet Medyczny", "DMR / Support + Medic Kit"),
            ("Karabinek szturmowy + Radio", "Assault Rifle + Radio"),

            // Wzory treści nowego rozkazu
            ("JAWNE / UNCLASSIFIED — MILSIM DRUŻYNOWY OPORD", "UNCLASSIFIED / JAWNE — MILSIM SQUAD OPORD"),
            ("TOC / SZTAB DRUŻYNY", "TOC / SQUAD HQ"),
            ("Mapa Taktyczna MGRS 1:5000 (W załączeniu .FTAK / .KMZ / .GPX)", "1:5000 MGRS Tactical Map (Attached in .FTAK / .KMZ / .GPX)"),
            ("Brak pobranego raportu (kliknij przycisk METOC dla tego dnia)", "No METOC report fetched yet (click METOC button for this day)"),
            ("• 08:30 — Odprawa sztabowa i sprawdzenie łączności\n• 09:00 — Wejście w rejon działań\n• 14:00 — Rotacja i realizacja zadań głównych", "• 08:30 — HQ briefing and radio check\n• 09:00 — Infiltration into AO\n• 14:00 — Rotation and primary mission execution"),
            ("Punkty kluczowe (FOB, Respawn, OBJ ALPHA, LZ) zdefiniowane w załączonym pliku .KMZ (ATAK) oraz .GPX (Garmin/Suunto).", "Key waypoints (FOB, Respawn, OBJ ALPHA, LZ) defined in the attached .KMZ (ATAK) and .GPX (Garmin/Suunto) files."),
            ("Wielkość AO: ok. 2x2 km. Rodzaj: las mieszany, polany, zabudowania leśne. Ukształtowanie: pagórkowate ze skarpami.", "AO Size: approx. 2x2 km. Terrain: mixed forest, clearings, forest structures. Relief: hilly with ridges."),
            ("1. Skład, dyspozycja i siła: Pluton lekki przeciwnika podzielony na patrole 4-6 osobowe.\n2. Lokalizacje i możliwości: Posterunki na skrzyżowaniach dróg.\n3. Kursy działań wroga (COA): Obrona rejonu centralnego i zasadzki.", "1. Composition & strength: Enemy light platoon split into 4-6 man patrols.\n2. Locations & capabilities: Outposts at road intersections.\n3. Enemy COA: Defense of central sector and ambushes."),
            ("1. Misja i zamiar wyższego dowództwa (HQ): Opanowanie i kontrola sektora przed zmrokiem.\n2. Misja sąsiednich jednostek: Wsparcie na skrzydłach.", "1. Higher HQ mission & intent: Secure and control the sector before nightfall.\n2. Adjacent units mission: Flank support."),
            ("Opis fabularny (opcjonalnie): Działania rozpoznawczo-dywersyjne na zapleczu ugrupowania przeciwnika.", "Story / Lore (optional): Reconnaissance and sabotage operations behind enemy lines."),
            ("zlokalizuje i zabezpieczy kody sektorowe oraz utrzyma obiekt OBJ ALPHA", "will locate and secure sector codes and hold OBJ ALPHA"),
            ("w godzinach operacyjnych 09:00 - 17:00", "during operational hours 09:00 - 17:00"),
            ("w wyznaczonym obszarze AO (siatka MGRS)", "within the designated AO (MGRS grid)"),
            ("w celu uzyskania przewagi punktowej i odcięcia zaopatrzenia przeciwnika.", "in order to gain tactical score superiority and cut off enemy supply lines."),
            ("• Zadanie poboczne 1: Rozpoznanie stanowisk dowodzenia wroga (Foto).\n• Zadanie poboczne 2: Przejęcie pojemnika fabularnego (szczegóły w Załączniku 2).", "• Secondary Task 1: Photographic recon of enemy command posts (Photo).\n• Secondary Task 2: Secure mission container (details in Annex 2)."),
            ("Jedziemy działać zespołowo, przećwiczyć nawigację MGRS/ATAK i zrealizować 100% zadań głównych bez zbędnych strat.", "Operate as a cohesive squad, practice MGRS/ATAK navigation, and accomplish 100% of primary objectives with minimal casualties."),
            ("Priorytety i styl działania: Skryte przemieszczanie czujką z przodu. Unikamy niepotrzebnego kontaktu ogniowego podczas marszu do celu.", "Priorities & style of action: Stealth movement with pointman ahead. Avoid unnecessary firefights while moving to the objective."),
            ("• Sekcja Szturmowa: Wejście na obiekt i czyszczenie przedpola.\n• Wsparcie / DMR: Osłona skrzydeł.", "• Assault section: Enter the objective and clear the approach.\n• Support / DMR: Cover the flanks."),
            ("• Obowiązkowa ochrona wzroku przez cały czas trwania gry.\n• Weryfikacja pozycji sojuszników w ATAK.", "• Eye protection at all times during the game.\n• Check friendly positions in ATAK."),
            ("Dowódca (Lider)  ->  1. Zastępca (Navi / RTO)  ->  2. Zastępca (Dowódca sekcji)", "Squad Leader  ->  1st Deputy (Navi / RTO)  ->  2nd Deputy (Fireteam Leader)"),
            ("• OBJ ALPHA = 'ZAMEK'   |   • Punkt Zbiórki (RP) = 'KUŹNIA'   |   • FOB / Respawn = 'BAZA'", "• OBJ ALPHA = 'CASTLE'   |   • Rally Point (RP) = 'FORGE'   |   • FOB / Respawn = 'BASE'"),
            ("a) Werbalne (Wywołanie - Odpowiedź - Potwierdzenie): GROM - BŁYSK - TARCZA (Suma cyfr: 7)\nb) Niewerbalne (Wywołanie - Odzew): 2 błyski czerwonym światłem - 1 błysk + podniesienie lewej ręki", "a) Verbal (Challenge - Reply - Confirm): THUNDER - FLASH - SHIELD (Running number: 7)\nb) Non-verbal (Challenge - Reply): 2 red light flashes - 1 flash + raised left hand"),
            ("Pierwsze trafienie: opatrunek przez medyka lub członka drużyny (czas 2 min). Drugie trafienie: odejście na Respawn. W razie wypadku: przycisk 🚨 SOS MGRS w Field TAK Hub.", "First hit: bandage applied by medic or teammate (2 min). Second hit: bleed out to Respawn. Real emergency: use 🚨 SOS MGRS button in Field TAK Hub."),
            ("Styl wyposażenia: Na 12h w terenie (woda min. 2L, racja żywnościowa, zapasowe baterie do radia i powerbank do ATAK).", "Loadout style: 12h self-sustained field gear (min. 2L water, field ration, spare radio batteries, powerbank for ATAK)."),
            ("SZPEJLISTA: Okulary ochronne, czerwona szmatka (dead-rag), latarka czerwona, radio PMR/VHF, telefon z Field TAK Hub & ATAK-CIV, kompas.", "GEAR CHECKLIST: Eyepro, red dead-rag, red flashlight, PMR/VHF radio, phone with Field TAK Hub & ATAK-CIV, compass."),
            ("Wyposażenie specjalne: Rekwizyty misyjne ze sztabu, znaczniki chemiczne (lightstick), aparat/telefon dla Fotografa.", "Special equipment: HQ mission props, chemlights, camera/phone for Photographer."),
            ("1. Parking: Zgodnie z pinezką zbiórki w paczce .GPX / .KMZ.\n2. Odległość z parkingu na miejsce gry: ok. 300 m.\n3. Transport: Auto 1, Auto 2.", "1. Parking: At the rally pin in the .GPX / .KMZ package.\n2. Distance from parking to AO: approx. 300 m.\n3. Vehicles: Car 1, Car 2."),
            ("ZAŁĄCZNIK 2 — OPRACOWANIE ZADAŃ:\n• Analiza priorytetów punktowych, okna czasowe na wykonanie misji specjalnych oraz podział zespołów na zadania równoległe.", "ANNEX 2 — TASKS BREAKDOWN:\n• Objective scoring priority analysis, time windows for special missions, and fireteam split for parallel tasks."),
            ("Mapa taktyczna rejonu działań (AO)", "Tactical map of the area of operations (AO)"),
            ("Mapa taktyczna z siatką współrzędnych i granicą AO.", "Tactical map with the coordinate grid and the AO boundary.")
        };

        /// <summary>Wzór treści w drugim języku (te same wzory co w nowym rozkazie); tekst organizatora zostaje bez zmian.</summary>
        internal static string MapBilingualString(string currentVal, bool toEn)
        {
            if (string.IsNullOrWhiteSpace(currentVal)) return currentVal;
            string trimmed = currentVal.Replace("\r\n", "\n").Trim();

            foreach (var pair in OpordBilingualPairs)
            {
                if (toEn && string.Equals(trimmed, pair.Pl, StringComparison.OrdinalIgnoreCase))
                    return pair.En;
                if (!toEn && string.Equals(trimmed, pair.En, StringComparison.OrdinalIgnoreCase))
                    return pair.Pl;
            }

            if (toEn && trimmed.StartsWith("Drużyna ", StringComparison.OrdinalIgnoreCase))
                return "Squad " + trimmed.Substring("Drużyna ".Length);
            if (!toEn && trimmed.StartsWith("Squad ", StringComparison.OrdinalIgnoreCase))
                return "Drużyna " + trimmed.Substring("Squad ".Length);

            if (toEn && Regex.IsMatch(trimmed, @"^Dzień\s+(\d+)$", RegexOptions.IgnoreCase))
                return Regex.Replace(trimmed, @"^Dzień\s+(\d+)$", "Day $1", RegexOptions.IgnoreCase);
            if (!toEn && Regex.IsMatch(trimmed, @"^Day\s+(\d+)$", RegexOptions.IgnoreCase))
                return Regex.Replace(trimmed, @"^Day\s+(\d+)$", "Dzień $1", RegexOptions.IgnoreCase);

            return currentVal;
        }

        /// <summary>
        /// Wzory treści w języku interfejsu (po przełączeniu PL/EN). Zmienia tylko teksty równe wzorom. Zwraca true, gdy coś
        /// się zmieniło — ekran zapisuje wtedy projekt. Zadanie główne powstaje zawsze z pól 5W (dawniej to pole nadpisywało
        /// tekst wpisany ręcznie w „B. Główne zadanie”).
        /// </summary>
        public static bool TranslateOpordModelToCurrentLanguage(OpordParagraphModel m)
        {
            if (m == null || m.Days == null) return false;
            bool toEn = string.Equals(BuilderI18n.CurrentLang, "EN", StringComparison.OrdinalIgnoreCase);
            bool changed = false;

            string Map(string value)
            {
                string mapped = MapBilingualString(value, toEn);
                if (!string.Equals(mapped, value, StringComparison.Ordinal)) changed = true;
                return mapped;
            }

            foreach (var d in m.Days)
            {
                d.DayTitle = Map(d.DayTitle);
                d.Classification = Map(d.Classification);
                d.IssuingHq = Map(d.IssuingHq);
                d.MapReferences = Map(d.MapReferences);
                d.DaySpecificTasks = Map(d.DaySpecificTasks);
                d.AreaOfInterestPoiDesc = Map(d.AreaOfInterestPoiDesc);
                d.TerrainAndWeather = Map(d.TerrainAndWeather);
                d.EnemyForces = Map(d.EnemyForces);
                d.FriendlyForces = Map(d.FriendlyForces);
                d.MissionLoreDesc = Map(d.MissionLoreDesc);
                d.MissionWho = Map(d.MissionWho);
                d.MissionWhat = Map(d.MissionWhat);
                d.MissionWhen = Map(d.MissionWhen);
                d.MissionWhere = Map(d.MissionWhere);
                d.MissionWhy = Map(d.MissionWhy);
                d.AdditionalTasksSummary = Map(d.AdditionalTasksSummary);
                d.CommandersIntent = Map(d.CommandersIntent);
                d.ConceptOfOperations = Map(d.ConceptOfOperations);
                d.TasksToSubordinateUnits = Map(d.TasksToSubordinateUnits);
                d.CoordinatingAndRoe = Map(d.CoordinatingAndRoe);
                d.SuccessionOfCommand = Map(d.SuccessionOfCommand);
                d.TargetCodeNames = Map(d.TargetCodeNames);
                d.ChallengeAndPassword = Map(d.ChallengeAndPassword);
                d.MedevacRules = Map(d.MedevacRules);
                d.RespawnAndSupply = Map(d.RespawnAndSupply);
                d.SquadGearChecklist = Map(d.SquadGearChecklist);
                d.SpecialEquipment = Map(d.SpecialEquipment);
                d.TravelAndParking = Map(d.TravelAndParking);
                d.Annex2TasksAnalysis = Map(d.Annex2TasksAnalysis);
                d.Annex3MapTitle = Map(d.Annex3MapTitle);
                d.Annex3MapNotes = Map(d.Annex3MapNotes);

                foreach (var r in d.SquadRoster ?? new List<OpordRosterRow>())
                {
                    r.PrimaryRole = Map(r.PrimaryRole);
                    r.SecondaryRole = Map(r.SecondaryRole);
                    r.WeaponAndGear = Map(r.WeaponAndGear);
                }

                foreach (var rd in d.CustomRolesAnnex ?? new List<OpordRoleDefinitionRow>())
                {
                    rd.RoleName = Map(rd.RoleName);
                    rd.Description = Map(rd.Description);
                    rd.DutyMode = Map(rd.DutyMode);
                }

                string sentence = MissionSentence(d);
                if (!string.Equals(sentence, d.MissionFullStatement, StringComparison.Ordinal))
                {
                    d.MissionFullStatement = sentence;
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>Rozkaz strony; nowy dostaje pierwszy dzień ze wzorami treści (oznaczanymi na ekranie jako „tekst przykładowy”).</summary>
        public static OpordParagraphModel GetOrCreateModel(string factionName)
        {
            string key = string.IsNullOrWhiteSpace(factionName) ? "BLUFOR" : factionName.Trim();
            if (!ModelsByFaction.TryGetValue(key, out var model))
            {
                model = new OpordParagraphModel
                {
                    TargetFaction = key,
                    MissionWho = SideTeamName(key)
                };
                EnsureDefaultCollectionsInitialized(model);
                ModelsByFaction[key] = model;
                OpordProjectStore.RefreshStamp(model);
            }
            return model;
        }

        internal static string SideTeamName(string factionName) =>
            BuilderI18n.T("Drużyna ", "Squad ") + (string.IsNullOrWhiteSpace(factionName) ? "BLUFOR" : factionName.Trim());

        internal static void EnsureDefaultCollectionsInitialized(OpordParagraphModel m)
        {
            if (m == null) return;
            m.Days ??= new List<OpordDayPlanModel>();
            if (m.Days.Count == 0)
            {
                var firstDay = new OpordDayPlanModel
                {
                    DayTitle = BuilderI18n.T("Dzień 1", "Day 1"),
                    IncludeInExport = true,
                    DateIso = OpordScreenSpec.TryIsoDate(m.OperationDateIso, out _)
                        ? m.OperationDateIso
                        : DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    MissionWho = SideTeamName(m.TargetFaction)
                };
                ApplyNewDayDefaults(firstDay);
                m.Days.Add(firstDay);
                m.ActiveDayIndex = 0;
            }
            foreach (var d in m.Days) EnsureDayShape(d);
            m.ActiveDayIndex = Math.Clamp(m.ActiveDayIndex, 0, m.Days.Count - 1);
        }

        /// <summary>
        /// Dzień z pliku: bez pustych referencji i z dawnymi znacznikami METOC („-”, „Brak pobranego raportu…”) jako puste pola.
        /// Tabel nie uzupełnia — wcześniej usunięte wiersze składu i słów kodowych wracały przy każdym otwarciu rozkazu.
        /// </summary>
        internal static void EnsureDayShape(OpordDayPlanModel d)
        {
            if (d == null) return;
            foreach (var prop in typeof(OpordDayPlanModel).GetProperties())
            {
                if (prop.PropertyType == typeof(string) && prop.CanWrite && prop.GetValue(d) == null) prop.SetValue(d, "");
            }
            d.SquadRoster ??= new List<OpordRosterRow>();
            d.CustomRolesAnnex ??= new List<OpordRoleDefinitionRow>();
            d.CodewordsTable ??= new List<OpordCodewordRow>();
            d.CustomChannels ??= new List<OpordChannelRow>();

            static bool IsPlaceholder(string value) => value.Trim() is "-" or "--";
            if (d.MetocCondition.StartsWith("Brak pobranego raportu", StringComparison.OrdinalIgnoreCase) ||
                d.MetocCondition.StartsWith("No METOC report", StringComparison.OrdinalIgnoreCase) ||
                IsPlaceholder(d.MetocCondition))
                d.MetocCondition = "";
            if (IsPlaceholder(d.MetocTemperature)) d.MetocTemperature = "";
            if (IsPlaceholder(d.MetocWind)) d.MetocWind = "";
            if (IsPlaceholder(d.MetocHumidityPrecip)) d.MetocHumidityPrecip = "";
            if (IsPlaceholder(d.MetocSunTimes)) d.MetocSunTimes = "";
            if (IsPlaceholder(d.MetocMoonPhase)) d.MetocMoonPhase = "";

            // Dawne współrzędne domyślne (Bielsko-Biała) w dniu bez pogody i bez miejscowości nie są rejonem gry.
            if (string.IsNullOrWhiteSpace(d.LocationName) && d.MetocSunTimes.Length == 0 &&
                d.LocationLat == "49.8494" && d.LocationLon == "18.8127")
            {
                d.LocationLat = "";
                d.LocationLon = "";
            }

            d.MissionFullStatement = MissionSentence(d);
        }

        /// <summary>Tabele i klucz nowego dnia: skład, role, słowa kodowe (wzory) i losowy klucz SARNEG.</summary>
        internal static void ApplyNewDayDefaults(OpordDayPlanModel d)
        {
            d.SquadRoster = OpordSamples.DefaultRoster();
            d.CustomRolesAnnex = DefaultRolesAnnex();
            d.CodewordsTable = OpordSamples.DefaultCodewords();
            d.SarnegKeyWord10 = SarnegDictionaryService.DrawRandomSarnegWord();
            d.DtgIssued = DtgNow();
            d.MissionFullStatement = MissionSentence(d);
        }

        internal static List<OpordRoleDefinitionRow> DefaultRolesAnnex() =>
            DefaultMilsimRolesCatalog.Select(r => new OpordRoleDefinitionRow
            {
                RoleName = r.RoleName,
                DutyMode = r.Mode,
                Description = r.Description
            }).ToList();

        internal static string DtgNow() =>
            DateTime.Now.ToString("ddHHmm'Z' MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();

        /// <summary>Zadanie główne dnia z pól kto, co, kiedy, gdzie, po co (ekran, wydruk, Discord i telefon).</summary>
        internal static string MissionSentence(OpordDayPlanModel d) =>
            d == null ? "" : OpordScreenSpec.MissionSentence(d.MissionWho, d.MissionWhat, d.MissionWhen, d.MissionWhere, d.MissionWhy);

        internal static OpordDayPlanModel CloneDay(OpordDayPlanModel d)
        {
            var copy = JsonSerializer.Deserialize<OpordDayPlanModel>(JsonSerializer.Serialize(d)) ?? new OpordDayPlanModel();
            EnsureDayShape(copy);
            return copy;
        }

        /// <summary>
        /// „Nowy dzień”: kopia aktywnego dnia na dzień po ostatnim — te same teksty i tabele, nowy klucz SARNEG, bez pogody
        /// poprzedniego dnia. Wcześniej „+” wpisywał w nowy dzień wzory „…na Dzień 2” zamiast treści, którą już wpisano.
        /// </summary>
        internal static OpordDayPlanModel CreateNextDay(OpordParagraphModel model, OpordDayPlanModel source)
        {
            var day = CloneDay(source ?? new OpordDayPlanModel());
            int number = (model?.Days?.Count ?? 0) + 1;
            day.DayTitle = BuilderI18n.T("Dzień " + number, "Day " + number);
            // Dzień po ostatnim dniu rozkazu (bez dat w rozkazie — jutro).
            DateTime? last = null;
            foreach (var other in model?.Days ?? new List<OpordDayPlanModel>())
                if (OpordScreenSpec.TryIsoDate(other.DateIso, out DateTime date) && (last == null || date > last)) last = date;
            day.DateIso = (last ?? DateTime.Today).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            day.IncludeInExport = true;
            day.SarnegKeyWord10 = SarnegDictionaryService.DrawRandomSarnegWord(source?.SarnegKeyWord10);
            day.DtgIssued = DtgNow();
            ClearMetoc(day);
            return day;
        }

        /// <summary>„Duplikuj dzień”: dokładna kopia z dopiskiem „(kopia)” w nazwie.</summary>
        internal static OpordDayPlanModel DuplicateDay(OpordDayPlanModel source)
        {
            var day = CloneDay(source ?? new OpordDayPlanModel());
            day.DayTitle = (source?.DayTitle ?? "").Trim() + BuilderI18n.T(" (kopia)", " (copy)");
            return day;
        }

        internal static void ClearMetoc(OpordDayPlanModel d)
        {
            d.MetocCondition = "";
            d.MetocTemperature = "";
            d.MetocWind = "";
            d.MetocHumidityPrecip = "";
            d.MetocSunTimes = "";
            d.MetocMoonPhase = "";
            d.MetocSource = "";
            d.MetocForDate = "";
            d.TerrainAndWeather = OpordScreenSpec.WithoutMetocParagraph(d.TerrainAndWeather);
        }

        public static string EnsureOpordLanServerStarted(Window win)
        {
            _lastActiveWindowRef = win;
            if (!_opordLanServerRunning || _opordLanListener == null)
            {
                foreach (int port in new[] { 8769, 8770, 8771 })
                {
                    try
                    {
                        var listener = new TcpListener(IPAddress.Any, port);
                        listener.Start();
                        _opordLanListener = listener;
                        _opordLanPort = port;
                        _opordLanServerRunning = true;
                        _ = Task.Run(() => AcceptOpordLanClientsLoop(listener));
                        break;
                    }
                    catch { }
                }
            }

            string ip = GetLocalLanIp();
            return "http://" + ip + ":" + _opordLanPort;
        }

        private static async Task AcceptOpordLanClientsLoop(TcpListener listener)
        {
            while (_opordLanServerRunning)
            {
                try
                {
                    var client = await listener.AcceptTcpClientAsync();
                    _ = Task.Run(() => HandleOpordLanHttpClient(client));
                }
                catch
                {
                    if (!_opordLanServerRunning) break;
                }
            }
        }

        private static void HandleOpordLanHttpClient(TcpClient client)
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
                    string? requestedFaction = LanHttp.ResourceName(path, "/opord/", ".html", ".json");
                    bool wantsJson = path.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

                    // Strona z adresu musi zgadzać się dokładnie (wcześniej „zawiera”, więc np. RED łapało REDFOR).
                    // Słownik modeli i kontrolki WPF są czytane w wątku interfejsu, nie w wątku serwera.
                    var dispatcher = Application.Current?.Dispatcher;
                    string? facName = dispatcher == null || dispatcher.CheckAccess()
                        ? ResolveOpordLanFaction(requestedFaction)
                        : dispatcher.Invoke<string?>(() => ResolveOpordLanFaction(requestedFaction));
                    if (string.IsNullOrWhiteSpace(facName))
                    {
                        LanHttp.WritePlainResponse(stream, "404 Not Found", "Nieznana strona OPORD w adresie: " + path);
                        return;
                    }

                    var (bodyBytes, contentType) = BuildOpordLanPayloadOnUiThread(_lastActiveWindowRef, facName, wantsJson);

                    string headers =
                        "HTTP/1.1 200 OK\r\n" +
                        "Content-Type: " + contentType + "\r\n" +
                        "Content-Length: " + bodyBytes.Length + "\r\n" +
                        "Connection: close\r\n\r\n";
                    byte[] hdrBytes = Encoding.UTF8.GetBytes(headers);
                    stream.Write(hdrBytes, 0, hdrBytes.Length);
                    stream.Write(bodyBytes, 0, bodyBytes.Length);
                    stream.Flush();
                }
                catch { }
            }
        }

        // Wspólny wybór adresu LAN (hotspot Windows > Wi-Fi > Ethernet, bez kart wirtualnych).
        private static string GetLocalLanIp() => LanAddressHelper.GetBestLanIPv4() ?? "127.0.0.1";

        private static string? ResolveOpordLanFaction(string? requestedFaction)
        {
            if (requestedFaction == null)
                return string.IsNullOrWhiteSpace(_activeOpordFaction) ? null : _activeOpordFaction;
            return ModelsByFaction.Keys.FirstOrDefault(k => string.Equals(k, requestedFaction, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Treść rozkazu OPORD dla serwerów LAN (:8766 i :8769), budowana w wątku interfejsu: rozkaz do wysłania (OpordExport)
        /// czyta strony z karty generatora paczek i obszar AO z mapy, a ModelsByFaction nie jest bezpieczny wątkowo.
        /// </summary>
        internal static (byte[] Body, string ContentType) BuildOpordLanPayloadOnUiThread(Window? win, string factionName, bool asJson)
        {
            (byte[] Body, string ContentType) Build()
            {
                var prepared = OpordExport.Prepare(win, factionName);
                return asJson
                    ? (Encoding.UTF8.GetBytes(OpordExport.Json(prepared)), "application/json; charset=utf-8")
                    : (Encoding.UTF8.GetBytes(OpordExport.Html(factionName, prepared)), "text/html; charset=utf-8");
            }

            var dispatcher = Application.Current?.Dispatcher;
            return dispatcher == null || dispatcher.CheckAccess()
                ? Build()
                : dispatcher.Invoke<(byte[] Body, string ContentType)>(Build);
        }

        /// <summary>Dni zaznaczone do rozkazu; bez zaznaczonych — dzień otwarty na ekranie (ten sam wybór w wydruku i paczce).</summary>
        public static List<OpordDayPlanModel> GetSelectedDaysForExport(OpordParagraphModel m)
        {
            EnsureDefaultCollectionsInitialized(m);
            var selected = m.Days.Where(d => d.IncludeInExport).ToList();
            if (selected.Count == 0 && m.Days.Count > 0)
            {
                selected.Add(m.Days[Math.Clamp(m.ActiveDayIndex, 0, m.Days.Count - 1)]);
            }
            return selected;
        }
    }


// [START_V34_CLEAN_OPORD_DATA_ENGINE]
    public static class V34CleanOpordDataEngine
    {
        /// <summary>
        /// Po przejściu do modułu OPORD ekran odczytuje na nowo strony, ich kanały i obszar AO z mapy. Dawniej w tym miejscu
        /// Builder dopisywał po cichu kanały i współrzędne tylko do aktywnego dnia aktywnej strony.
        /// </summary>
        public static void OnSwitchedToOpordTab(Window win, string modeKey)
        {
            if (string.IsNullOrWhiteSpace(modeKey) || !modeKey.Contains("OPORD", StringComparison.OrdinalIgnoreCase))
                return;

            var w = win ?? Application.Current?.MainWindow;
            w?.Dispatcher.BeginInvoke(new Action(OpordView.Refresh), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        public static bool IsGarbageFactionName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;
            string s = name.Trim();
            return s.Equals("PLI", StringComparison.OrdinalIgnoreCase) ||
                   s.Equals("GeoChat", StringComparison.OrdinalIgnoreCase) ||
                   s.Equals("TAK", StringComparison.OrdinalIgnoreCase) ||
                   s.Equals("Auto", StringComparison.OrdinalIgnoreCase) ||
                   s.StartsWith("☑️", StringComparison.OrdinalIgnoreCase);
        }

        public static List<string> GetCleanFactionNames(Window win)
        {
            var factions = V34CleanFtakAndFactionEngine.RefreshCachedFactions(win ?? Application.Current?.MainWindow, null);
            var names = factions
                .Select(f => f.FactionName)
                .Where(n => !IsGarbageFactionName(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (names.Count == 0)
            {
                names.Add("ORGA");
                names.Add("STRONA-2");
            }
            return names;
        }
    }
    // [END_V34_CLEAN_OPORD_DATA_ENGINE]
}
