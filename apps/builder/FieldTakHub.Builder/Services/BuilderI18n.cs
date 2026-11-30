#pragma warning disable CS0414, CS0649, CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FieldTakHub.Builder.Services
{
    // =========================================================================
    // TŁUMACZENIA INTERFEJSU (PL ↔ EN): słownik napisów, przełączanie języka i tłumaczenie drzewa okna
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
}
