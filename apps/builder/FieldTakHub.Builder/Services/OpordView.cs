using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Ekran „Rozkaz OPORD” (etap 1 modułu OPORD), według kanwy z przeglądu modułu: strona konfliktu, pasek dni,
    /// spis rozkazu z liczbą tekstów przykładowych i jedna sekcja naraz. Zastępuje dawny formularz z warstwami, które
    /// przerabiały go po napisach (zamiana pól łączności, osobny magazyn kanałów, wstrzykiwany Załącznik 3) —
    /// kanały własne i mapa Załącznika 3 są teraz w rozkazie dnia i zapisują się w pliku projektu.
    /// Wszystkie teksty powstają w bieżącym języku (BuilderI18n.T) i są oznaczone jako dynamiczne — po zmianie języka
    /// ekran rysuje się od nowa, a tłumacz interfejsu ich nie dotyka.
    /// </summary>
    internal static partial class OpordView
    {
        private const string NoI18n = "DYNAMIC_NO_I18N";
        private const double LabelColumn = 196;

        private static readonly SolidColorBrush WarnText = TacticalConfigPanel.CreateFrozenBrush(250, 176, 64);
        private static readonly SolidColorBrush WarnBg = TacticalConfigPanel.CreateFrozenBrush(58, 42, 12);
        private static readonly SolidColorBrush WarnBorder = TacticalConfigPanel.CreateFrozenBrush(107, 83, 32);
        private static readonly SolidColorBrush OkBg = TacticalConfigPanel.CreateFrozenBrush(18, 48, 44);
        private static readonly SolidColorBrush NeutralBg = TacticalConfigPanel.CreateFrozenBrush(22, 42, 47);
        private static readonly SolidColorBrush MoonText = TacticalConfigPanel.CreateFrozenBrush(201, 214, 232);

        private static Window? _win;
        private static Border? _root;
        private static ScrollViewer? _scroll;
        private static Border? _headerHost, _daysHost, _navHost, _contentHost;
        private static Grid? _body;
        private static Border? _savedBadge;
        private static TextBlock? _savedBadgeText;
        private static TextBlock? _inOrderText;
        private static Button? _clearSamplesButton;
        private static TextBlock? _contentDateText;
        private static TextBlock? _hiddenNote;
        private static readonly Dictionary<OpordSection, Border> NavStatusHosts = new Dictionary<OpordSection, Border>();
        private static readonly List<(Grid Row, FrameworkElement Label, FrameworkElement Field)> Rows = new List<(Grid, FrameworkElement, FrameworkElement)>();
        private static OpordSection _section = OpordSection.Situation;
        private static bool _stale, _hooked, _narrowBody, _narrowRows;
        private static DispatcherTimer? _statusTimer;

        // ------------------------------------------------------------------ wejście

        public static Border GetOrCreate(Window? win)
        {
            if (win != null) _win = win;
            if (_root != null)
            {
                Grid.SetColumn(_root, 1);
                Grid.SetColumnSpan(_root, 1);
                return _root;
            }

            _root = new Border
            {
                Tag = "INJECTED_OPORD_OVERLAY",
                Background = TacticalConfigPanel.BrushCardBg,
                Visibility = Visibility.Collapsed
            };
            Grid.SetColumn(_root, 1);
            Grid.SetColumnSpan(_root, 1);

            _scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var page = new StackPanel { Margin = new Thickness(20, 16, 20, 24) };
            _headerHost = new Border();
            _daysHost = new Border { Margin = new Thickness(0, 12, 0, 12) };
            _navHost = new Border();
            _contentHost = new Border();

            _body = new Grid();
            _body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(236) });
            _body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _body.Children.Add(_navHost);
            _body.Children.Add(_contentHost);
            _body.SizeChanged += (s, e) => ApplyBodyLayout(e.NewSize.Width);
            ApplyBodyLayout(1200);

            page.Children.Add(_headerHost);
            page.Children.Add(_daysHost);
            page.Children.Add(_body);
            _scroll.Content = page;
            _root.Child = _scroll;

            _root.IsVisibleChanged += (s, e) =>
            {
                if (s is UIElement element && element.IsVisible && _stale) RebuildAll();
            };

            if (!_hooked)
            {
                _hooked = true;
                BuilderI18n.LanguageChanged += lang => Refresh();
                OpordProjectStore.Replaced += Refresh;
                BuilderShell.IndicatorsChanged += UpdateSavedBadge;
            }

            RebuildAll();
            return _root;
        }

        /// <summary>Rysuje ekran od nowa (inny projekt, zmiana języka, powrót do modułu). Ukryty ekran — przy następnym pokazaniu.</summary>
        public static void Refresh()
        {
            if (_root == null) return;
            if (!_root.IsVisible)
            {
                _stale = true;
                return;
            }
            RebuildAll();
        }

        private static bool En => BuilderShell.IsEnglish;

        private static string T(string pl, string en) => BuilderI18n.T(pl, en);

        private static string Side => OpordBuilderManager.ActiveOpordFactionName;

        private static OpordParagraphModel Model => OpordBuilderManager.GetOrCreateModel(Side);

        private static OpordDayPlanModel Day
        {
            get
            {
                var model = Model;
                if (model.Days == null || model.Days.Count == 0) OpordBuilderManager.EnsureDefaultCollectionsInitialized(model);
                model.ActiveDayIndex = Math.Clamp(model.ActiveDayIndex, 0, model.Days!.Count - 1);
                return model.Days[model.ActiveDayIndex];
            }
        }

        private static List<string> SideNames() =>
            TacticalConfigPanel.GetInternalFactionsList()
                .Select(f => (f?.Name ?? "").Trim())
                .Where(n => n.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        private static void RebuildAll()
        {
            if (_root == null) return;
            _stale = false;
            var sides = SideNames();
            string side = Side;
            if (!sides.Contains(side, StringComparer.OrdinalIgnoreCase)) side = sides.FirstOrDefault() ?? "BLUFOR";
            OpordBuilderManager.ActiveOpordFactionName = side;
            if (OpordBuilderManager.TranslateOpordModelToCurrentLanguage(Model)) TacticalConfigPanel.MarkDirty();

            BuildHeader(sides);
            BuildDays();
            BuildNav();
            BuildContent(scrollToTop: false);
            UpdateSavedBadge();
        }

        /// <summary>Zmiana w rozkazie: zapis projektu (autozapis, znacznik ● w pasku bocznym) i liczniki w spisie.</summary>
        private static void Changed()
        {
            TacticalConfigPanel.MarkDirty();
            var timer = _statusTimer;
            if (timer == null)
            {
                timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(350) };
                timer.Tick += (s, e) =>
                {
                    ((DispatcherTimer)s!).Stop();
                    UpdateStatuses();
                };
                _statusTimer = timer;
            }
            timer.Stop();
            timer.Start();
        }

        // ------------------------------------------------------------------ nagłówek

        private static void BuildHeader(List<string> sides)
        {
            if (_headerHost == null) return;
            var dock = new DockPanel { LastChildFill = true };

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(right, Dock.Right);

            var switcher = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
            AutomationProperties.SetName(switcher, T("Strona konfliktu", "Faction"));
            foreach (string name in sides)
            {
                var info = OpordExport.Side(name);
                var radio = new RadioButton
                {
                    GroupName = "OpordSide",
                    IsChecked = string.Equals(name, Side, StringComparison.OrdinalIgnoreCase),
                    Margin = new Thickness(0, 0, 6, 0),
                    Cursor = Cursors.Hand
                };
                if (_win?.TryFindResource("SegmentButton") is Style style) radio.Style = style;
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                var dot = TacticalConfigPanel.FactionDot(info.ColorHex);
                dot.Width = 10;
                dot.Height = 10;
                dot.Margin = new Thickness(0, 0, 8, 0);
                content.Children.Add(dot);
                content.Children.Add(Bound(Label(name, 12.5, Brushes.White, FontWeights.SemiBold), radio));
                radio.Content = content;
                BuilderShell.SetLiveToolTip(radio, T("Rozkaz strony " + name, "Order of " + name));
                string captured = name;
                radio.Checked += (s, e) =>
                {
                    if (string.Equals(captured, Side, StringComparison.OrdinalIgnoreCase)) return;
                    OpordBuilderManager.ActiveOpordFactionName = captured;
                    RebuildAll();
                };
                switcher.Children.Add(radio);
            }
            right.Children.Add(switcher);

            _savedBadgeText = Label("", 12, TacticalConfigPanel.BrushMutedText, FontWeights.SemiBold);
            _savedBadge = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 5, 12, 5),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _savedBadgeText
            };
            right.Children.Add(_savedBadge);
            dock.Children.Add(right);

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = Label("📋", 26, TacticalConfigPanel.BrushAccent);
            icon.Margin = new Thickness(0, 0, 12, 0);
            titleRow.Children.Add(icon);
            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titles.Children.Add(Label(T("Rozkaz OPORD", "OPORD"), 21, Brushes.White, FontWeights.Bold));
            titles.Children.Add(Wrapped(T(
                "Osobny rozkaz dla każdej strony — trafia na wydruk, do paczki .ftak strony i na telefon.",
                "A separate order for each faction — it goes to the printout, the faction's .ftak package and the phone."), 12, TacticalConfigPanel.BrushMutedText));
            titleRow.Children.Add(titles);
            dock.Children.Add(titleRow);

            _headerHost.Child = dock;
        }

        /// <summary>Znaczek „Zapisano w projekcie · 14:32” / „Niezapisane zmiany · Ctrl+S” — rozkaz jest częścią pliku .fthproj.</summary>
        private static void UpdateSavedBadge()
        {
            if (_savedBadge == null || _savedBadgeText == null) return;
            string path = BuilderCoreSidebarAndProjectEngine.CurrentProjectFilePath ?? "";
            bool hasFile = path.Length > 0 && File.Exists(path);
            DateTime? savedAt = null;
            if (hasFile)
            {
                try { savedAt = File.GetLastWriteTime(path); } catch (Exception) { }
            }
            var (level, text) = OpordScreenSpec.SavedBadge(hasFile, BuilderShell.HasUnsavedChanges, savedAt, En);
            _savedBadgeText.Text = (level == StatusLevel.Ok ? "✓ " : "● ") + text;
            _savedBadgeText.Foreground = level == StatusLevel.Ok ? TacticalConfigPanel.BrushAccent : WarnText;
            _savedBadge.Background = level == StatusLevel.Ok ? NeutralBg : WarnBg;
            BuilderShell.SetLiveToolTip(_savedBadge, hasFile
                ? T("Rozkazy wszystkich stron zapisują się w pliku projektu " + Path.GetFileName(path) + " razem ze stronami i mapą. Ctrl+S zapisuje projekt.",
                    "The orders of all factions are saved in the project file " + Path.GetFileName(path) + " together with the factions and the map. Ctrl+S saves the project.")
                : T("Rozkazy zapisują się w pliku projektu .fthproj. Projekt nie ma jeszcze pliku — Ctrl+S zapyta o jego nazwę. Do tego czasu Builder trzyma je w autozapisie.",
                    "The orders are saved in the .fthproj project file. The project has no file yet — Ctrl+S asks for its name. Until then the Builder keeps them in the autosave."));
        }

        // ------------------------------------------------------------------ pasek dni

        private static void BuildDays()
        {
            if (_daysHost == null) return;
            var model = Model;
            var active = Day;

            var card = Card(new Thickness(12, 8, 12, 8));
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var pills = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            var daysLabel = Label(T("DNI", "DAYS"), 12, TacticalConfigPanel.BrushAccent, FontWeights.Bold);
            daysLabel.Margin = new Thickness(0, 0, 12, 4);
            pills.Children.Add(daysLabel);
            for (int i = 0; i < model.Days.Count; i++) pills.Children.Add(DayPill(model, i, ReferenceEquals(model.Days[i], active)));

            var addDay = Button("AccentButton", "+ " + T("Nowy dzień", "New day"),
                T("Kopia otwartego dnia na następny dzień: te same teksty i tabele, nowy klucz SARNEG, bez pogody poprzedniego dnia.",
                  "A copy of the open day for the next day: the same texts and tables, a new SARNEG key, without the previous day's weather."));
            addDay.Margin = new Thickness(0, 0, 8, 4);
            addDay.Click += (s, e) =>
            {
                var next = OpordBuilderManager.CreateNextDay(model, Day);
                model.Days.Add(next);
                model.ActiveDayIndex = model.Days.Count - 1;
                Changed();
                BuildDays();
                BuildNav();
                BuildContent(scrollToTop: false);
            };
            pills.Children.Add(addDay);
            pills.Children.Add(DayMenuButton(model));
            Grid.SetColumn(pills, 0);
            grid.Children.Add(pills);

            var actions = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            _fragoText = Label("", 12, FragoBrush, FontWeights.SemiBold);
            _fragoText.Margin = new Thickness(0, 0, 12, 4);
            actions.Children.Add(_fragoText);
            UpdateFragoText();
            _inOrderText = Label("", 12, TacticalConfigPanel.BrushMutedText);
            _inOrderText.Margin = new Thickness(0, 0, 12, 4);
            actions.Children.Add(_inOrderText);
            UpdateInOrderText();

            var print = Button("PrimaryButton", "🖨 " + T("Drukuj / PDF", "Print / PDF"),
                T("Wydruk A4 dni zaznaczonych ✓ — w przeglądarce „Drukuj” albo „Zapisz jako PDF”.",
                  "A4 printout of the days marked ✓ — in the browser use “Print” or “Save as PDF”."));
            print.FontSize = 12.5;
            print.Padding = new Thickness(14, 7, 14, 7);
            print.Margin = new Thickness(0, 0, 6, 4);
            print.Click += (s, e) => PrintOrder();
            actions.Children.Add(print);
            actions.Children.Add(FragoButton());

            var wifi = Button("SecondaryButton", "📡 " + T("Udostępnij przez Wi-Fi", "Share over Wi-Fi"),
                T("Kod QR rozkazu tej strony na serwerze Wi-Fi Buildera (adres z tokenem strony, jak kod paczki) — telefon z Field TAK Hub pobiera rozkaz bez paczki.",
                  "A QR code of this side's order on Builder's Wi-Fi server (an address with the side token, like the package code) — a phone with Field TAK Hub downloads the order without a package."));
            wifi.Padding = new Thickness(12, 7, 12, 7);
            wifi.Margin = new Thickness(0, 0, 6, 4);
            wifi.Click += (s, e) => ShowWifiShare(_win, Side);
            actions.Children.Add(wifi);

            string discordText = "💬 " + T("Kopiuj na Discorda", "Copy for Discord");
            var discord = Button("SecondaryButton", discordText,
                T("Rozkaz dni zaznaczonych ✓ w Markdownie Discorda — do schowka.", "The order of the days marked ✓ as Discord Markdown — to the clipboard."));
            discord.Padding = new Thickness(12, 7, 12, 7);
            discord.Margin = new Thickness(0, 0, 0, 4);
            discord.Click += (s, e) => CopyForDiscord(discord, discordText);
            actions.Children.Add(discord);
            Grid.SetColumn(actions, 1);
            grid.Children.Add(actions);

            void Layout(double width)
            {
                bool narrow = width < 980;
                Grid.SetRow(actions, narrow ? 1 : 0);
                Grid.SetColumn(actions, narrow ? 0 : 1);
                Grid.SetColumnSpan(actions, narrow ? 2 : 1);
                actions.Margin = narrow ? new Thickness(0, 6, 0, 0) : new Thickness(12, 0, 0, 0);
            }
            grid.SizeChanged += (s, e) => Layout(e.NewSize.Width);
            Layout(_daysHost.ActualWidth > 0 ? _daysHost.ActualWidth : 1200);

            card.Child = grid;
            _daysHost.Child = card;
        }

        private static FrameworkElement DayPill(OpordParagraphModel model, int index, bool active)
        {
            var day = model.Days[index];
            var pill = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = active ? TacticalConfigPanel.BrushAccent : TacticalConfigPanel.BrushInputBorder,
                Background = active ? OkBg : TacticalConfigPanel.BrushInputBg,
                Padding = new Thickness(3, 2, 4, 2),
                Margin = new Thickness(0, 0, 8, 4)
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal };

            var check = new Button
            {
                Width = 26,
                Height = 26,
                Padding = new Thickness(0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (_win?.TryFindResource("BaseButton") is Style baseStyle) check.Style = baseStyle;
            void PaintCheck()
            {
                check.Background = day.IncludeInExport ? TacticalConfigPanel.BrushAccent : Brushes.Transparent;
                check.BorderBrush = day.IncludeInExport ? TacticalConfigPanel.BrushAccent : TacticalConfigPanel.BrushInputBorder;
                check.Foreground = day.IncludeInExport ? TacticalConfigPanel.BrushDarkFg : TacticalConfigPanel.BrushMutedText;
                check.Content = Bound(Label(day.IncludeInExport ? "✓" : "", 13, TacticalConfigPanel.BrushDarkFg, FontWeights.Bold), check);
                string chip = OpordScreenSpec.DayChip(day.DayTitle, day.DateIso, En);
                AutomationProperties.SetName(check, chip + (day.IncludeInExport ? T(" — w rozkazie", " — in the order") : T(" — poza rozkazem", " — not in the order")));
                BuilderShell.SetLiveToolTip(check, day.IncludeInExport
                    ? T("W rozkazie — kliknij, żeby pominąć ten dzień na wydruku, w Discordzie, w paczce i na telefonie.",
                        "In the order — click to leave this day out of the printout, Discord, the package and the phone.")
                    : T("Poza rozkazem — kliknij, żeby dodać ten dzień.", "Not in the order — click to add this day."));
            }
            PaintCheck();
            check.Click += (s, e) =>
            {
                day.IncludeInExport = !day.IncludeInExport;
                PaintCheck();
                UpdateInOrderText();
                Changed();
            };
            row.Children.Add(check);

            var label = new Button { Cursor = Cursors.Hand, Padding = new Thickness(8, 2, 8, 2), Height = 28 };
            if (_win?.TryFindResource("IconButton") is Style iconStyle) label.Style = iconStyle;
            label.Foreground = Brushes.White;
            var text = new StackPanel { Orientation = Orientation.Horizontal };
            string chipText = OpordScreenSpec.DayChip(day.DayTitle, day.DateIso, En);
            int dot = chipText.IndexOf(" · ", StringComparison.Ordinal);
            text.Children.Add(Label(dot < 0 ? chipText : chipText.Substring(0, dot), 12.5, Brushes.White, active ? FontWeights.Bold : FontWeights.SemiBold));
            if (dot >= 0) text.Children.Add(Label(chipText.Substring(dot), 12.5, TacticalConfigPanel.BrushMutedText, FontWeights.SemiBold));
            label.Content = text;
            BuilderShell.SetLiveToolTip(label, T("Otwórz ten dzień", "Open this day"));
            label.Click += (s, e) =>
            {
                if (model.ActiveDayIndex == index) return;
                model.ActiveDayIndex = index;
                BuildDays();
                BuildNav();
                BuildContent(scrollToTop: false);
            };
            row.Children.Add(label);
            pill.Child = row;
            return pill;
        }

        /// <summary>„⋯”: zmiana nazwy, kopia i usunięcie otwartego dnia (w okienku pod przyciskiem).</summary>
        private static FrameworkElement DayMenuButton(OpordParagraphModel model)
        {
            var more = Button("SecondaryButton", "⋯", T("Więcej: zmień nazwę, duplikuj albo usuń dzień", "More: rename, duplicate or delete the day"));
            more.Width = 34;
            more.Padding = new Thickness(0, 4, 0, 4);
            more.Margin = new Thickness(0, 0, 8, 4);
            AutomationProperties.SetName(more, T("Więcej działań na dniu", "More day actions"));

            var popup = new Popup
            {
                PlacementTarget = more,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = true,
                VerticalOffset = 4
            };
            more.Click += (s, e) =>
            {
                var day = Day;
                var panel = new StackPanel { Width = 280 };
                panel.Children.Add(Label(T("Nazwa dnia", "Day name"), 11.5, TacticalConfigPanel.BrushMutedText));
                var nameRow = new DockPanel { Margin = new Thickness(0, 4, 0, 10) };
                var save = Button("AccentButton", T("Zapisz", "Save"), null);
                save.Margin = new Thickness(6, 0, 0, 0);
                DockPanel.SetDock(save, Dock.Right);
                var nameBox = new TextBox { Text = day.DayTitle ?? "" };
                if (_win?.TryFindResource("FieldBox") is Style fieldStyle) nameBox.Style = fieldStyle;
                void Rename()
                {
                    string title = (nameBox.Text ?? "").Trim();
                    if (title.Length == 0) return;
                    day.DayTitle = title;
                    popup.IsOpen = false;
                    Changed();
                    BuildDays();
                    BuildContent(scrollToTop: false);
                }
                save.Click += (s2, e2) => Rename();
                nameBox.KeyDown += (s2, e2) => { if (e2.Key == Key.Enter) { e2.Handled = true; Rename(); } };
                nameRow.Children.Add(save);
                nameRow.Children.Add(nameBox);
                panel.Children.Add(nameRow);

                var duplicate = Button("SecondaryButton", T("Duplikuj dzień", "Duplicate day"),
                    T("Dokładna kopia otwartego dnia zaraz za nim.", "An exact copy of the open day right after it."));
                duplicate.HorizontalAlignment = HorizontalAlignment.Stretch;
                duplicate.Margin = new Thickness(0, 0, 0, 6);
                duplicate.Click += (s2, e2) =>
                {
                    popup.IsOpen = false;
                    int at = model.ActiveDayIndex + 1;
                    model.Days.Insert(at, OpordBuilderManager.DuplicateDay(day));
                    model.ActiveDayIndex = at;
                    Changed();
                    BuildDays();
                    BuildNav();
                    BuildContent(scrollToTop: false);
                };
                panel.Children.Add(duplicate);

                var delete = Button("SecondaryButton", T("Usuń dzień", "Delete day"),
                    model.Days.Count <= 1 ? T("Rozkaz ma tylko jeden dzień.", "The order has only one day.") : null);
                delete.HorizontalAlignment = HorizontalAlignment.Stretch;
                delete.IsEnabled = model.Days.Count > 1;
                delete.Click += (s2, e2) =>
                {
                    popup.IsOpen = false;
                    string chip = OpordScreenSpec.DayChip(day.DayTitle, day.DateIso, En);
                    var answer = MessageBox.Show(_win,
                        T("Usunąć dzień „" + chip + "” z rozkazu strony " + Side + "?\n\nZnikną jego teksty, tabele i mapa. Plik projektu zmieni się dopiero po zapisie (Ctrl+S).",
                          "Delete the day “" + chip + "” from the order of " + Side + "?\n\nIts texts, tables and map will be removed. The project file changes only when you save (Ctrl+S)."),
                        T("Usuń dzień", "Delete day"), MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
                    if (answer != MessageBoxResult.Yes) return;
                    int index = model.Days.IndexOf(day);
                    if (index < 0 || model.Days.Count <= 1) return;
                    model.Days.RemoveAt(index);
                    model.ActiveDayIndex = Math.Clamp(index - 1, 0, model.Days.Count - 1);
                    Changed();
                    BuildDays();
                    BuildNav();
                    BuildContent(scrollToTop: false);
                };
                panel.Children.Add(delete);

                popup.Child = new Border
                {
                    Background = TacticalConfigPanel.BrushItemBg,
                    BorderBrush = TacticalConfigPanel.BrushTileBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 10, 12, 12),
                    Child = panel
                };
                popup.IsOpen = true;
                nameBox.Dispatcher.BeginInvoke(new Action(() =>
                {
                    nameBox.Focus();
                    nameBox.SelectAll();
                }), DispatcherPriority.Input);
            };
            return more;
        }

        private static void UpdateInOrderText()
        {
            if (_inOrderText == null) return;
            var model = Model;
            _inOrderText.Text = OpordScreenSpec.InOrderText(model.Days.Count(d => d.IncludeInExport), model.Days.Count, En);
        }

        // ------------------------------------------------------------------ spis rozkazu

        private static void ApplyBodyLayout(double width)
        {
            if (_body == null || _navHost == null || _contentHost == null) return;
            bool narrow = width > 0 && width < 860;
            if (narrow == _narrowBody && _body.Tag != null) return;
            _narrowBody = narrow;
            _body.Tag = "laid-out";
            Grid.SetRow(_navHost, 0);
            Grid.SetColumn(_navHost, 0);
            Grid.SetColumnSpan(_navHost, narrow ? 2 : 1);
            Grid.SetRow(_contentHost, narrow ? 1 : 0);
            Grid.SetColumn(_contentHost, narrow ? 0 : 1);
            Grid.SetColumnSpan(_contentHost, narrow ? 2 : 1);
            _navHost.Margin = narrow ? new Thickness(0, 0, 0, 12) : new Thickness(0, 0, 12, 0);
            if (_root != null && _navHost.Child != null) BuildNav();
        }

        private static void BuildNav()
        {
            if (_navHost == null) return;
            var day = Day;
            NavStatusHosts.Clear();

            var column = new StackPanel();
            var card = Card(new Thickness(10, 12, 10, 12));
            var stack = new StackPanel();
            var title = Label(T("SPIS ROZKAZU", "ORDER CONTENTS"), 12, TacticalConfigPanel.BrushAccent, FontWeights.Bold);
            title.Margin = new Thickness(4, 0, 0, 8);
            stack.Children.Add(title);

            Panel items = _narrowBody ? new WrapPanel() : new StackPanel();
            foreach (var section in OpordScreenSpec.Sections) items.Children.Add(NavItem(section, day));
            stack.Children.Add(items);

            var note = Wrapped(T(
                "„przykład” — w sekcji został tekst przykładowy, który trafi na wydruk i na telefon.",
                "“sample” — the section still has sample text, which would go to the printout and the phone."), 11.5, TacticalConfigPanel.BrushMutedText);
            note.Margin = new Thickness(4, 10, 4, 0);
            stack.Children.Add(note);
            // Elementy odznaczone ptaszkiem — widać od razu, czego brakuje w rozkazie strony.
            _hiddenNote = Wrapped("", 11.5, WarnText);
            _hiddenNote.Margin = new Thickness(4, 8, 4, 0);
            stack.Children.Add(_hiddenNote);
            card.Child = stack;
            column.Children.Add(card);

            if (!_narrowBody)
            {
                var phone = Card(new Thickness(12));
                phone.Margin = new Thickness(0, 12, 0, 0);
                var phoneRow = new DockPanel();
                var phoneIcon = Label("📱", 15, TacticalConfigPanel.BrushAccent);
                phoneIcon.VerticalAlignment = VerticalAlignment.Top;
                phoneIcon.Margin = new Thickness(0, 0, 10, 0);
                DockPanel.SetDock(phoneIcon, Dock.Left);
                phoneRow.Children.Add(phoneIcon);
                phoneRow.Children.Add(Wrapped(T(
                    "Wydruk, Discord i telefon pokazują dokładnie to, co jest na tym ekranie — bez ukrytych pól.",
                    "The printout, Discord and the phone show exactly what is on this screen — no hidden fields."), 12, TacticalConfigPanel.BrushMutedText));
                phone.Child = phoneRow;
                column.Children.Add(phone);
            }
            _navHost.Child = column;
            UpdateStatuses();
        }

        private static FrameworkElement NavItem(OpordSection section, OpordDayPlanModel day)
        {
            bool active = section == _section;
            var button = new Button
            {
                Cursor = Cursors.Hand,
                MinHeight = 36,
                Padding = new Thickness(10, 6, 10, 6),
                Margin = _narrowBody ? new Thickness(0, 0, 6, 6) : new Thickness(0, 0, 0, 4),
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            if (_win?.TryFindResource("BaseButton") is Style style) button.Style = style;
            button.Background = active ? OkBg : Brushes.Transparent;
            button.BorderBrush = active ? TacticalConfigPanel.BrushAccent : Brushes.Transparent;
            button.Foreground = Brushes.White;
            if (!_narrowBody) button.HorizontalAlignment = HorizontalAlignment.Stretch;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var number = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(5),
                Background = active ? TacticalConfigPanel.BrushAccent : NeutralBg,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = Centered(Label(OpordScreenSpec.Number(section), 11.5, active ? TacticalConfigPanel.BrushDarkFg : TacticalConfigPanel.BrushMutedText, FontWeights.Bold))
            };
            grid.Children.Add(number);

            var name = Label(OpordScreenSpec.Title(section, En), 13, Brushes.White, active ? FontWeights.SemiBold : FontWeights.Normal);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            var status = new Border { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(status, 2);
            grid.Children.Add(status);
            NavStatusHosts[section] = status;

            button.Content = grid;
            AutomationProperties.SetName(button, OpordScreenSpec.Number(section) + ". " + OpordScreenSpec.Title(section, En));
            button.Click += (s, e) => ShowSection(section);
            return button;
        }

        /// <summary>Liczniki tekstów przykładowych w spisie, „W rozkazie: …” i odnośnik „Wyczyść teksty przykładowe”.</summary>
        private static void UpdateStatuses()
        {
            var day = Day;
            var hidden = OpordElements.Hidden(Model);
            foreach (var entry in NavStatusHosts) entry.Value.Child = NavStatus(entry.Key, day, hidden);
            if (_clearSamplesButton != null)
                _clearSamplesButton.Visibility = OpordSamples.Count(day, _section, hidden) > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_hiddenNote != null)
            {
                _hiddenNote.Text = OpordElements.HiddenSummary(hidden, En);
                _hiddenNote.Visibility = _hiddenNote.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            UpdateInOrderText();
        }

        private static UIElement NavStatus(OpordSection section, OpordDayPlanModel day, ISet<string> hidden)
        {
            // Rozdział bez żadnego elementu w rozkazie (wszystkie odznaczone). Nagłówek ma zawsze datę i nazwę dnia.
            if (section != OpordSection.Header && OpordElements.AllHidden(hidden, section))
                return Label(T("poza rozkazem", "not in the order"), 11.5, TacticalConfigPanel.BrushMutedText);
            int samples = OpordSamples.Count(day, section, hidden);
            if (samples > 0) return Badge(OpordScreenSpec.SamplesBadge(samples, En), WarnText, WarnBg);
            if (section == OpordSection.Annexes)
            {
                bool roles = !hidden.Contains(OpordElements.RolesAnnex) && day.EnableRolesAnnex && day.CustomRolesAnnex.Any(r => !string.IsNullOrWhiteSpace(r.RoleName));
                bool tasks = !hidden.Contains(OpordElements.TasksAnnex) && !string.IsNullOrWhiteSpace(day.Annex2TasksAnalysis);
                bool map = !hidden.Contains(OpordElements.MapAnnex) && day.IncludeAnnex3Map;
                return Label(OpordScreenSpec.AnnexesSummary(roles, tasks, map, En), 11.5, TacticalConfigPanel.BrushMutedText);
            }
            if (OpordSamples.IsEmpty(day, section, hidden)) return Label(T("do uzupełnienia", "to fill in"), 11.5, TacticalConfigPanel.BrushMutedText);
            var done = Label("✓", 13, TacticalConfigPanel.BrushAccent, FontWeights.Bold);
            AutomationProperties.SetName(done, T("gotowe", "done"));
            return done;
        }

        private static void ShowSection(OpordSection section)
        {
            _section = section;
            BuildNav();
            BuildContent(scrollToTop: true);
        }

        // ------------------------------------------------------------------ sekcja

        private static void BuildContent(bool scrollToTop)
        {
            if (_contentHost == null) return;
            var day = Day;
            Rows.Clear();
            _clearSamplesButton = null;
            _contentDateText = null;

            var card = Card(new Thickness(18, 16, 18, 16));
            var stack = new StackPanel();

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            _clearSamplesButton = Button("LinkButton", T("Wyczyść teksty przykładowe", "Clear sample texts"),
                T("Usuwa w tej sekcji wzory treści z nowego rozkazu. Tekst wpisany przez Ciebie zostaje.",
                  "Removes the sample texts of a new order in this section. Text you typed stays."));
            DockPanel.SetDock(_clearSamplesButton, Dock.Right);
            _clearSamplesButton.Click += (s, e) =>
            {
                if (OpordSamples.Clear(Day, _section, OpordElements.Hidden(Model)) == 0) return;
                Changed();
                BuildContent(scrollToTop: false);
                UpdateStatuses();
            };
            head.Children.Add(_clearSamplesButton);
            var heading = Label(OpordScreenSpec.Heading(_section, En), 13, TacticalConfigPanel.BrushAccent, FontWeights.Bold);
            heading.Margin = new Thickness(0, 0, 12, 0);
            head.Children.Add(heading);
            _contentDateText = Label(DayLine(day), 12, TacticalConfigPanel.BrushMutedText);
            head.Children.Add(_contentDateText);
            stack.Children.Add(head);

            switch (_section)
            {
                case OpordSection.Header: BuildHeaderSection(stack, day); break;
                case OpordSection.Situation: BuildSituationSection(stack, day); break;
                case OpordSection.Mission: BuildMissionSection(stack, day); break;
                case OpordSection.Execution: BuildExecutionSection(stack, day); break;
                case OpordSection.Signals: BuildSignalsSection(stack, day); break;
                case OpordSection.Logistics: BuildLogisticsSection(stack, day); break;
                default: BuildAnnexesSection(stack, day); break;
            }

            stack.Children.Add(Footer());
            card.Child = stack;
            card.SizeChanged += (s, e) => ApplyRowLayout(e.NewSize.Width);
            _contentHost.Child = card;
            _narrowRows = false;
            ApplyRowLayout(_contentHost.ActualWidth > 0 ? _contentHost.ActualWidth : 900, force: true);
            UpdateStatuses();

            if (scrollToTop && _scroll != null)
            {
                _contentHost.Dispatcher.BeginInvoke(new Action(() =>
                {
                    try { card.BringIntoView(new Rect(0, 0, 1, 1)); } catch (Exception) { }
                }), DispatcherPriority.Loaded);
            }
        }

        private static string DayLine(OpordDayPlanModel day)
        {
            string date = OpordScreenSpec.LongDate(day.DateIso, En);
            return (day.DayTitle ?? "").Trim() + (date.Length == 0 ? "" : " · " + date);
        }

        private static void RefreshDayLabels()
        {
            if (_contentDateText != null) _contentDateText.Text = DayLine(Day);
            BuildDays();
        }

        private static FrameworkElement Footer()
        {
            var footer = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var line = new Border { Height = 1, Background = TacticalConfigPanel.BrushTileBorder, Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(line, Dock.Top);
            footer.Children.Add(line);

            var previous = OpordScreenSpec.Previous(_section);
            if (previous.HasValue)
            {
                var back = Button("LinkButton", "‹ " + OpordScreenSpec.Number(previous.Value) + ". " + OpordScreenSpec.Title(previous.Value, En), null);
                back.Margin = new Thickness(0, 0, 16, 0);
                OpordSection target = previous.Value;
                back.Click += (s, e) => ShowSection(target);
                DockPanel.SetDock(back, Dock.Left);
                footer.Children.Add(back);
            }
            var next = OpordScreenSpec.Next(_section);
            if (next.HasValue)
            {
                var forward = Button("LinkButton", OpordScreenSpec.Number(next.Value) + ". " + OpordScreenSpec.Title(next.Value, En) + " ›", null);
                forward.Margin = new Thickness(0, 0, 16, 0);
                OpordSection target = next.Value;
                forward.Click += (s, e) => ShowSection(target);
                DockPanel.SetDock(forward, Dock.Left);
                footer.Children.Add(forward);
            }
            var note = Wrapped(T(
                "Rozkaz zapisuje się razem z projektem (Ctrl+S). Do paczek stron trafia przy „Zbuduj paczki”.",
                "The order is saved with the project (Ctrl+S). It goes into the faction packages with “Build packages”."), 12, TacticalConfigPanel.BrushMutedText);
            note.TextAlignment = TextAlignment.Right;
            note.VerticalAlignment = VerticalAlignment.Center;
            footer.Children.Add(note);
            return footer;
        }

        // ------------------------------------------------------------------ wiersze sekcji

        /// <summary>
        /// Wiersz: tytuł z podpowiedzią po lewej, pole po prawej (w wąskim oknie — tytuł nad polem). Z kluczem elementu
        /// (OpordElements) tytuł ma ptaszek „w rozkazie”: odznaczony element zwija się do nagłówka i znika z wydruku,
        /// Discorda, paczki i telefonu we wszystkich dniach rozkazu strony; treść zostaje w projekcie.
        /// </summary>
        private static Grid Row(string title, string hint, FrameworkElement field, SampleMark? mark = null, string? element = null)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LabelColumn) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var label = new StackPanel { Margin = new Thickness(0, 6, 16, 0) };
            var titleText = Wrapped(title, 13, Brushes.White, FontWeights.SemiBold);
            TextBlock? hintText = null;
            if (!string.IsNullOrWhiteSpace(hint))
            {
                hintText = Wrapped(hint, 11.5, TacticalConfigPanel.BrushMutedText);
                hintText.Margin = new Thickness(0, 2, 0, 0);
            }
            if (element == null) label.Children.Add(titleText);
            else label.Children.Add(ElementCheck(element, title, titleText, field, hintText, mark));
            if (hintText != null) label.Children.Add(hintText);
            if (mark != null) label.Children.Add(mark.Badge);
            grid.Children.Add(label);
            grid.Children.Add(field);
            Rows.Add((grid, label, field));
            PlaceRow(grid, label, field, _narrowRows);
            return grid;
        }

        /// <summary>
        /// Ptaszek elementu rozkazu przy tytule wiersza (albo panelu pogody). Zaznaczony — element w rozkazie (domyślnie
        /// wszystkie). Odznaczony — pola się zwijają, a pod tytułem jest „poza rozkazem”.
        /// </summary>
        private static FrameworkElement ElementCheck(string element, string title, TextBlock titleText, FrameworkElement? field,
            TextBlock? hintText, SampleMark? mark, params FrameworkElement[] alsoHidden)
        {
            var panel = new StackPanel();
            var check = new CheckBox
            {
                IsChecked = !OpordElements.IsHidden(Model, element),
                Content = titleText,
                Cursor = Cursors.Hand,
                Foreground = Brushes.White,
                VerticalContentAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            AutomationProperties.SetName(check, T("W rozkazie: ", "In the order: ") + title);
            BuilderShell.SetLiveToolTip(check, T(
                "Zaznaczony — element jest w rozkazie. Odznacz, jeśli ten scenariusz go nie potrzebuje: zniknie z wydruku, Discorda, " +
                "paczki i telefonu we wszystkich dniach rozkazu tej strony. Wpisana treść zostaje w projekcie.",
                "Ticked — the element is in the order. Untick it if this scenario does not need it: it disappears from the printout, " +
                "Discord, the package and the phone on every day of this faction's order. The text you typed stays in the project."));
            panel.Children.Add(check);
            var off = Wrapped(T("poza rozkazem — wydruk, Discord i telefon go pomijają", "not in the order — the printout, Discord and the phone skip it"),
                11.5, TacticalConfigPanel.BrushMutedText);
            off.Margin = new Thickness(20, 2, 0, 0);
            panel.Children.Add(off);

            void Paint(bool on)
            {
                titleText.Foreground = on ? Brushes.White : TacticalConfigPanel.BrushMutedText;
                off.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
                if (field != null) field.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                if (hintText != null) hintText.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                foreach (var extra in alsoHidden) extra.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                if (mark != null)
                {
                    mark.Off = !on;
                    mark.Update();
                }
            }
            void Toggle(bool on)
            {
                if (OpordElements.SetHidden(Model, element, !on)) Changed();
                Paint(on);
            }
            check.Checked += (s, e) => Toggle(true);
            check.Unchecked += (s, e) => Toggle(false);
            Paint(check.IsChecked == true);
            return panel;
        }

        private static void ApplyRowLayout(double width, bool force = false)
        {
            bool narrow = width > 0 && width < 640;
            if (!force && narrow == _narrowRows) return;
            _narrowRows = narrow;
            foreach (var (row, label, field) in Rows) PlaceRow(row, label, field, narrow);
        }

        private static void PlaceRow(Grid row, FrameworkElement label, FrameworkElement field, bool narrow)
        {
            Grid.SetRow(label, 0);
            Grid.SetColumn(label, 0);
            Grid.SetColumnSpan(label, narrow ? 2 : 1);
            Grid.SetRow(field, narrow ? 1 : 0);
            Grid.SetColumn(field, narrow ? 0 : 1);
            Grid.SetColumnSpan(field, narrow ? 2 : 1);
            label.Margin = narrow ? new Thickness(0, 0, 0, 6) : new Thickness(0, 6, 16, 0);
        }

        /// <summary>Wiersz z jednym polem tekstowym; tekst przykładowy dostaje znaczek i bursztynową obwódkę.</summary>
        private static Grid TextRow(string title, string hint, string? value, int lines, Action<string> set, string? element = null)
        {
            var mark = new SampleMark();
            var box = lines <= 1 ? Line(value, v => { set(v); Changed(); }) : Area(value, lines, v => { set(v); Changed(); });
            mark.Watch(box);
            mark.Update();
            return Row(title, hint, box, mark, element);
        }

        private static TextBox Area(string? value, int minLines, Action<string> changed)
        {
            var box = new TextBox
            {
                Text = Normalize(value),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinLines = Math.Max(1, minLines),
                VerticalContentAlignment = VerticalAlignment.Top,
                FontSize = 13
            };
            box.TextChanged += (s, e) => changed(Normalize(box.Text));
            return box;
        }

        private static TextBox Line(string? value, Action<string> changed)
        {
            var box = new TextBox { Text = Normalize(value) };
            if (_win?.TryFindResource("FieldBox") is Style style) box.Style = style;
            box.TextChanged += (s, e) => changed(Normalize(box.Text));
            return box;
        }

        private static string Normalize(string? value) => (value ?? "").Replace("\r\n", "\n");

        /// <summary>Znaczek „tekst przykładowy” wiersza: pola z wzorem treści albo tabela równa tabeli z nowego rozkazu.</summary>
        private sealed class SampleMark
        {
            private readonly List<TextBox> _boxes = new List<TextBox>();
            private readonly Func<bool>? _table;

            public SampleMark(Func<bool>? table = null)
            {
                _table = table;
                Badge = OpordView.Badge(BuilderI18n.T("tekst przykładowy", "sample text"), WarnText, WarnBg);
                Badge.HorizontalAlignment = HorizontalAlignment.Left;
                Badge.Margin = new Thickness(0, 6, 0, 0);
                BuilderShell.SetLiveToolTip(Badge, BuilderI18n.T(
                    "Wzór treści z nowego rozkazu — trafi na wydruk i na telefon, jeśli go nie zmienisz.",
                    "Sample text of a new order — it goes to the printout and the phone unless you change it."));
            }

            public Border Badge { get; }

            /// <summary>Element poza rozkazem (ptaszek odznaczony) — wzór treści nie trafi na wydruk, więc bez znaczka.</summary>
            public bool Off { get; set; }

            public void Watch(TextBox box)
            {
                _boxes.Add(box);
                box.TextChanged += (s, e) => Update();
            }

            /// <summary>Pola z poprzedniego rysunku wiersza (po przebudowie tabeli albo załącznika) przestają się liczyć.</summary>
            public void Clear() => _boxes.Clear();

            public void Update()
            {
                bool any = _table != null && _table();
                foreach (var box in _boxes)
                {
                    bool sample = OpordSamples.IsSample(box.Text);
                    box.BorderBrush = sample ? WarnBorder : TacticalConfigPanel.BrushInputBorder;
                    any |= sample;
                }
                Badge.Visibility = any && !Off ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        // ------------------------------------------------------------------ działania

        private static void PrintOrder()
        {
            try
            {
                var prepared = OpordExport.Prepare(_win, Side);
                string html = OpordExport.Html(Side, prepared);
                string eventName = TacticalConfigPanel.GetEventNameFromWindow(_win);
                string path = Path.Combine(Path.GetTempPath(),
                    "OPORD_" + TacticalConfigPanel.SanitizeFileName(eventName) + "_" + TacticalConfigPanel.SanitizeFileName(Side) + ".html");
                File.WriteAllText(path, html, Encoding.UTF8);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(_win, T("Nie udało się otworzyć wydruku rozkazu: ", "Could not open the printout: ") + ex.Message,
                    "Field TAK Hub Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private static void CopyForDiscord(Button button, string normalText)
        {
            try
            {
                string text = OpordExport.Discord(Side, OpordExport.Prepare(_win, Side));
                Clipboard.SetText(text);
                button.Content = Bound(Label("✓ " + T("Skopiowano do schowka", "Copied to the clipboard"), 12, Brushes.White, FontWeights.SemiBold), button);
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    button.Content = Bound(Label(normalText, 12, Brushes.White, FontWeights.SemiBold), button);
                };
                timer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show(_win, T("Nie udało się skopiować rozkazu do schowka: ", "Could not copy the order to the clipboard: ") + ex.Message,
                    "Field TAK Hub Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ------------------------------------------------------------------ elementy

        private static TextBlock Label(string text, double size, Brush foreground, FontWeight? weight = null) => new TextBlock
        {
            Text = text ?? "",
            FontSize = size,
            Foreground = foreground,
            FontWeight = weight ?? FontWeights.Normal,
            Tag = NoI18n,
            VerticalAlignment = VerticalAlignment.Center
        };

        private static TextBlock Wrapped(string text, double size, Brush foreground, FontWeight? weight = null)
        {
            var block = Label(text, size, foreground, weight);
            block.TextWrapping = TextWrapping.Wrap;
            block.VerticalAlignment = VerticalAlignment.Top;
            return block;
        }

        private static FrameworkElement Centered(FrameworkElement element)
        {
            element.HorizontalAlignment = HorizontalAlignment.Center;
            element.VerticalAlignment = VerticalAlignment.Center;
            return element;
        }

        /// <summary>Napis przycisku w kolorze przycisku (styl z MainWindow.xaml zmienia kolor przy wyborze i najechaniu).</summary>
        private static TextBlock Bound(TextBlock text, Control owner)
        {
            text.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = owner });
            return text;
        }

        private static Button Button(string style, string text, string? tooltip) =>
            TacticalConfigPanel.CardButton(_win, style, text, tooltip);

        private static Border Card(Thickness padding) => new Border
        {
            Background = TacticalConfigPanel.BrushItemBg,
            BorderBrush = TacticalConfigPanel.BrushTileBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = padding
        };

        private static Border Badge(string text, Brush foreground, Brush background) => new Border
        {
            Background = background,
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(8, 1, 8, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Label(text, 11, foreground, FontWeights.SemiBold)
        };

        /// <summary>Przełącznik (tor z gałką i opis) — klik albo spacja zmienia stan.</summary>
        private static Button Switch(bool on, string text, Action<bool> changed)
        {
            var knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Margin = new Thickness(2) };
            var track = new Border { Width = 34, Height = 18, CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 0, 8, 0), Child = knob, VerticalAlignment = VerticalAlignment.Center };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(track);
            content.Children.Add(Label(text, 12.5, Brushes.White, FontWeights.SemiBold));
            var button = new Button { Content = content, Cursor = Cursors.Hand, Padding = new Thickness(4, 3, 8, 3), HorizontalAlignment = HorizontalAlignment.Left };
            if (_win?.TryFindResource("IconButton") is Style style) button.Style = style;
            bool state = on;
            void Paint()
            {
                track.Background = state ? TacticalConfigPanel.BrushAccent : TacticalConfigPanel.BrushSwitchOff;
                knob.Background = state ? TacticalConfigPanel.BrushDarkFg : TacticalConfigPanel.BrushMutedText;
                knob.HorizontalAlignment = state ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                AutomationProperties.SetName(button, text + (state ? T(" — włączone", " — on") : T(" — wyłączone", " — off")));
            }
            Paint();
            button.Click += (s, e) =>
            {
                state = !state;
                Paint();
                changed(state);
            };
            return button;
        }
    }
}
