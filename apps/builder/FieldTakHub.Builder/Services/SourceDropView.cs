using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FieldTakHub.Builder.Services.Shell;
using Microsoft.Win32;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Przeciąganie plików na ekran generatora paczek (etap 6). Pliki upuszczone gdziekolwiek na ekranie trafiają do
    /// właściwych podfolderów source (aplikacje do ATAK, Meshtastic, plugins albo apk, mapy do maps, nakładki
    /// i paczki danych do datapackage, certyfikaty do certs), a upuszczone na kartę strony — oprócz aplikacji —
    /// do source\factions\&lt;strona&gt;\, czyli tylko do jej paczki. Kliknięcie strefy w sekcji „3. Pliki wspólne”
    /// otwiera wybór plików. Podpowiedź, postęp i wynik pokazuje dymek na dole ekranu (DropToast w MainWindow.xaml).
    /// Reguły i teksty: <see cref="SourceDropSpec"/>, kopiowanie: <see cref="SourceDropCopier"/>.
    /// </summary>
    internal static class SourceDropView
    {
        private static bool _busy;
        private static CancellationTokenSource? _cts;
        private static DispatcherTimer? _hideTimer;
        private static Border? _highlightedCard;
        private static Brush? _cardBorderBrush;
        private static Brush? _cardBackground;
        private static bool _zoneDragOver;
        private static bool _zoneMouseOver;
        private static bool _showingHint;
        private static object? _hintTarget;
        private static int _dragTick;

        /// <summary>Podpowiedź „do paczek wszystkich stron” (bez karty strony pod kursorem).</summary>
        private static readonly object SharedTarget = new object();

        // Kolory strefy z MainWindow.xaml (SourceDropFrame) i jej podświetlenie; obwódka jak pola tekstowe po najechaniu.
        private static readonly SolidColorBrush ZoneFill = TacticalConfigPanel.CreateFrozenBrush(11, 26, 30);
        private static readonly SolidColorBrush ZoneFillActive = TacticalConfigPanel.CreateFrozenBrush(15, 42, 48);
        private static readonly SolidColorBrush ZoneStroke = TacticalConfigPanel.CreateFrozenBrush(46, 106, 115);

        /// <summary>Podpina przeciąganie do ekranu (AppLayout), strefę wyboru plików i przycisk dymka. Raz, po InitializeComponent.</summary>
        public static void Attach(Window win)
        {
            if (win?.FindName("AppLayout") is not FrameworkElement layout) return;
            layout.AllowDrop = true;
            // Zdarzenia podglądowe (Preview…) przychodzą przed polami tekstowymi: przeciągnięte pliki trafiają do source
            // także wtedy, gdy kursor jest nad polem, a pole nie wkleja przy tym ścieżki ani adresu z przeciąganych danych.
            // Przeciąganie tekstu między polami (bez plików) idzie dalej zwykłą drogą.
            layout.PreviewDragEnter += (sender, e) => OnDragOver(win, e);
            layout.PreviewDragOver += (sender, e) => OnDragOver(win, e);
            layout.PreviewDragLeave += (sender, e) => OnDragLeave(win);
            layout.PreviewDrop += (sender, e) => OnDrop(win, e);
            // Inne dane (np. tekst przeciągnięty poza pole tekstowe, załącznik z poczty bez pliku na dysku), których nie
            // przyjęło żadne pole: kursor „zakaz”. Bez tego ekran z AllowDrop „przyjmowałby” je, nic z nimi nie robiąc.
            layout.DragEnter += (sender, e) => RefuseOtherData(e);
            layout.DragOver += (sender, e) => RefuseOtherData(e);
            layout.Drop += (sender, e) => RefuseOtherData(e);

            if (win.FindName("SourceDropZone") is FrameworkElement zone)
            {
                bool pressed = false;
                zone.MouseEnter += (sender, e) =>
                {
                    _zoneMouseOver = true;
                    UpdateZoneLook(win);
                };
                zone.MouseLeave += (sender, e) =>
                {
                    _zoneMouseOver = false;
                    pressed = false;
                    UpdateZoneLook(win);
                };
                zone.MouseLeftButtonDown += (sender, e) =>
                {
                    pressed = true;
                    e.Handled = true;
                };
                zone.MouseLeftButtonUp += (sender, e) =>
                {
                    if (!pressed) return;
                    pressed = false;
                    e.Handled = true;
                    ChooseFiles(win);
                };
                zone.KeyDown += (sender, e) =>
                {
                    if (e.Key != Key.Enter && e.Key != Key.Space) return;
                    e.Handled = true;
                    ChooseFiles(win);
                };
            }
            if (win.FindName("DropToastButton") is Button button)
            {
                button.Click += (sender, e) =>
                {
                    if (_busy) _cts?.Cancel();
                    else HideToast(win);
                };
            }
            // Dymek ma teksty w języku z chwili pokazania — po zmianie języka znika (poza kopiowaniem).
            BuilderI18n.LanguageChanged += language =>
            {
                if (!_busy) HideToast(win);
            };
        }

        // ------------------------------------------------------------------ przeciąganie

        /// <summary>Przeciągane są pliki z dysku (lista ścieżek, np. z Eksploratora).</summary>
        private static bool HasFileDrop(DragEventArgs e)
        {
            try
            {
                return e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void RefuseOtherData(DragEventArgs e)
        {
            if (e.Handled) return;
            e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        /// <summary>
        /// Pliki da się przyjąć jako kopię. Zawsze „kopia”, także przy przeciąganiu z Shift: przy „przeniesieniu”
        /// Eksplorator usunąłby oryginały, zanim skończy się kopiowanie w tle.
        /// </summary>
        private static bool CanCopy(DragEventArgs e) => !_busy && (e.AllowedEffects & DragDropEffects.Copy) != 0;

        private static void OnDragOver(Window win, DragEventArgs e)
        {
            _dragTick++;
            if (!HasFileDrop(e))
            {
                EndDragFeedback(win);
                return;
            }
            bool copy = CanCopy(e);
            e.Effects = copy ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            if (!copy)
            {
                // W czasie kopiowania dymek pokazuje postęp — bez podpowiedzi i podświetleń.
                EndDragFeedback(win);
                return;
            }
            var card = FindFactionCard(e.OriginalSource as DependencyObject);
            HighlightCard(card?.Card);
            _zoneDragOver = card == null;
            UpdateZoneLook(win);
            ShowDragHint(win, card?.Side);
            ScrollNearEdge(win, e);
        }

        /// <summary>Przeciąganie przy górnej albo dolnej krawędzi lewej kolumny przewija ją — do kart stron i strefy w sekcji 3.</summary>
        private static void ScrollNearEdge(Window win, DragEventArgs e)
        {
            if (win.FindName("MainScroll") is not ScrollViewer scroll || scroll.ScrollableHeight <= 0) return;
            var point = e.GetPosition(scroll);
            if (point.X < 0 || point.X > scroll.ActualWidth) return;
            const double edge = 40;
            if (point.Y >= 0 && point.Y < edge)
                scroll.ScrollToVerticalOffset(Math.Max(0, scroll.VerticalOffset - 16));
            else if (point.Y <= scroll.ActualHeight && point.Y > scroll.ActualHeight - edge)
                scroll.ScrollToVerticalOffset(Math.Min(scroll.ScrollableHeight, scroll.VerticalOffset + 16));
        }

        private static void OnDragLeave(Window win)
        {
            // DragLeave przychodzi też przy przejściu kursora między elementami ekranu (zaraz po nim jest DragEnter
            // następnego elementu). Podświetlenia znikają dopiero, gdy po DragLeave nie przyszło już nic.
            int tick = _dragTick;
            win.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                if (tick == _dragTick) EndDragFeedback(win);
            }));
        }

        private static async void OnDrop(Window win, DragEventArgs e)
        {
            _dragTick++;
            if (!HasFileDrop(e))
            {
                EndDragFeedback(win);
                return;
            }
            // Ścieżki i kartę odczytujemy od razu — dane przeciągania są ważne tylko w czasie zdarzenia.
            string[]? paths = null;
            try
            {
                if (CanCopy(e)) paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            }
            catch (Exception)
            {
                paths = null;
            }
            var card = FindFactionCard(e.OriginalSource as DependencyObject);
            e.Effects = paths != null && paths.Length > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            EndDragFeedback(win);
            if (paths == null || paths.Length == 0) return;
            await AddFilesSafelyAsync(win, paths, card?.Side);
        }

        /// <summary>Karta strony pod kursorem i jej strona (karty rejestruje TacticalConfigPanel.FactionCards.cs).</summary>
        private static (Border Card, FactionProfileModel Side)? FindFactionCard(DependencyObject? start)
        {
            for (var node = start; node != null; node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
            {
                if (node is Border border && TacticalConfigPanel.FactionOfCard(border) is FactionProfileModel side) return (border, side);
            }
            return null;
        }

        private static void HighlightCard(Border? card)
        {
            if (ReferenceEquals(card, _highlightedCard)) return;
            if (_highlightedCard != null)
            {
                _highlightedCard.BorderBrush = _cardBorderBrush;
                _highlightedCard.Background = _cardBackground;
            }
            _highlightedCard = card;
            if (card == null) return;
            _cardBorderBrush = card.BorderBrush;
            _cardBackground = card.Background;
            card.BorderBrush = TacticalConfigPanel.BrushAccent;
            card.Background = ZoneFillActive;
        }

        private static void UpdateZoneLook(Window win)
        {
            if (win.FindName("SourceDropFrame") is not System.Windows.Shapes.Shape frame) return;
            bool active = _zoneDragOver || _zoneMouseOver;
            frame.Stroke = active ? TacticalConfigPanel.BrushAccent : ZoneStroke;
            frame.Fill = _zoneDragOver ? ZoneFillActive : ZoneFill;
        }

        private static void ShowDragHint(Window win, FactionProfileModel? side)
        {
            object target = (object?)side ?? SharedTarget;
            if (_showingHint && ReferenceEquals(target, _hintTarget)) return;
            string sideName = (side?.Name ?? "").Trim();
            string? sideSlug = sideName.Length > 0 ? TacticalConfigPanel.SanitizeFileName(sideName).ToLowerInvariant() : null;
            var (title, text) = SourceDropSpec.DragHint(sideName, sideSlug, BuilderShell.IsEnglish);
            ShowToast(win, StatusLevel.Info, title, text, null, busy: false);
            // Podpowiedź nie zasłania kart stron pod dymkiem: przeciąganie „przechodzi” przez nią.
            if (win.FindName("DropToast") is Border toast) toast.IsHitTestVisible = false;
            _showingHint = true;
            _hintTarget = target;
        }

        private static void EndDragFeedback(Window win)
        {
            HighlightCard(null);
            if (_zoneDragOver)
            {
                _zoneDragOver = false;
                UpdateZoneLook(win);
            }
            if (_showingHint)
            {
                _showingHint = false;
                _hintTarget = null;
                HideToast(win);
            }
        }

        // ------------------------------------------------------------------ wybór plików

        private static async void ChooseFiles(Window win)
        {
            if (_busy) return;
            string[] chosen;
            try
            {
                bool english = BuilderShell.IsEnglish;
                var dialog = new OpenFileDialog
                {
                    Title = english ? "Choose files for the packages" : "Wybierz pliki do paczek",
                    Multiselect = true,
                    Filter = SourceDropSpec.PickerFilter(english)
                };
                if (dialog.ShowDialog(win) != true) return;
                chosen = dialog.FileNames;
            }
            catch (Exception ex)
            {
                ShowToast(win, StatusLevel.Warning, BuilderI18n.T("! Nie udało się otworzyć wyboru plików", "! Could not open the file picker"), ex.Message, null, busy: false);
                return;
            }
            if (chosen.Length == 0) return;
            await AddFilesSafelyAsync(win, chosen, null);
        }

        // ------------------------------------------------------------------ rozkładanie plików

        private static async Task AddFilesSafelyAsync(Window win, IReadOnlyList<string> paths, FactionProfileModel? side)
        {
            try
            {
                await AddFilesAsync(win, paths, side);
            }
            catch (Exception ex)
            {
                ShowToast(win, StatusLevel.Warning, BuilderI18n.T("! Nie udało się dodać plików", "! Could not add the files"), ex.Message, null, busy: false);
            }
        }

        /// <summary>
        /// Rozkłada pliki do podfolderów source (z karty strony — oprócz aplikacji — do source\factions\&lt;strona&gt;\),
        /// pyta o pliki, które zastąpiłyby inne o tej nazwie, i pokazuje postęp oraz wynik.
        /// </summary>
        public static async Task AddFilesAsync(Window win, IReadOnlyList<string> paths, FactionProfileModel? side)
        {
            if (_busy) return;
            bool english = BuilderShell.IsEnglish;
            var culture = english ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("pl-PL");
            string sideName = (side?.Name ?? "").Trim();
            string? sideSlug = sideName.Length > 0 ? TacticalConfigPanel.SanitizeFileName(sideName).ToLowerInvariant() : null;
            _busy = true;
            var cts = new CancellationTokenSource();
            _cts = cts;
            try
            {
                BuilderCoreSidebarAndProjectEngine.EnsureUnifiedSourceDirectoryStructure(win);
                string sourceDir = TacticalConfigPanel.GetPrimarySourceDirectory(win);
                string outDir = Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(sourceDir))) ?? sourceDir, "out");
                var token = cts.Token;
                ShowToast(win, StatusLevel.Info, BuilderI18n.T("Sprawdzam pliki…", "Checking the files…"), "", null, busy: true);
                var input = await Task.Run(() => SourceDropCopier.ExpandPaths(paths, new[] { outDir }, token), token);
                var plan = await Task.Run(() => SourceDropCopier.Plan(input.Files, sourceDir, sideSlug, token), token);

                bool replace = false;
                var conflicts = plan.Steps.Where(s => s.Conflict).ToList();
                if (conflicts.Count > 0)
                {
                    var answer = MessageBox.Show(win,
                        SourceDropSpec.ConflictQuestion(conflicts.Select(s => s.Folder.Length == 0 ? Path.GetFileName(s.TargetPath) : s.Folder + "/" + Path.GetFileName(s.TargetPath)).ToList(), english),
                        "Field TAK Hub Builder", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.No);
                    if (answer == MessageBoxResult.Cancel)
                    {
                        HideToast(win);
                        return;
                    }
                    replace = answer == MessageBoxResult.Yes;
                }

                bool finished = false;
                var progress = new Progress<DropProgress>(p =>
                {
                    if (finished) return;
                    ShowToast(win, StatusLevel.Info,
                        SourceDropSpec.ProgressTitle(p.Index, p.Count, p.FileName, english),
                        SourceDropSpec.ProgressDetail(p.Done, p.Total, english, culture),
                        p.Total > 0 ? (double)p.Done / p.Total : 0, busy: true);
                });
                var results = await Task.Run(() => SourceDropCopier.Execute(plan, replace, progress, token));
                finished = true;

                var (level, title, text) = SourceDropSpec.Summary(results, sideName, english, input.Truncated);
                bool addedApps = results.Any(r => SourceDropSpec.IsApp(r.Kind)
                    && r.Outcome is DropOutcome.Copied or DropOutcome.Replaced or DropOutcome.Moved);
                string? duplicates = addedApps ? await Task.Run(() => SourceDropSpec.DuplicateAppsWarning(ApkNames(sourceDir), english)) : null;
                if (!string.IsNullOrEmpty(duplicates))
                {
                    text = text.Length == 0 ? duplicates : text + "\n" + duplicates;
                    if (level != StatusLevel.Warning) level = StatusLevel.Warning;
                }
                ShowToast(win, level, title, text, null, busy: false);
                if (level != StatusLevel.Warning) StartHideTimer(win);
            }
            catch (OperationCanceledException)
            {
                HideToast(win);
            }
            finally
            {
                _busy = false;
                _cts = null;
                cts.Dispose();
                _ = TacticalConfigPanel.RefreshSourceSizeFromExternalAsync(win);
            }
        }

        private static IEnumerable<string?> ApkNames(string sourceDir)
        {
            try
            {
                return Directory.EnumerateFiles(sourceDir, "*.apk", SearchOption.AllDirectories).Select(f => (string?)Path.GetFileName(f)).ToList();
            }
            catch (Exception)
            {
                return Array.Empty<string?>();
            }
        }

        // ------------------------------------------------------------------ dymek na dole ekranu

        /// <param name="progress">Postęp 0–1 (pasek pod tekstem) albo null — bez paska.</param>
        /// <param name="busy">Trwa kopiowanie: przycisk „Anuluj” zamiast „✕”.</param>
        private static void ShowToast(Window win, StatusLevel level, string title, string text, double? progress, bool busy)
        {
            if (win.FindName("DropToast") is not Border toast) return;
            _hideTimer?.Stop();
            _showingHint = false;
            if (win.FindName("DropToastTitle") is TextBlock titleBlock)
            {
                titleBlock.Text = title ?? "";
                titleBlock.Foreground = level == StatusLevel.Info ? Brushes.White : TacticalConfigPanel.LevelForeground(level);
            }
            if (win.FindName("DropToastText") is TextBlock textBlock)
            {
                textBlock.Text = text ?? "";
                textBlock.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            }
            if (win.FindName("DropToastTrack") is Border track)
            {
                track.Visibility = progress.HasValue ? Visibility.Visible : Visibility.Collapsed;
                if (progress.HasValue && win.FindName("DropToastBar") is Border bar && bar.RenderTransform is ScaleTransform scale)
                    scale.ScaleX = Math.Max(0, Math.Min(1, progress.Value));
            }
            if (win.FindName("DropToastButtonText") is TextBlock buttonText)
                buttonText.Text = busy ? BuilderI18n.T("Anuluj", "Cancel") : "✕";
            toast.BorderBrush = level == StatusLevel.Warning ? TacticalConfigPanel.LevelForeground(level) : TacticalConfigPanel.BrushAccent;
            toast.IsHitTestVisible = true;
            toast.Visibility = Visibility.Visible;
        }

        private static void HideToast(Window win)
        {
            _hideTimer?.Stop();
            _showingHint = false;
            _hintTarget = null;
            if (win.FindName("DropToast") is Border toast) toast.Visibility = Visibility.Collapsed;
        }

        private static void StartHideTimer(Window win)
        {
            if (_hideTimer == null)
            {
                _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
                _hideTimer.Tick += (sender, e) => HideToast(win);
            }
            _hideTimer.Stop();
            _hideTimer.Start();
        }
    }
}
