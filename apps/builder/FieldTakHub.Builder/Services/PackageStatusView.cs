using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Stan ekranu generatora paczek (etap 5): znaczek w nagłówku, karta „Gotowość” (strony, pliki wspólne, serwer TAK,
    /// uwagi, pominięte pliki i przycisk budowania), sekcja „3. Pliki wspólne” i karta „Paczki stron” — każda strona
    /// ze swoją paczką z folderu out\ i jej stanem: nie zbudowana, aktualna, nieaktualna albo wygasła.
    /// Odświeżane przy każdym przeglądzie folderu source (co 3,2 s, gdy widać moduł) i po zmianie języka.
    /// Elementy są w MainWindow.xaml; wiersze powstają tu, od razu w bieżącym języku.
    /// </summary>
    internal static class PackageStatusView
    {
        private static string _headerKey = "", _readinessKey = "", _filesKey = "", _sidesKey = "";
        private static IReadOnlyList<SidePackageRow> _sideRows = Array.Empty<SidePackageRow>();
        private static int _sideCount = -1;
        private static bool _building;
        private static Window? _languageWindow;

        public static void Update(Window win, IReadOnlyList<SourceFileEntry> files, IReadOnlyList<BuiltPackageEntry> packages,
            IReadOnlyList<FactionStatusEntry> factions, IReadOnlyList<SideInput> sides, string sourceDir)
        {
            if (win == null) return;
            HookLanguage(win);
            try
            {
                bool english = BuilderShell.IsEnglish;
                var culture = Culture(english);
                var status = PackageStatusSpec.Build(files, factions, english, culture);
                var sideRows = SidePackagesSpec.Describe(sides, packages, DateTime.Now, english, culture);
                _sideRows = sideRows;
                _sideCount = sides?.Count ?? 0;

                RenderHeader(win, status, sideRows, english);
                RenderReadiness(win, status, english);
                RenderSharedFiles(win, status, sourceDir, english);
                RenderSidePackages(win, sideRows, english);
                RenderBuildButton(win, english);
                UpdateBuildCaption(win);
                RenderWifiServer(win, english);
            }
            catch { }
        }

        private static void HookLanguage(Window win)
        {
            if (_languageWindow != null) return;
            _languageWindow = win;
            BuilderI18n.LanguageChanged += language =>
            {
                // Wynik budowania jest w języku, w którym go pokazano — po zmianie języka znika, reszta przelicza się od razu.
                ShowBuildResult(win, "");
                _ = TacticalConfigPanel.RefreshSourceSizeFromExternalAsync(win);
            };
        }

        private static CultureInfo Culture(bool english) => english ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("pl-PL");

        // ------------------------------------------------------------------ nagłówek

        private static void RenderHeader(Window win, PackageStatus status, IReadOnlyList<SidePackageRow> sides, bool english)
        {
            var (level, text) = _building
                ? (StatusLevel.Info, BuilderI18n.T("⏳ Budowanie paczek…", "⏳ Building packages…"))
                : PackageScreenSpec.HeaderBadge(status, sides, english);
            string key = (english ? "EN|" : "PL|") + level + "|" + text;
            if (key == _headerKey) return;
            _headerKey = key;

            if (win.FindName("GeneratorStatusText") is TextBlock badgeText)
            {
                badgeText.Text = text;
                badgeText.Foreground = TacticalConfigPanel.LevelForeground(level);
            }
            if (win.FindName("GeneratorStatusBadge") is Border badge)
            {
                badge.Background = TacticalConfigPanel.LevelBackground(level);
                badge.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        // ------------------------------------------------------------------ karta „Gotowość”

        private static void RenderReadiness(Window win, PackageStatus status, bool english)
        {
            var rows = PackageScreenSpec.ReadinessRows(status, english);
            string key = RowsKey(english, status.Level + "|" + status.Headline + "|" + status.Hint, rows);
            if (key == _readinessKey) return;
            _readinessKey = key;

            if (win.FindName("ReadinessIcon") is TextBlock icon)
            {
                icon.Text = status.Level == StatusLevel.Ok ? "✓" : "!";
                icon.Foreground = TacticalConfigPanel.LevelForeground(status.Level);
            }
            if (win.FindName("ReadinessHeadline") is TextBlock headline) headline.Text = status.Headline;
            if (win.FindName("ReadinessHint") is TextBlock hint)
            {
                hint.Text = status.Hint;
                hint.Visibility = string.IsNullOrWhiteSpace(status.Hint) ? Visibility.Collapsed : Visibility.Visible;
            }
            if (win.FindName("ReadinessRows") is not Panel panel) return;
            panel.Children.Clear();
            foreach (var row in rows) panel.Children.Add(CompactRow(row));
        }

        /// <summary>Wiersz wąskiej kolumny: znak stanu, etykieta i wartość; pełny opis w podpowiedzi.</summary>
        private static UIElement CompactRow(PackageStatusRow row)
        {
            var line = new DockPanel { Margin = new Thickness(0, 0, 0, 7), LastChildFill = true, Background = Brushes.Transparent };
            var glyph = TacticalConfigPanel.CardText(Glyph(row.Level), 12.5, TacticalConfigPanel.LevelForeground(row.Level));
            glyph.Width = 20;
            glyph.FontWeight = FontWeights.Bold;
            glyph.VerticalAlignment = VerticalAlignment.Top;
            var label = TacticalConfigPanel.CardText(row.Label, 12, TacticalConfigPanel.BrushMutedText);
            label.Width = 112;
            label.VerticalAlignment = VerticalAlignment.Top;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            var value = TacticalConfigPanel.CardText(row.Value, 12, row.Level == StatusLevel.Warning ? TacticalConfigPanel.LevelForeground(row.Level) : Brushes.White);
            value.TextWrapping = TextWrapping.Wrap;
            value.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(glyph, Dock.Left);
            DockPanel.SetDock(label, Dock.Left);
            line.Children.Add(glyph);
            line.Children.Add(label);
            line.Children.Add(value);
            if (!string.IsNullOrWhiteSpace(row.Detail)) BuilderShell.SetLiveToolTip(line, row.Detail);
            return line;
        }

        // ------------------------------------------------------------------ sekcja „3. Pliki wspólne”

        private static void RenderSharedFiles(Window win, PackageStatus status, string sourceDir, bool english)
        {
            var rows = status.Rows.Where(r => r.Kind == StatusRowKind.File || r.Kind == StatusRowKind.Skipped).ToList();
            string key = RowsKey(english, sourceDir ?? "", rows);
            if (key == _filesKey) return;
            _filesKey = key;

            if (win.FindName("SourceFolderText") is TextBlock folder)
            {
                folder.Text = string.IsNullOrWhiteSpace(sourceDir) ? "" : BuilderI18n.T("Folder source: ", "Source folder: ") + sourceDir;
                if (!string.IsNullOrWhiteSpace(sourceDir)) BuilderShell.SetLiveToolTip(folder, sourceDir);
            }
            if (win.FindName("SharedFilesRows") is not Panel panel) return;
            panel.Children.Clear();
            foreach (var row in rows) panel.Children.Add(WideRow(row));
        }

        /// <summary>
        /// Wiersz szerokiej kolumny: znak, etykieta, wartość, a pod wartością — gdy pliku brak albo jest uwaga — wyjaśnienie,
        /// co to znaczy dla telefonu. Przy plikach, które są, lista plików jest w podpowiedzi.
        /// </summary>
        private static UIElement WideRow(PackageStatusRow row)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 8), Background = Brushes.Transparent };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var glyph = TacticalConfigPanel.CardText(Glyph(row.Level), 13, TacticalConfigPanel.LevelForeground(row.Level));
            glyph.FontWeight = FontWeights.Bold;
            glyph.VerticalAlignment = VerticalAlignment.Top;
            var label = TacticalConfigPanel.CardText(row.Label, 12.5, TacticalConfigPanel.BrushMutedText);
            label.VerticalAlignment = VerticalAlignment.Top;
            label.TextTrimming = TextTrimming.CharacterEllipsis;

            var valueStack = new StackPanel();
            var value = TacticalConfigPanel.CardText(row.Value, 12.5,
                row.Level == StatusLevel.Warning ? TacticalConfigPanel.LevelForeground(row.Level)
                : row.Level == StatusLevel.Ok ? Brushes.White : TacticalConfigPanel.BrushMutedText);
            value.TextWrapping = TextWrapping.Wrap;
            valueStack.Children.Add(value);
            if (row.Level != StatusLevel.Ok && !string.IsNullOrWhiteSpace(row.Detail))
            {
                var explain = TacticalConfigPanel.CardText(row.Detail, 11, TacticalConfigPanel.BrushMutedText);
                explain.TextWrapping = TextWrapping.Wrap;
                explain.Margin = new Thickness(0, 1, 0, 0);
                valueStack.Children.Add(explain);
            }
            else if (!string.IsNullOrWhiteSpace(row.Detail))
            {
                BuilderShell.SetLiveToolTip(grid, row.Detail);
            }

            Grid.SetColumn(label, 1);
            Grid.SetColumn(valueStack, 2);
            grid.Children.Add(glyph);
            grid.Children.Add(label);
            grid.Children.Add(valueStack);
            return grid;
        }

        // ------------------------------------------------------------------ karta „Paczki stron”

        private static void RenderSidePackages(Window win, IReadOnlyList<SidePackageRow> rows, bool english)
        {
            var key = new StringBuilder(english ? "EN|" : "PL|").Append(_building ? "B|" : "-|");
            foreach (var r in rows)
                key.Append(r.Name).Append(r.ColorHex).Append(r.State).Append(r.When).Append(r.Size).Append(r.Signed).Append(r.Expiry).Append('|');
            if (key.ToString() == _sidesKey) return;
            _sidesKey = key.ToString();
            if (win.FindName("SidePackagesRows") is not Panel panel) return;

            panel.Children.Clear();
            if (rows.Count == 0)
            {
                var none = TacticalConfigPanel.CardText(BuilderI18n.T("Dodaj stronę konfliktu — jej paczka pojawi się tutaj.", "Add a faction — its package will appear here."), 11.5, TacticalConfigPanel.BrushMutedText);
                none.TextWrapping = TextWrapping.Wrap;
                panel.Children.Add(none);
                return;
            }
            for (int i = 0; i < rows.Count; i++) panel.Children.Add(SidePackageBlock(win, rows[i], i == rows.Count - 1));
        }

        private static UIElement SidePackageBlock(Window win, SidePackageRow row, bool last)
        {
            var block = new Border
            {
                BorderBrush = TacticalConfigPanel.BrushTileBorder,
                BorderThickness = new Thickness(0, 0, 0, last ? 0 : 1),
                Padding = new Thickness(0, 0, 0, last ? 0 : 9),
                Margin = new Thickness(0, 0, 0, last ? 0 : 9)
            };
            var stack = new StackPanel();

            var top = new DockPanel { LastChildFill = true };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            bool ready = row.State == SidePackageState.Current;
            string firstBuild = BuilderI18n.T("Najpierw zbuduje aktualną paczkę tej strony. ", "Builds an up-to-date package for this faction first. ");
            var share = TacticalConfigPanel.CardButton(win, "SecondaryButton", BuilderI18n.T("📤 Rozdaj", "📤 Hand out"),
                (ready ? "" : firstBuild) + BuilderI18n.T("Wi-Fi z tego komputera, link z chmury, plik albo kod bez sieci.", "Wi-Fi from this computer, a cloud link, the file or a code without network."));
            var poster = TacticalConfigPanel.CardButton(win, "SecondaryButton", BuilderI18n.T("🖨 Plakat", "🖨 Poster"),
                (ready ? "" : firstBuild) + BuilderI18n.T("Plakat A4 z kodem QR tej strony.", "An A4 poster with this faction's QR code."));
            foreach (var button in new[] { share, poster })
            {
                button.Padding = new Thickness(9, 4, 9, 4);
                button.FontSize = 11.5;
                button.IsEnabled = !_building;
            }
            poster.Margin = new Thickness(6, 0, 0, 0);
            string sideName = row.Name;
            share.Click += async (_, __) => await OpenSideAsync(win, sideName, poster: false);
            poster.Click += async (_, __) => await OpenSideAsync(win, sideName, poster: true);
            actions.Children.Add(share);
            actions.Children.Add(poster);
            DockPanel.SetDock(actions, Dock.Right);
            top.Children.Add(actions);

            var dot = TacticalConfigPanel.FactionDot(row.ColorHex);
            dot.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(dot, Dock.Left);
            top.Children.Add(dot);
            var name = TacticalConfigPanel.CardText(row.Name, 13, Brushes.White);
            name.FontWeight = FontWeights.SemiBold;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.Margin = new Thickness(0, 0, 8, 0);
            top.Children.Add(name);
            stack.Children.Add(top);

            string stateText = _building
                ? BuilderI18n.T("⏳ budowanie…", "⏳ building…")
                : StateGlyph(row.State) + " " + row.StateText;
            var state = TacticalConfigPanel.CardText(stateText, 11.5, _building ? TacticalConfigPanel.BrushMutedText : TacticalConfigPanel.LevelForeground(row.Level));
            state.TextWrapping = TextWrapping.Wrap;
            state.Margin = new Thickness(20, 4, 0, 0);
            stack.Children.Add(state);

            if (row.State != SidePackageState.NotBuilt)
            {
                var parts = new List<string> { row.When, row.Size, row.Signed ? BuilderI18n.T("podpisana", "signed") : BuilderI18n.T("bez podpisu", "unsigned") };
                if (!string.IsNullOrEmpty(row.Expiry)) parts.Add(row.Expiry);
                var details = TacticalConfigPanel.CardText(string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p))), 11, TacticalConfigPanel.BrushMutedText);
                details.TextWrapping = TextWrapping.Wrap;
                details.Margin = new Thickness(20, 1, 0, 0);
                if (!string.IsNullOrWhiteSpace(row.PackagePath)) BuilderShell.SetLiveToolTip(details, row.PackagePath);
                stack.Children.Add(details);
            }

            block.Child = stack;
            return block;
        }

        private static string StateGlyph(SidePackageState state) => state switch
        {
            SidePackageState.Current => "✓",
            SidePackageState.NotBuilt => "○",
            _ => "!"
        };

        private static void RenderWifiServer(Window win, bool english)
        {
            if (win.FindName("WifiServerText") is not TextBlock line) return;
            string text = "";
            if (CleanFactionPackageEngine.IsPcServerRunning)
            {
                string address = CleanFactionPackageEngine.CurrentLanAddress() ?? "127.0.0.1";
                string url = "http://" + address + ":" + CleanFactionPackageEngine.PcServerPort.ToString(CultureInfo.InvariantCulture);
                string downloads = CleanFactionPackageEngine.TotalDownloads.ToString(CultureInfo.InvariantCulture);
                text = english
                    ? "📡 The package Wi-Fi server is running: " + url + " · downloads: " + downloads + ". Stop it in the hand-out window or by closing Builder."
                    : "📡 Serwer Wi-Fi paczek działa: " + url + " · pobrania: " + downloads + ". Wyłączysz go w oknie „Rozdaj paczkę” albo zamykając Buildera.";
            }
            if (!string.Equals(line.Text, text, StringComparison.Ordinal)) line.Text = text;
            line.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        // ------------------------------------------------------------------ budowanie

        private static void RenderBuildButton(Window win, bool english)
        {
            if (win.FindName("BuildAllButtonText") is TextBlock caption)
            {
                string text = _building
                    ? BuilderI18n.T("⏳ Budowanie…", "⏳ Building…")
                    : ValidityChoiceSpec.BuildButtonText(Math.Max(0, _sideCount), english);
                if (!string.Equals(caption.Text, text, StringComparison.Ordinal)) caption.Text = text;
            }
            if (win.FindName("BuildAllButton") is Button button) button.IsEnabled = !_building && _sideCount != 0;
        }

        /// <summary>Podpis pod przyciskiem: ważność paczek i miejsce zapisu. Wołane też przy każdej zmianie pola ważności.</summary>
        public static void UpdateBuildCaption(Window win)
        {
            if (win?.FindName("BuildAllCaption") is not TextBlock caption) return;
            int hours = PackageValiditySpec.TryParseHours((win.FindName("PackageExpiryBox") as TextBox)?.Text, out int typed)
                ? typed
                : TacticalConfigPanel.Current.PackageValidityHours;
            string text = ValidityChoiceSpec.BuildCaption(hours, BuilderShell.IsEnglish);
            if (!string.Equals(caption.Text, text, StringComparison.Ordinal)) caption.Text = text;
        }

        /// <summary>„⚡ Zbuduj paczki”: paczki wszystkich stron z tego, co widać na ekranie.</summary>
        public static Task BuildAllAsync(Window win) => BuildAsync(win, null);

        /// <summary>Buduje paczki (wszystkich stron albo jednej) i odświeża ekran. Zwraca ścieżkę ostatniej paczki albo "".</summary>
        private static async Task<string> BuildAsync(Window win, string? onlySide)
        {
            if (win == null || _building) return "";
            _building = true;
            ShowBuildResult(win, "");
            RedrawNow(win);
            string built = "";
            try
            {
                built = await CleanFactionPackageEngine.BuildIsolatedFactionPackagesAsync(
                    win, onlySide ?? "", openDistributionAfter: false, onStatusUpdated: msg => ShowBuildResult(win, msg), openFolderAfter: false) ?? "";
            }
            catch (Exception ex)
            {
                ShowBuildResult(win, BuilderI18n.T("⚠️ Błąd budowy paczki: ", "⚠️ Package build error: ") + ex.Message);
            }
            finally
            {
                _building = false;
                RedrawNow(win);
                _ = TacticalConfigPanel.RefreshSourceSizeFromExternalAsync(win);
            }
            return built;
        }

        /// <summary>Przerysowuje przycisk, nagłówek i karty od razu (stan budowania), bez czekania na przegląd folderu.</summary>
        private static void RedrawNow(Window win)
        {
            bool english = BuilderShell.IsEnglish;
            _headerKey = "";
            _sidesKey = "";
            RenderBuildButton(win, english);
            RenderSidePackages(win, _sideRows, english);
            if (_building && win.FindName("GeneratorStatusText") is TextBlock badgeText)
            {
                badgeText.Text = BuilderI18n.T("⏳ Budowanie paczek…", "⏳ Building packages…");
                badgeText.Foreground = TacticalConfigPanel.LevelForeground(StatusLevel.Info);
                if (win.FindName("GeneratorStatusBadge") is Border badge)
                {
                    badge.Background = TacticalConfigPanel.LevelBackground(StatusLevel.Info);
                    badge.Visibility = Visibility.Visible;
                }
            }
        }

        /// <summary>
        /// „📤 Rozdaj” i „🖨 Plakat” przy stronie: okno „Rozdaj paczkę” (albo od razu plakat). Gdy paczki tej strony nie ma
        /// albo jest nieaktualna, najpierw ją buduje — tak jak dawny przycisk „Rozdaj paczki”, tylko dla jednej strony.
        /// </summary>
        private static async Task OpenSideAsync(Window win, string sideName, bool poster)
        {
            try
            {
                var row = _sideRows.FirstOrDefault(r => string.Equals(r.Name, sideName, StringComparison.OrdinalIgnoreCase));
                if (row == null || row.State != SidePackageState.Current)
                {
                    string built = await BuildAsync(win, sideName);
                    if (string.IsNullOrEmpty(built)) return;
                }
                if (poster) PackageDistributionWindow.ShowPoster(win, sideName);
                else PackageDistributionWindow.Show(win, sideName);
                _ = TacticalConfigPanel.RefreshSourceSizeFromExternalAsync(win);
            }
            catch (Exception ex)
            {
                ShowBuildResult(win, "⚠️ " + ex.Message);
            }
        }

        /// <summary>Linia wyniku pod przyciskiem „Zbuduj paczki” (komunikat z CleanFactionPackageEngine).</summary>
        internal static void ShowBuildResult(Window win, string message)
        {
            if (win?.FindName("BuildResultText") is not TextBlock line) return;
            string text = message ?? "";
            line.Text = text;
            line.Foreground = text.StartsWith("✓", StringComparison.Ordinal)
                ? TacticalConfigPanel.LevelForeground(StatusLevel.Ok)
                : text.StartsWith("⚠", StringComparison.Ordinal) || text.StartsWith("!", StringComparison.Ordinal)
                    ? TacticalConfigPanel.LevelForeground(StatusLevel.Warning)
                    : TacticalConfigPanel.BrushMutedText;
            line.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        // ------------------------------------------------------------------ foldery

        /// <summary>„📂 Otwórz folder source” w sekcji „3. Pliki wspólne” (tworzy brakujące podfoldery, jak przy budowaniu).</summary>
        public static void OpenSourceFolder(Window win)
        {
            try
            {
                BuilderCoreSidebarAndProjectEngine.EnsureUnifiedSourceDirectoryStructure(win);
                TacticalConfigPanel.TryOpenFolderInExplorer(TacticalConfigPanel.GetPrimarySourceDirectory(win));
            }
            catch { }
        }

        /// <summary>„📂 Otwórz folder paczek”: out\ obok folderu source (tworzy go, gdy jeszcze nie ma paczek).</summary>
        public static void OpenPackagesFolder(Window win)
        {
            try
            {
                string sourceDir = TacticalConfigPanel.GetPrimarySourceDirectory(win);
                string outBase = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(sourceDir)) ?? AppDomain.CurrentDomain.BaseDirectory;
                string folder = Path.Combine(outBase, "out");
                Directory.CreateDirectory(folder);
                TacticalConfigPanel.TryOpenFolderInExplorer(folder);
            }
            catch { }
        }

        // ------------------------------------------------------------------ wspólne

        private static string RowsKey(bool english, string head, IEnumerable<PackageStatusRow> rows)
        {
            var key = new StringBuilder(english ? "EN|" : "PL|").Append(head);
            foreach (var row in rows) key.Append('|').Append(row.Level).Append(row.Label).Append(row.Value).Append(row.Detail);
            return key.ToString();
        }

        private static string Glyph(StatusLevel level) => level switch
        {
            StatusLevel.Ok => "✓",
            StatusLevel.Warning => "!",
            _ => "○"
        };
    }
}
