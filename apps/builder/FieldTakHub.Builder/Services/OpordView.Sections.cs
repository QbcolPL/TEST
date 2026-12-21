using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>Sekcje ekranu „Rozkaz OPORD”: 0. Nagłówek … 5. Logistyka i załączniki. Każde pole zapisuje się w rozkazie dnia.</summary>
    internal static partial class OpordView
    {
        private const int MaxImageSide = 2400;
        private const int KeepOriginalImageBytes = 3 * 1024 * 1024;

        private static TextBlock? _metocCaption;
        private static string _metocProblem = "";
        private static OpordDayPlanModel? _metocProblemDay;

        // ------------------------------------------------------------------ 0. Nagłówek

        private static void BuildHeaderSection(StackPanel body, OpordDayPlanModel day)
        {
            var classification = new StackPanel();
            var modes = new WrapPanel();
            var classBox = Line(day.Classification, v => { day.Classification = v; Changed(); });

            RadioButton Mode(bool secret, string text)
            {
                var radio = new RadioButton { GroupName = "OpordClassification", IsChecked = day.IsSecretClassification == secret, Cursor = Cursors.Hand };
                if (_win?.TryFindResource("SegmentButton") is Style style) radio.Style = style;
                radio.Content = Bound(Label(text, 12, Brushes.White, FontWeights.SemiBold), radio);
                radio.Checked += (s, e) =>
                {
                    if (day.IsSecretClassification == secret) return;
                    day.IsSecretClassification = secret;
                    classBox.Text = StandardClassification(secret);
                    Changed();
                };
                return radio;
            }
            modes.Children.Add(Mode(false, T("Jawne", "Unclassified")));
            modes.Children.Add(Mode(true, T("Tajne — tylko dla strony", "Secret — faction eyes only")));
            classification.Children.Add(modes);
            classification.Children.Add(classBox);
            body.Children.Add(Row(T("Klauzula", "Classification"),
                T("pasek u góry i u dołu każdej strony wydruku", "the banner at the top and bottom of every printed page"), classification,
                element: OpordElements.Classification));

            body.Children.Add(Row(T("Numer rozkazu", "Order number"), "",
                Line(day.OperationNumber, v => { day.OperationNumber = v; Changed(); }), element: OpordElements.OrderNumber));
            body.Children.Add(Row(T("Data dnia", "Day date"),
                T("DD-MM-RRRR — kliknij pole, żeby wybrać z kalendarza; od daty zależy prognoza pogody",
                  "DD-MM-YYYY — click the field to pick from a calendar; the forecast depends on the date"),
                DateBox(day, 150)));

            var dtgBox = Line(day.DtgIssued, v => { day.DtgIssued = v; Changed(); });
            var now = Button("LinkButton", T("ustaw teraz", "set to now"), T("Bieżąca data i godzina w zapisie DTG", "The current date and time in DTG form"));
            now.Margin = new Thickness(10, 0, 0, 0);
            now.Click += (s, e) => dtgBox.Text = OpordBuilderManager.DtgNow();
            body.Children.Add(Row(T("Wydano (DTG)", "Issued (DTG)"), T("data i godzina wydania rozkazu", "date and time the order was issued"), WithSide(dtgBox, now),
                element: OpordElements.Dtg));

            body.Children.Add(Row(T("Sztab wydający", "Issuing HQ"), "",
                Line(day.IssuingHq, v => { day.IssuingHq = v; Changed(); }), element: OpordElements.IssuingHq));
            body.Children.Add(TextRow(T("Mapy", "Maps"), T("arkusze, skala i pliki map w paczce", "sheets, scale and map files in the package"),
                day.MapReferences, 1, v => day.MapReferences = v, OpordElements.Maps));
            body.Children.Add(TextRow(T("Harmonogram dnia", "Day schedule"), T("godziny odpraw, wyjść i zadań", "times of briefings, departures and tasks"),
                day.DaySpecificTasks, 3, v => day.DaySpecificTasks = v, OpordElements.Schedule));
        }

        private static string StandardClassification(bool secret)
        {
            string side = Side.ToUpperInvariant();
            return secret
                ? T("TAJNE / SECRET — TYLKO DO WIADOMOŚCI STRONY " + side, "SECRET / TAJNE — " + side + " EYES ONLY")
                : T("JAWNE / UNCLASSIFIED — MILSIM DRUŻYNOWY OPORD", "UNCLASSIFIED / JAWNE — MILSIM SQUAD OPORD");
        }

        private static FrameworkElement WithSide(FrameworkElement main, FrameworkElement side)
        {
            var dock = new DockPanel();
            side.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(side, Dock.Right);
            dock.Children.Add(side);
            dock.Children.Add(main);
            return dock;
        }

        /// <summary>
        /// Data dnia w zapisie DD-MM-RRRR (21-12-2026). Klik w pole otwiera mały kalendarz (od poniedziałku, z przyciskiem
        /// „Dziś”); datę można też wpisać ręcznie — pole przyjmuje 21-12-2026, 1-2-2027, 21122026, 21.12.2026 i 2026-12-21.
        /// Zła data — bursztynowa obwódka, rozkaz zostaje przy poprzedniej dacie. Puste pole po wyjściu z niego dostaje
        /// dzisiejszą datę systemową. Alt+↓ albo F4 otwiera i zamyka kalendarz, Esc go zamyka.
        /// </summary>
        private static TextBox DateBox(OpordDayPlanModel day, double? width)
        {
            var box = PlainLine(OpordScreenSpec.DateFieldText(day.DateIso));
            if (width.HasValue)
            {
                box.Width = width.Value;
                box.HorizontalAlignment = HorizontalAlignment.Left;
            }
            AutomationProperties.SetName(box, T("Data dnia (DD-MM-RRRR)", "Day date (DD-MM-YYYY)"));
            BuilderShell.SetLiveToolTip(box, T(
                "Data dnia w zapisie DD-MM-RRRR, np. 21-12-2026. Kliknij pole, żeby wybrać datę z kalendarza, albo wpisz ją ręcznie.",
                "The day's date as DD-MM-YYYY, e.g. 21-12-2026. Click the field to pick the date from a calendar, or type it."));

            // System.Globalization też ma typ Calendar — pełna nazwa kontrolki WPF.
            var calendar = new System.Windows.Controls.Calendar
            {
                FirstDayOfWeek = DayOfWeek.Monday,
                IsTodayHighlighted = true,
                DisplayDateStart = new DateTime(2000, 1, 1),
                DisplayDateEnd = new DateTime(2100, 12, 31),
                Language = XmlLanguage.GetLanguage(En ? "en-GB" : "pl-PL"),
                LayoutTransform = new ScaleTransform(1.15, 1.15)
            };
            AutomationProperties.SetName(calendar, T("Kalendarz daty dnia", "Day date calendar"));
            var todayButton = Button("LinkButton", T("Dziś", "Today") + " · " + OpordScreenSpec.DateFieldText(DateTime.Today),
                T("Dzisiejsza data systemowa", "Today's system date"));
            todayButton.HorizontalAlignment = HorizontalAlignment.Left;
            todayButton.Margin = new Thickness(4, 6, 4, 2);
            var content = new StackPanel();
            content.Children.Add(calendar);
            content.Children.Add(todayButton);
            var popup = new Popup
            {
                PlacementTarget = box,
                Placement = PlacementMode.Bottom,
                VerticalOffset = 4,
                StaysOpen = false,
                AllowsTransparency = true,
                PopupAnimation = PopupAnimation.Fade,
                Child = new Border
                {
                    Background = TacticalConfigPanel.BrushItemBg,
                    BorderBrush = TacticalConfigPanel.BrushTileBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(6),
                    Child = content
                }
            };

            bool syncing = false;
            long closedAt = 0;
            popup.Closed += (s, e) => closedAt = Environment.TickCount64;

            void Apply(DateTime date)
            {
                box.Text = OpordScreenSpec.DateFieldText(date);
                box.CaretIndex = box.Text.Length;
            }
            void Show(DateTime? selected)
            {
                syncing = true;
                try
                {
                    calendar.DisplayMode = CalendarMode.Month;
                    calendar.SelectedDate = selected;
                    calendar.DisplayDate = selected ?? DateTime.Today;
                }
                finally { syncing = false; }
            }
            DateTime? Typed() =>
                OpordScreenSpec.TryParseDate(box.Text, out string iso) && OpordScreenSpec.TryIsoDate(iso, out DateTime date) ? date : (DateTime?)null;
            void Open()
            {
                if (popup.IsOpen) return;
                Show(Typed());
                popup.IsOpen = true;
            }
            void Close(bool focusBox)
            {
                popup.IsOpen = false;
                if (focusBox)
                {
                    box.Focus();
                    box.CaretIndex = (box.Text ?? "").Length;
                }
            }

            // Kalendarz: wybrany dzień od razu w polu; klik w dzień, Enter albo „Dziś” zamyka okienko.
            calendar.SelectedDatesChanged += (s, e) =>
            {
                if (syncing || calendar.SelectedDate is not DateTime picked) return;
                Apply(picked);
            };
            calendar.PreviewMouseUp += (s, e) =>
            {
                // Kalendarz w okienku trzyma mysz po kliknięciu — bez tego następny klik poza nim przepadał.
                if (Mouse.Captured is CalendarItem || Mouse.Captured is CalendarDayButton) Mouse.Capture(null);
                if (!IsInside<CalendarDayButton>(e.OriginalSource as DependencyObject)) return;
                box.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (calendar.SelectedDate is DateTime picked) Apply(picked);
                    Close(focusBox: true);
                }), DispatcherPriority.Input);
            };
            calendar.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Close(focusBox: true);
                }
                else if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    if (calendar.SelectedDate is DateTime picked) Apply(picked);
                    Close(focusBox: true);
                }
            };
            todayButton.Click += (s, e) =>
            {
                Apply(DateTime.Today);
                Close(focusBox: true);
            };

            // Pole: klik otwiera kalendarz (klik zaraz po jego zamknięciu — nie, wtedy pole służy do wpisywania).
            box.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (!popup.IsOpen && Environment.TickCount64 - closedAt > 300) Open();
            };
            box.PreviewKeyDown += (s, e) =>
            {
                Key key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (key == Key.F4 || (key == Key.Down && (Keyboard.Modifiers & ModifierKeys.Alt) != 0))
                {
                    e.Handled = true;
                    if (popup.IsOpen) Close(focusBox: false);
                    else Open();
                }
                else if (popup.IsOpen && (key == Key.Escape || key == Key.Enter))
                {
                    e.Handled = true;
                    Close(focusBox: false);
                }
            };
            box.TextChanged += (s, e) =>
            {
                string text = box.Text ?? "";
                if (text.Trim().Length == 0)
                {
                    // Puste pole — dzisiejsza data po wyjściu z pola; do tego czasu rozkaz zostaje przy swojej dacie.
                    box.BorderBrush = TacticalConfigPanel.BrushInputBorder;
                    return;
                }
                if (!OpordScreenSpec.TryParseDate(text, out string iso))
                {
                    box.BorderBrush = WarnBorder;
                    return;
                }
                box.BorderBrush = TacticalConfigPanel.BrushInputBorder;
                if (popup.IsOpen && !syncing && OpordScreenSpec.TryIsoDate(iso, out DateTime typed)) Show(typed);
                if (string.Equals(iso, day.DateIso, StringComparison.Ordinal)) return;
                day.DateIso = iso;
                Changed();
                RefreshDayLabels();
                UpdateMetocCaption(day);
            };
            box.LostKeyboardFocus += (s, e) =>
            {
                // Fokus przeszedł do kalendarza w okienku — pole zostaje, jak jest.
                if (popup.Child is Visual root && e.NewFocus is Visual target && root.IsAncestorOf(target)) return;
                if (popup.IsOpen) popup.IsOpen = false;
                string text = (box.Text ?? "").Trim();
                if (text.Length == 0)
                {
                    Apply(DateTime.Today);
                    return;
                }
                if (OpordScreenSpec.TryParseDate(text, out string iso))
                {
                    string canonical = OpordScreenSpec.DateFieldText(iso);
                    if (!string.Equals(box.Text, canonical, StringComparison.Ordinal)) box.Text = canonical;
                }
            };
            return box;
        }

        /// <summary>Element leży w przodku typu T (np. kliknięty napis w przycisku dnia kalendarza).</summary>
        private static bool IsInside<TAncestor>(DependencyObject? node) where TAncestor : DependencyObject
        {
            while (node != null)
            {
                if (node is TAncestor) return true;
                node = node is Visual || node is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(node)
                    : LogicalTreeHelper.GetParent(node);
            }
            return false;
        }

        private static TextBox PlainLine(string value)
        {
            var box = new TextBox { Text = value ?? "" };
            if (_win?.TryFindResource("FieldBox") is Style style) box.Style = style;
            return box;
        }

        // ------------------------------------------------------------------ 1. Sytuacja

        private static void BuildSituationSection(StackPanel body, OpordDayPlanModel day)
        {
            var metocHost = new Border { Margin = new Thickness(0, 0, 0, 16) };
            body.Children.Add(metocHost);

            var aoiMark = new SampleMark();
            var aoiBox = Area(day.AreaOfInterestPoiDesc, 3, v => { day.AreaOfInterestPoiDesc = v; Changed(); });
            aoiMark.Watch(aoiBox);
            aoiMark.Update();
            var aoiField = new StackPanel();
            aoiField.Children.Add(aoiBox);
            var points = Button("LinkButton", "📍 " + T("Wstaw punkty z mapy", "Insert points from the map"),
                T("Dopisuje punkty z nazwą z generatora map (znaczniki i kropki) z ich MGRS.", "Adds the named points from the map generator (markers and dots) with their MGRS."));
            points.HorizontalAlignment = HorizontalAlignment.Left;
            points.Margin = new Thickness(0, 6, 0, 0);
            points.Click += (s, e) => InsertMapPoints(aoiBox);
            aoiField.Children.Add(points);
            body.Children.Add(Row(T("A. Obszar zainteresowania", "A. Area of interest"),
                T("mapa, punkty POI, pliki KML / GPX", "map, POIs, KML / GPX files"), aoiField, aoiMark, OpordElements.AreaOfInterest));

            var terrainMark = new SampleMark();
            var terrainBox = Area(day.TerrainAndWeather, 4, v => { day.TerrainAndWeather = v; Changed(); });
            terrainMark.Watch(terrainBox);
            terrainMark.Update();
            body.Children.Add(Row(T("B. Teren i pogoda", "B. Terrain and weather"),
                T("wielkość AO, rodzaj terenu, METOC", "AO size, terrain, METOC"), terrainBox, terrainMark, OpordElements.Terrain));

            body.Children.Add(TextRow(T("C. Siły przeciwnika", "C. Enemy forces"), T("skład i siła, rozmieszczenie, zamiary", "composition and strength, positions, intentions"),
                day.EnemyForces, 3, v => day.EnemyForces = v, OpordElements.Enemy));
            body.Children.Add(TextRow(T("D. Siły własne", "D. Friendly forces"), T("zamiar wyższego dowództwa, sąsiedzi", "higher HQ intent, adjacent units"),
                day.FriendlyForces, 2, v => day.FriendlyForces = v, OpordElements.Friendly));

            FillMetoc(metocHost, day);
        }

        /// <summary>
        /// „Pogoda i światło”: jedna reguła rejonu — wpisana miejscowość, a bez niej obszar AO z generatora map; bez obu
        /// komunikat zamiast prognozy dla domyślnego punktu.
        /// </summary>
        private static void FillMetoc(Border host, OpordDayPlanModel day)
        {
            var panel = new Border
            {
                Background = TacticalConfigPanel.BrushInputBg,
                BorderBrush = TacticalConfigPanel.BrushTileBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 12, 14, 12)
            };
            var stack = new StackPanel();

            var top = new DockPanel();
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(right, Dock.Right);
            var dateLabel = Label(T("Data", "Date"), 12, TacticalConfigPanel.BrushMutedText);
            dateLabel.Margin = new Thickness(12, 0, 8, 0);
            right.Children.Add(dateLabel);
            right.Children.Add(DateBox(day, 112));
            var fetch = Button("AccentButton", T("Pobierz prognozę", "Get forecast"),
                T("Pogoda z Open-Meteo dla rejonu i daty dnia; Słońce i Księżyc Builder liczy sam (także bez internetu).",
                  "Weather from Open-Meteo for the day's area and date; the Builder calculates the Sun and the Moon itself (also offline)."));
            fetch.Margin = new Thickness(8, 0, 0, 0);
            fetch.Click += (s, e) => FetchMetoc(day, fetch);
            right.Children.Add(fetch);
            top.Children.Add(right);

            var left = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = Label("⛅ " + T("Pogoda i światło", "Weather and light"), 13.5, Brushes.White, FontWeights.SemiBold);
            // Ptaszek „Pogoda i światło” — po rysunku kafelków (zwija prognozę; data i rejon zostają, bo są w nagłówku dnia).
            var titleHost = new Border { Margin = new Thickness(0, 2, 12, 2), VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(titleHost);

            bool town = !string.IsNullOrWhiteSpace(day.LocationName);
            bool hasAo = TacticalMapGeneratorView.TryGetAoForOrder(out _, out _, out string aoMgrs);
            Border chip;
            TextBlock where;
            if (town)
            {
                chip = Badge("📍 " + T("Miejscowość", "Town"), TacticalConfigPanel.BrushAccent, OkBg);
                string coords = TryCoordinates(day, out double lat, out double lon)
                    ? " (" + lat.ToString("0.0000", CultureInfo.InvariantCulture) + ", " + lon.ToString("0.0000", CultureInfo.InvariantCulture) + ")" : "";
                where = Label(day.LocationName.Trim() + coords, 12, TacticalConfigPanel.BrushMutedText);
            }
            else if (hasAo)
            {
                chip = Badge("📍 " + T("Obszar AO z mapy", "AO from the map"), TacticalConfigPanel.BrushAccent, OkBg);
                where = Label("MGRS " + aoMgrs, 12, TacticalConfigPanel.BrushMutedText);
                where.FontFamily = new FontFamily("Consolas");
            }
            else
            {
                chip = Badge(T("Brak obszaru AO na mapie", "No AO on the map"), WarnText, WarnBg);
                where = Label(T("zaznacz granicę terenu gry w generatorze map albo wpisz miejscowość", "mark the game area boundary in the map generator or type a town"), 12, TacticalConfigPanel.BrushMutedText);
            }
            chip.Margin = new Thickness(0, 2, 8, 2);
            where.Margin = new Thickness(0, 2, 8, 2);
            left.Children.Add(chip);
            left.Children.Add(where);
            var change = Button("LinkButton", T("zmień rejon", "change area"), T("Miejscowość zamiast obszaru AO z mapy", "A town instead of the AO from the map"));
            left.Children.Add(change);
            top.Children.Add(left);
            stack.Children.Add(top);

            var editor = new DockPanel { Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
            var townLabel = Label(T("Miejscowość", "Town"), 12, TacticalConfigPanel.BrushMutedText);
            townLabel.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(townLabel, Dock.Left);
            editor.Children.Add(townLabel);
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(actions, Dock.Right);
            var set = Button("AccentButton", T("Ustaw", "Set"), null);
            set.Margin = new Thickness(8, 0, 0, 0);
            actions.Children.Add(set);
            if (town)
            {
                var useAo = Button("LinkButton", T("użyj obszaru AO z mapy", "use the AO from the map"), null);
                useAo.Margin = new Thickness(10, 0, 0, 0);
                useAo.Click += (s, e) =>
                {
                    day.LocationName = "";
                    day.LocationLat = "";
                    day.LocationLon = "";
                    Changed();
                    FillMetoc(host, day);
                };
                actions.Children.Add(useAo);
            }
            editor.Children.Add(actions);
            var townBox = PlainLine(day.LocationName ?? "");
            AutomationProperties.SetName(townBox, T("Miejscowość", "Town"));
            BuilderShell.SetLiveToolTip(townBox, T("Miejscowość albo adres, np. Wisła", "A town or an address, e.g. Wisła"));
            editor.Children.Add(townBox);
            void SetTown()
            {
                string name = (townBox.Text ?? "").Trim();
                if (name.Length == 0) return;
                day.LocationName = name;
                day.LocationLat = "";
                day.LocationLon = "";
                Changed();
                FillMetoc(host, day);
            }
            set.Click += (s, e) => SetTown();
            townBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; SetTown(); } };
            change.Click += (s, e) =>
            {
                editor.Visibility = editor.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                if (editor.Visibility == Visibility.Visible) townBox.Focus();
            };
            stack.Children.Add(editor);

            var tiles = new UniformGrid { Columns = 4, Margin = new Thickness(0, 12, 0, 0) };
            tiles.Children.Add(Tile("☀", WarnText, T("Słońce", "Sun"), day.MetocSunTimes, null));
            tiles.Children.Add(Tile("☾", MoonText, T("Księżyc", "Moon"), day.MetocMoonPhase, null));
            tiles.Children.Add(Tile("🌡", TacticalConfigPanel.BrushAccent, T("Temperatura", "Temperature"), day.MetocTemperature, day.MetocHumidityPrecip));
            tiles.Children.Add(Tile("≋", TacticalConfigPanel.BrushAccent, T("Wiatr", "Wind"), day.MetocWind, null));
            tiles.SizeChanged += (s, e) =>
            {
                int columns = e.NewSize.Width < 560 ? 2 : 4;
                if (tiles.Columns != columns) tiles.Columns = columns;
            };
            stack.Children.Add(tiles);

            _metocCaption = Wrapped("", 11.5, TacticalConfigPanel.BrushMutedText);
            _metocCaption.Margin = new Thickness(0, 4, 0, 0);
            stack.Children.Add(_metocCaption);
            UpdateMetocCaption(day);

            titleHost.Child = ElementCheck(OpordElements.Weather, T("Pogoda i światło", "Weather and light"), title, null, null, null,
                fetch, tiles, _metocCaption);

            panel.Child = stack;
            host.Child = panel;
        }

        private static FrameworkElement Tile(string icon, Brush iconBrush, string label, string? value, string? sub)
        {
            var (main, rest) = OpordScreenSpec.Tile(value);
            if (!string.IsNullOrWhiteSpace(sub) && main != "—") rest = sub.Trim();
            var border = new Border
            {
                Background = TacticalConfigPanel.BrushItemBg,
                BorderBrush = TacticalConfigPanel.BrushTileBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 8, 8)
            };
            var dock = new DockPanel();
            var glyph = Label(icon, 16, iconBrush);
            glyph.VerticalAlignment = VerticalAlignment.Top;
            glyph.Margin = new Thickness(0, 1, 10, 0);
            DockPanel.SetDock(glyph, Dock.Left);
            dock.Children.Add(glyph);
            var texts = new StackPanel();
            texts.Children.Add(Label(label, 11, TacticalConfigPanel.BrushMutedText));
            texts.Children.Add(Wrapped(main, 14, Brushes.White, FontWeights.Bold));
            if (rest.Length > 0) texts.Children.Add(Wrapped(rest, 11, TacticalConfigPanel.BrushMutedText));
            dock.Children.Add(texts);
            border.Child = dock;
            return border;
        }

        private static void UpdateMetocCaption(OpordDayPlanModel day)
        {
            if (_metocCaption == null) return;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(day.MetocCondition)) parts.Add(day.MetocCondition.Trim());
            if (!string.IsNullOrWhiteSpace(day.MetocSource)) parts.Add(day.MetocSource.Trim());
            string text = parts.Count == 0
                ? T("Prognoza nie jest pobrana. „Pobierz prognozę” wpisze pogodę, Słońce i Księżyc tego dnia i dopisze skrót do pola „B. Teren i pogoda”.",
                    "No forecast yet. “Get forecast” fills in the weather, the Sun and the Moon of this day and adds a summary to “B. Terrain and weather”.")
                : string.Join(" · ", parts);
            bool warn = false;
            if (ReferenceEquals(_metocProblemDay, day) && _metocProblem.Length > 0)
            {
                text = _metocProblem + (parts.Count > 0 ? " · " + string.Join(" · ", parts) : "");
                warn = true;
            }
            if (!string.IsNullOrWhiteSpace(day.MetocForDate) && !string.Equals(day.MetocForDate, day.DateIso, StringComparison.Ordinal))
            {
                text = T("Pogoda jest na " + OpordScreenSpec.DateInputText(day.MetocForDate) + ", a dzień ma datę " + OpordScreenSpec.DateInputText(day.DateIso) + " — pobierz prognozę ponownie.",
                         "The weather is for " + OpordScreenSpec.DateInputText(day.MetocForDate) + " but the day's date is " + OpordScreenSpec.DateInputText(day.DateIso) + " — get the forecast again.");
                warn = true;
            }
            _metocCaption.Text = text;
            _metocCaption.Foreground = warn ? WarnText : TacticalConfigPanel.BrushMutedText;
        }

        private static async void FetchMetoc(OpordDayPlanModel day, Button button)
        {
            button.IsEnabled = false;
            try
            {
                double lat, lon;
                string town = (day.LocationName ?? "").Trim();
                if (town.Length > 0)
                {
                    if (!TryCoordinates(day, out lat, out lon))
                    {
                        var geo = await OpordMetocWeatherService.GeocodeLocationAsync(town);
                        if (!geo.Ok)
                        {
                            MessageBox.Show(_win,
                                T("Nie znaleziono miejscowości „" + town + "”. Sprawdź nazwę albo wróć do obszaru AO z mapy („zmień rejon”).",
                                  "The town “" + town + "” was not found. Check the name or go back to the AO from the map (“change area”)."),
                                T("Pogoda i światło", "Weather and light"), MessageBoxButton.OK, MessageBoxImage.Information);
                            return;
                        }
                        lat = geo.Lat;
                        lon = geo.Lon;
                        day.LocationName = geo.DisplayName;
                        day.LocationLat = lat.ToString("0.0000", CultureInfo.InvariantCulture);
                        day.LocationLon = lon.ToString("0.0000", CultureInfo.InvariantCulture);
                    }
                }
                else if (TacticalMapGeneratorView.TryGetAoForOrder(out lat, out lon, out _))
                {
                    day.LocationLat = lat.ToString("0.0000", CultureInfo.InvariantCulture);
                    day.LocationLon = lon.ToString("0.0000", CultureInfo.InvariantCulture);
                }
                else
                {
                    MessageBox.Show(_win,
                        T("Na mapie nie ma obszaru AO. Zaznacz granicę terenu gry w generatorze map albo wpisz miejscowość („zmień rejon”).",
                          "There is no AO on the map. Mark the game area boundary in the map generator or type a town (“change area”)."),
                        T("Pogoda i światło", "Weather and light"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var (values, problem) = await OpordMetocWeatherService.FetchAsync(lat, lon, day.DateIso);
                var texts = OpordScreenSpec.ComposeMetoc(values, day.DateIso, En);
                day.MetocCondition = texts.Condition;
                day.MetocTemperature = texts.Temperature;
                day.MetocWind = texts.Wind;
                day.MetocHumidityPrecip = texts.HumidityPrecip;
                day.MetocSunTimes = texts.SunTimes;
                day.MetocMoonPhase = texts.MoonPhase;
                day.MetocSource = OpordScreenSpec.MetocSource(values.ForecastOk, DateTime.Now, En);
                day.MetocForDate = day.DateIso;
                day.TerrainAndWeather = OpordScreenSpec.WithMetocParagraph(day.TerrainAndWeather, texts.Paragraph);
                _metocProblem = problem ?? "";
                _metocProblemDay = day;
                Changed();
                if (ReferenceEquals(day, Day) && _section == OpordSection.Situation) BuildContent(scrollToTop: false);
            }
            catch (Exception ex)
            {
                MessageBox.Show(_win, T("Nie udało się pobrać pogody: ", "Could not get the weather: ") + ex.Message,
                    T("Pogoda i światło", "Weather and light"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                button.IsEnabled = true;
            }
        }

        private static bool TryCoordinates(OpordDayPlanModel day, out double lat, out double lon)
        {
            lon = 0;
            return double.TryParse((day.LocationLat ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
                & double.TryParse((day.LocationLon ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out lon)
                && !string.IsNullOrWhiteSpace(day.LocationLat) && !string.IsNullOrWhiteSpace(day.LocationLon);
        }

        private static void InsertMapPoints(TextBox box)
        {
            var points = TacticalMapGeneratorView.NamedPointsForOrder();
            if (points.Count == 0)
            {
                MessageBox.Show(_win,
                    T("Na mapie nie ma punktów z nazwą. Dodaj znaczniki w generatorze map i nazwij je (np. FOB, OBJ ALPHA).",
                      "There are no named points on the map. Add markers in the map generator and name them (e.g. FOB, OBJ ALPHA)."),
                    T("Punkty z mapy", "Points from the map"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            string current = Normalize(box.Text).TrimEnd();
            var missing = points
                .Select(p => "• " + p.Name + " — MGRS " + p.Mgrs)
                .Where(line => !current.Contains(line, StringComparison.Ordinal))
                .ToList();
            if (missing.Count == 0)
            {
                MessageBox.Show(_win, T("Wszystkie punkty z mapy są już w tym polu.", "All points from the map are already in this field."),
                    T("Punkty z mapy", "Points from the map"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            box.Text = (current.Length == 0 ? "" : current + "\n") + string.Join("\n", missing);
            box.CaretIndex = box.Text.Length;
        }

        // ------------------------------------------------------------------ 2. Misja

        private static void BuildMissionSection(StackPanel body, OpordDayPlanModel day)
        {
            body.Children.Add(TextRow(T("A. Opis fabularny", "A. Story"), T("tło gry, nieobowiązkowe", "game background, optional"),
                day.MissionLoreDesc, 2, v => day.MissionLoreDesc = v, OpordElements.Story));

            var mark = new SampleMark();
            var parts = new Grid();
            parts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            parts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var preview = Wrapped(SentenceOrHint(day), 13.5, Brushes.White, FontWeights.SemiBold);

            void Part(string label, string? value, Action<string> set)
            {
                int row = parts.RowDefinitions.Count;
                parts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var caption = Label(label, 12, TacticalConfigPanel.BrushMutedText);
                caption.Margin = new Thickness(0, 0, 8, 6);
                Grid.SetRow(caption, row);
                parts.Children.Add(caption);
                var box = Line(value, v =>
                {
                    set(v);
                    day.MissionFullStatement = OpordBuilderManager.MissionSentence(day);
                    preview.Text = SentenceOrHint(day);
                    Changed();
                });
                box.Margin = new Thickness(0, 0, 0, 6);
                AutomationProperties.SetName(box, label);
                Grid.SetRow(box, row);
                Grid.SetColumn(box, 1);
                parts.Children.Add(box);
                mark.Watch(box);
            }
            Part(T("Kto", "Who"), day.MissionWho, v => day.MissionWho = v);
            Part(T("Co", "What"), day.MissionWhat, v => day.MissionWhat = v);
            Part(T("Kiedy", "When"), day.MissionWhen, v => day.MissionWhen = v);
            Part(T("Gdzie", "Where"), day.MissionWhere, v => day.MissionWhere = v);
            Part(T("Po co", "Why"), day.MissionWhy, v => day.MissionWhy = v);
            mark.Update();

            var field = new StackPanel();
            field.Children.Add(parts);
            var card = new Border
            {
                Background = OkBg,
                BorderBrush = TacticalConfigPanel.BrushAccent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 4, 0, 0)
            };
            var inner = new StackPanel();
            inner.Children.Add(Label(T("TAK ZADANIE BRZMI W ROZKAZIE", "THIS IS HOW THE TASK READS IN THE ORDER"), 11, TacticalConfigPanel.BrushAccent, FontWeights.Bold));
            preview.Margin = new Thickness(0, 4, 0, 4);
            inner.Children.Add(preview);
            inner.Children.Add(Wrapped(T("To samo zdanie trafia na wydruk, do Discorda i na telefon.", "The same sentence goes to the printout, Discord and the phone."),
                11.5, TacticalConfigPanel.BrushMutedText));
            card.Child = inner;
            field.Children.Add(card);
            body.Children.Add(Row(T("B. Zadanie główne", "B. Main task"),
                T("kto, co, kiedy, gdzie i po co — z tych pól powstaje zdanie zadania", "who, what, when, where and why — these fields make the task sentence"), field, mark,
                OpordElements.MainTask));

            body.Children.Add(TextRow(T("C. Zadania dodatkowe", "C. Additional tasks"), T("szczegóły w Załączniku 2", "details in Annex 2"),
                day.AdditionalTasksSummary, 2, v => day.AdditionalTasksSummary = v, OpordElements.ExtraTasks));
        }

        private static string SentenceOrHint(OpordDayPlanModel day)
        {
            string sentence = OpordBuilderManager.MissionSentence(day);
            return sentence.Length > 0 ? sentence : T("Wypełnij pola powyżej — z nich powstanie zdanie zadania.", "Fill in the fields above — they make the task sentence.");
        }

        // ------------------------------------------------------------------ 3. Wykonanie

        private static void BuildExecutionSection(StackPanel body, OpordDayPlanModel day)
        {
            body.Children.Add(TextRow(T("A. Zamiar dowódcy", "A. Commander's intent"), T("co ma się udać i dlaczego", "what must succeed and why"),
                day.CommandersIntent, 2, v => day.CommandersIntent = v, OpordElements.Intent));
            body.Children.Add(TextRow(T("B. Koncepcja działania", "B. Concept of operations"), T("priorytety i styl działania", "priorities and style of action"),
                day.ConceptOfOperations, 2, v => day.ConceptOfOperations = v, OpordElements.Concept));
            body.Children.Add(TextRow(T("C. Zadania pododdziałów", "C. Tasks to sub-units"), T("kto co robi — sekcje, pary, wsparcie", "who does what — sections, pairs, support"),
                day.TasksToSubordinateUnits, 3, v => day.TasksToSubordinateUnits = v, OpordElements.SubunitTasks));
            body.Children.Add(TextRow(T("D. Koordynacja i ROE", "D. Coordination and ROE"), T("zasady wspólne i zasady otwierania ognia", "common rules and rules of engagement"),
                day.CoordinatingAndRoe, 3, v => day.CoordinatingAndRoe = v, OpordElements.Coordination));
            body.Children.Add(TextRow(T("E. Łańcuch dowodzenia", "E. Chain of command"), T("kto przejmuje dowodzenie po kolei", "who takes command, in order"),
                day.SuccessionOfCommand, 1, v => day.SuccessionOfCommand = v, OpordElements.ChainOfCommand));

            var mark = new SampleMark(() => day.EnableSquadRosterTable && OpordSamples.IsDefaultRoster(day.SquadRoster));
            body.Children.Add(Row(T("F. Skład oddziału", "F. Squad roster"), T("osoby albo zespoły, role i sprzęt", "people or teams, roles and gear"),
                RosterEditor(day, mark), mark, OpordElements.Roster));
            mark.Update();
        }

        private static FrameworkElement RosterEditor(OpordDayPlanModel day, SampleMark mark)
        {
            var stack = new StackPanel();
            var tableHost = new Border();
            stack.Children.Add(Switch(day.EnableSquadRosterTable, T("Tabela składu w tym dniu", "Roster table on this day"), on =>
            {
                day.EnableSquadRosterTable = on;
                Changed();
                Fill();
            }));
            stack.Children.Add(tableHost);

            void Fill()
            {
                mark.Update();
                if (!day.EnableSquadRosterTable)
                {
                    tableHost.Child = Note(T("Wyłączona w tym dniu — wydruk i telefon nie pokażą składu.", "Off on this day — the printout and the phone do not show the roster."));
                    return;
                }
                var columns = new[] { 1.0, 1.15, 1.15, 1.5 };
                var table = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                table.Children.Add(HeaderRow(columns, T("Operator / zespół", "Operator / team"), T("Rola 1", "Role 1"), T("Rola 2", "Role 2"), T("Broń i sprzęt", "Weapon and gear")));
                string[] roles = RoleOptions(day);
                foreach (var person in day.SquadRoster.ToList())
                {
                    var row = TableRow(columns);
                    Cell(row, 0, Line(person.OperatorOrTeam, v => { person.OperatorOrTeam = v; Changed(); mark.Update(); }));
                    Cell(row, 1, RoleCombo(roles, person.PrimaryRole, v => { person.PrimaryRole = v; Changed(); mark.Update(); }));
                    Cell(row, 2, RoleCombo(roles, person.SecondaryRole, v => { person.SecondaryRole = v; Changed(); mark.Update(); }));
                    Cell(row, 3, Line(person.WeaponAndGear, v => { person.WeaponAndGear = v; Changed(); mark.Update(); }));
                    var remove = RemoveButton(T("Usuń wiersz", "Remove row") + " " + person.OperatorOrTeam);
                    remove.Click += (s, e) =>
                    {
                        day.SquadRoster.Remove(person);
                        Changed();
                        Fill();
                    };
                    Cell(row, 4, remove);
                    table.Children.Add(row);
                }
                if (day.SquadRoster.Count == 0) table.Children.Add(Note(T("Tabela jest pusta.", "The table is empty.")));
                var add = Button("AccentButton", "+ " + T("Dodaj osobę", "Add person"), null);
                add.HorizontalAlignment = HorizontalAlignment.Left;
                add.Margin = new Thickness(0, 6, 0, 0);
                add.Click += (s, e) =>
                {
                    day.SquadRoster.Add(new OpordRosterRow { OperatorOrTeam = "", PrimaryRole = "", SecondaryRole = "", WeaponAndGear = "" });
                    Changed();
                    Fill();
                };
                table.Children.Add(add);
                tableHost.Child = table;
            }
            Fill();
            return stack;
        }

        private static string[] RoleOptions(OpordDayPlanModel day)
        {
            var extra = new[] { "Szturmowiec", "Strzelec wyborowy (DMR)", "Snajper", "Wsparcie (KM)" }
                .Select(r => En ? OpordBuilderManager.MapBilingualString(r, true) : r);
            return day.CustomRolesAnnex.Select(r => (r.RoleName ?? "").Trim())
                .Concat(extra)
                .Where(r => r.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private const string NoRole = "—";

        private static ComboBox RoleCombo(string[] options, string? value, Action<string> changed)
        {
            var combo = new ComboBox { Height = 30, FontSize = 12 };
            string current = (value ?? "").Trim();
            combo.Items.Add(NoRole);
            if (current.Length > 0 && !options.Contains(current, StringComparer.OrdinalIgnoreCase)) combo.Items.Add(current);
            foreach (string option in options) combo.Items.Add(option);
            TacticalConfigPanel.ApplyUnifiedComboBoxTheme(combo, _win);
            combo.SelectedItem = current.Length == 0
                ? NoRole
                : combo.Items.OfType<string>().FirstOrDefault(i => string.Equals(i, current, StringComparison.OrdinalIgnoreCase)) ?? NoRole;
            combo.SelectionChanged += (s, e) =>
            {
                if (combo.SelectedItem is string selected) changed(selected == NoRole ? "" : selected);
            };
            return combo;
        }

        // ------------------------------------------------------------------ 4. Łączność i sygnały

        private static void BuildSignalsSection(StackPanel body, OpordDayPlanModel day)
        {
            body.Children.Add(Row(T("A. Kanały łączności", "A. Radio channels"),
                T("telefon pokazuje trzy pierwsze kanały jako główny, zapasowy i HQ", "the phone shows the first three channels as primary, backup and HQ"),
                ChannelsEditor(day), element: OpordElements.Channels));
            body.Children.Add(TextRow(T("B. Kryptonimy obiektów", "B. Code names"), T("nazwy celów i punktów na mapie", "names of objectives and points on the map"),
                day.TargetCodeNames, 2, v => day.TargetCodeNames = v, OpordElements.CodeNames));

            var codewordsMark = new SampleMark(() => OpordSamples.IsDefaultCodewords(day.CodewordsTable));
            body.Children.Add(Row(T("C. Słowa kodowe", "C. Codewords"), T("telefon pokazuje je w zakładce rozkazu", "the phone shows them in the order tab"),
                CodewordsEditor(day, codewordsMark), codewordsMark, OpordElements.Codewords));
            codewordsMark.Update();

            body.Children.Add(Row(T("D. Klucz SARNEG", "D. SARNEG key"), T("10 różnych liter, osobny na każdy dzień", "10 different letters, a new one for each day"),
                SarnegEditor(day), element: OpordElements.Sarneg));
            body.Children.Add(TextRow(T("E. Hasła rozpoznawcze", "E. Challenge and password"), T("werbalne i niewerbalne", "verbal and non-verbal"),
                day.ChallengeAndPassword, 2, v => day.ChallengeAndPassword = v, OpordElements.Challenge));
            body.Children.Add(TextRow(T("F. Leczenie i respawn", "F. Medical and respawn"), T("zasady gry i prawdziwy wypadek", "game rules and a real accident"),
                day.MedevacRules, 2, v => day.MedevacRules = v, OpordElements.Medical));
        }

        /// <summary>
        /// Kanały dnia: z karty strony w generatorze paczek albo — po włączeniu „Własne kanały w tym rozkazie” — tabela dnia
        /// (zapisuje się w rozkazie; wcześniej ręczne kanały żyły tylko w pamięci i znikały po zamknięciu Buildera).
        /// </summary>
        private static FrameworkElement ChannelsEditor(OpordDayPlanModel day)
        {
            var info = OpordExport.Side(Side);
            var stack = new StackPanel();
            var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            string mesh = string.Join(" · ", new[] { info.ChannelName, info.Region, info.Preset }.Where(p => !string.IsNullOrWhiteSpace(p)));
            chips.Children.Add(Chip("Meshtastic", mesh.Length == 0 ? "—" : mesh, false));
            chips.Children.Add(Chip(T("Serwer TAK", "TAK server"), info.Server.Length == 0 ? T("brak — tylko mesh", "none — mesh only") : info.Server, false));
            chips.Children.Add(Chip("SOS", info.Phone.Length == 0 ? T("brak numeru", "no number") : info.Phone, info.Phone.Length == 0));
            stack.Children.Add(chips);

            var tableHost = new Border();
            stack.Children.Add(tableHost);

            var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var link = Button("LinkButton", T("Zmień w karcie strony " + Side + " ›", "Edit in the " + Side + " faction card ›"),
                T("Generator paczek z rozwiniętą kartą tej strony", "The package generator with this faction's card expanded"));
            DockPanel.SetDock(link, Dock.Right);
            link.Click += (s, e) => { if (_win != null) TacticalConfigPanel.FocusFactionCard(_win, Side); };
            bottom.Children.Add(link);
            var caption = Label("", 12, TacticalConfigPanel.BrushMutedText);
            caption.Margin = new Thickness(6, 0, 12, 0);
            var toggle = Switch(day.IncludeCustomChannelsTable, T("Własne kanały w tym rozkazie", "Own channels in this order"), on =>
            {
                day.IncludeCustomChannelsTable = on;
                if (on && day.CustomChannels.Count == 0)
                    day.CustomChannels = info.Channels.Select(c => new OpordChannelRow { RoleName = c.RoleName, BandType = c.BandType, FreqMhz = c.FreqMhz, ToneOrCode = c.ToneOrCode }).ToList();
                Changed();
                Fill();
            });
            DockPanel.SetDock(toggle, Dock.Left);
            bottom.Children.Add(toggle);
            bottom.Children.Add(caption);
            stack.Children.Add(bottom);

            void Fill()
            {
                caption.Text = day.IncludeCustomChannelsTable
                    ? T("włączone — ten dzień ma własną tabelę kanałów", "on — this day has its own channel table")
                    : T("wyłączone — kanały idą z karty strony", "off — the channels come from the faction card");
                var columns = new[] { 1.4, 0.8, 1.4, 1.1 };
                var table = new StackPanel();
                table.Children.Add(HeaderRow(columns, T("Rola kanału", "Channel role"), T("Pasmo", "Band"), T("Częstotliwość / kanał", "Frequency / channel"), T("Ton / kod", "Tone / code")));
                if (day.IncludeCustomChannelsTable)
                {
                    foreach (var channel in day.CustomChannels.ToList())
                    {
                        var row = TableRow(columns);
                        Cell(row, 0, Line(channel.RoleName, v => { channel.RoleName = v; Changed(); }));
                        Cell(row, 1, Line(channel.BandType, v => { channel.BandType = v; Changed(); }));
                        Cell(row, 2, Line(channel.FreqMhz, v => { channel.FreqMhz = v; Changed(); }));
                        Cell(row, 3, Line(channel.ToneOrCode, v => { channel.ToneOrCode = v; Changed(); }));
                        var remove = RemoveButton(T("Usuń kanał", "Remove channel") + " " + channel.RoleName);
                        remove.Click += (s, e) =>
                        {
                            day.CustomChannels.Remove(channel);
                            Changed();
                            Fill();
                        };
                        Cell(row, 4, remove);
                        table.Children.Add(row);
                    }
                    if (day.CustomChannels.Count == 0) table.Children.Add(Note(T("Tabela jest pusta — wydruk i telefon nie pokażą kanałów głosowych.", "The table is empty — the printout and the phone show no voice channels.")));
                    var add = Button("AccentButton", "+ " + T("Dodaj kanał", "Add channel"), null);
                    add.HorizontalAlignment = HorizontalAlignment.Left;
                    add.Margin = new Thickness(0, 6, 0, 0);
                    add.Click += (s, e) =>
                    {
                        day.CustomChannels.Add(new OpordChannelRow());
                        Changed();
                        Fill();
                    };
                    table.Children.Add(add);
                }
                else
                {
                    foreach (var channel in info.Channels)
                    {
                        var row = TableRow(columns, withRemove: false);
                        Cell(row, 0, ReadOnlyCell(channel.RoleName));
                        Cell(row, 1, ReadOnlyCell(channel.BandType));
                        Cell(row, 2, ReadOnlyCell(channel.FreqMhz));
                        Cell(row, 3, ReadOnlyCell(channel.ToneOrCode));
                        table.Children.Add(row);
                    }
                    if (info.Channels.Count == 0)
                    {
                        var empty = Note(T("Karta strony " + Side + " nie ma kanałów głosowych — dodaj je w karcie albo włącz własne kanały w tym rozkazie.",
                                           "The " + Side + " faction card has no voice channels — add them in the card or switch on own channels in this order."));
                        empty.Foreground = WarnText;
                        table.Children.Add(empty);
                    }
                }
                tableHost.Child = table;
            }
            Fill();
            return stack;
        }

        private static Border Chip(string title, string value, bool warn)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var head = Label(title, 11.5, warn ? WarnText : TacticalConfigPanel.BrushAccent, FontWeights.Bold);
            head.Margin = new Thickness(0, 0, 6, 0);
            row.Children.Add(head);
            row.Children.Add(Label(value, 12, Brushes.White));
            return new Border
            {
                Background = warn ? WarnBg : NeutralBg,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 8, 6),
                Child = row
            };
        }

        private static FrameworkElement ReadOnlyCell(string text) => new Border
        {
            Background = TacticalConfigPanel.BrushCardBg,
            BorderBrush = TacticalConfigPanel.BrushTileBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 5, 8, 5),
            MinHeight = 30,
            Child = Label(string.IsNullOrWhiteSpace(text) ? "—" : text, 12.5, Brushes.White)
        };

        private static FrameworkElement CodewordsEditor(OpordDayPlanModel day, SampleMark mark)
        {
            var host = new Border();
            void Fill()
            {
                var columns = new[] { 2.0, 0.7, 0.7, 1.6 };
                var table = new StackPanel();
                table.Children.Add(HeaderRow(columns, T("Słowo kodowe", "Codeword"), T("Litera", "Letter"), T("Cyfra", "Digit"), T("Słowo alarmowe", "Duress word")));
                foreach (var word in day.CodewordsTable.ToList())
                {
                    var row = TableRow(columns);
                    Cell(row, 0, Line(word.CodeWord, v => { word.CodeWord = v; Changed(); mark.Update(); }));
                    Cell(row, 1, Line(word.CodeLetter, v => { word.CodeLetter = v; Changed(); mark.Update(); }));
                    Cell(row, 2, Line(word.CodeDigit, v => { word.CodeDigit = v; Changed(); mark.Update(); }));
                    Cell(row, 3, Line(word.DuressWord, v => { word.DuressWord = v; Changed(); mark.Update(); }));
                    var remove = RemoveButton(T("Usuń słowo", "Remove word") + " " + word.CodeWord);
                    remove.Click += (s, e) =>
                    {
                        day.CodewordsTable.Remove(word);
                        Changed();
                        Fill();
                    };
                    Cell(row, 4, remove);
                    table.Children.Add(row);
                }
                if (day.CodewordsTable.Count == 0) table.Children.Add(Note(T("Tabela jest pusta.", "The table is empty.")));
                var add = Button("AccentButton", "+ " + T("Dodaj słowo kodowe", "Add codeword"), null);
                add.HorizontalAlignment = HorizontalAlignment.Left;
                add.Margin = new Thickness(0, 6, 0, 0);
                add.Click += (s, e) =>
                {
                    day.CodewordsTable.Add(new OpordCodewordRow());
                    Changed();
                    Fill();
                };
                table.Children.Add(add);
                host.Child = table;
                mark.Update();
            }
            Fill();
            return host;
        }

        private static FrameworkElement SarnegEditor(OpordDayPlanModel day)
        {
            var stack = new StackPanel();
            var top = new WrapPanel();
            var box = PlainLine(day.SarnegKeyWord10 ?? "");
            box.Width = 150;
            box.MaxLength = 10;
            box.FontFamily = new FontFamily("Consolas");
            box.FontSize = 15;
            box.FontWeight = FontWeights.Bold;
            box.CharacterCasing = CharacterCasing.Upper;
            AutomationProperties.SetName(box, T("Klucz SARNEG", "SARNEG key"));
            top.Children.Add(box);
            var draw = Button("SecondaryButton", "🎲 " + T("Losuj nowy klucz", "Draw a new key"),
                T("Losowe słowo z 10 różnych liter", "A random word of 10 different letters"));
            draw.Margin = new Thickness(8, 0, 8, 0);
            top.Children.Add(draw);
            var status = new Border { VerticalAlignment = VerticalAlignment.Center };
            top.Children.Add(status);
            stack.Children.Add(top);

            var grid = new Grid { Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            for (int i = 0; i < 10; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            stack.Children.Add(grid);

            void Paint()
            {
                var state = OpordScreenSpec.Sarneg(day.SarnegKeyWord10, En);
                status.Child = Badge((state.Valid ? "✓ " : "⚠ ") + state.Text,
                    state.Valid ? TacticalConfigPanel.BrushAccent : WarnText, state.Valid ? OkBg : WarnBg);
                box.BorderBrush = state.Valid ? TacticalConfigPanel.BrushInputBorder : WarnBorder;
                grid.Children.Clear();
                for (int i = 0; i < 10; i++)
                {
                    var letter = new Border
                    {
                        Background = TacticalConfigPanel.BrushItemBg,
                        BorderBrush = TacticalConfigPanel.BrushTileBorder,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Height = 32,
                        Margin = new Thickness(0, 0, 4, 4),
                        Child = Centered(Label(state.Letters[i].ToString(), 15, Brushes.White, FontWeights.Bold))
                    };
                    Grid.SetColumn(letter, i);
                    grid.Children.Add(letter);
                    var digit = Centered(Label(i.ToString(CultureInfo.InvariantCulture), 12, TacticalConfigPanel.BrushMutedText, FontWeights.SemiBold));
                    digit.Margin = new Thickness(0, 0, 4, 0);
                    Grid.SetColumn(digit, i);
                    Grid.SetRow(digit, 1);
                    grid.Children.Add(digit);
                }
            }

            bool updating = false;
            box.TextChanged += (s, e) =>
            {
                if (updating) return;
                string clean = SarnegDictionaryService.NormalizePolishChars(box.Text);
                if (!string.Equals(clean, box.Text, StringComparison.Ordinal))
                {
                    updating = true;
                    int caret = box.CaretIndex;
                    box.Text = clean;
                    box.CaretIndex = Math.Min(caret, clean.Length);
                    updating = false;
                }
                day.SarnegKeyWord10 = clean.Trim();
                Changed();
                Paint();
            };
            draw.Click += (s, e) =>
            {
                box.Text = SarnegDictionaryService.DrawRandomSarnegWord(day.SarnegKeyWord10);
                box.CaretIndex = box.Text.Length;
            };
            Paint();
            return stack;
        }

        // ------------------------------------------------------------------ 5. Logistyka

        private static void BuildLogisticsSection(StackPanel body, OpordDayPlanModel day)
        {
            body.Children.Add(TextRow(T("A. Zaopatrzenie i styl wyposażenia", "A. Supply and loadout"), T("woda, jedzenie, baterie — na ile godzin", "water, food, batteries — for how many hours"),
                day.RespawnAndSupply, 2, v => day.RespawnAndSupply = v, OpordElements.Supply));
            body.Children.Add(TextRow(T("B. Szpejlista", "B. Gear checklist"), T("co każdy ma mieć przy sobie", "what everyone must carry"),
                day.SquadGearChecklist, 3, v => day.SquadGearChecklist = v, OpordElements.Gear));
            body.Children.Add(TextRow(T("C. Wyposażenie specjalne", "C. Special equipment"), T("rekwizyty, znaczniki, sprzęt do zadań", "props, markers, task equipment"),
                day.SpecialEquipment, 2, v => day.SpecialEquipment = v, OpordElements.SpecialEquipment));
            body.Children.Add(TextRow(T("D. Dojazd i parking", "D. Travel and parking"), T("parking, odległość, transport", "parking, distance, transport"),
                day.TravelAndParking, 3, v => day.TravelAndParking = v, OpordElements.Travel));
            body.Children.Add(Row(T("E. Regulamin gry", "E. Game rules"), T("pełny adres strony z zasadami", "the full address of the rules page"),
                Line(day.GameRulesLink, v => { day.GameRulesLink = v; Changed(); }), element: OpordElements.Rules));
        }

        // ------------------------------------------------------------------ Załączniki

        private static void BuildAnnexesSection(StackPanel body, OpordDayPlanModel day)
        {
            body.Children.Add(Row(T("Załącznik 1. Role drużynowe", "Annex 1. Squad roles"), T("opis ról z tabeli składu", "the roles used in the roster"), RolesEditor(day),
                element: OpordElements.RolesAnnex));
            body.Children.Add(TextRow(T("Załącznik 2. Opracowanie zadań", "Annex 2. Tasks breakdown"), T("szczegóły zadań dodatkowych; puste pole — bez załącznika", "details of the additional tasks; empty — no annex"),
                day.Annex2TasksAnalysis, 3, v => day.Annex2TasksAnalysis = v, OpordElements.TasksAnnex));
            var mapMark = new SampleMark();
            body.Children.Add(Row(T("Załącznik 3. Mapa", "Annex 3. Map"), T("arkusz z generatora map albo obraz z dysku", "a sheet from the map generator or an image file"),
                MapAnnexEditor(day, mapMark), mapMark, OpordElements.MapAnnex));
        }

        private static FrameworkElement RolesEditor(OpordDayPlanModel day)
        {
            var stack = new StackPanel();
            var tableHost = new Border();
            stack.Children.Add(Switch(day.EnableRolesAnnex, T("Dołącz w tym dniu", "Attach on this day"), on =>
            {
                day.EnableRolesAnnex = on;
                Changed();
                Fill();
            }));
            stack.Children.Add(tableHost);

            void Fill()
            {
                if (!day.EnableRolesAnnex)
                {
                    tableHost.Child = Note(T("Wyłączony w tym dniu — role służą tylko jako lista w tabeli składu.", "Off on this day — the roles are only the list in the roster table."));
                    return;
                }
                var columns = new[] { 1.1, 2.6, 0.9 };
                var table = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                table.Children.Add(HeaderRow(columns, T("Rola", "Role"), T("Obowiązki", "Duties"), T("Zajęcie", "Duty mode")));
                foreach (var role in day.CustomRolesAnnex.ToList())
                {
                    var row = TableRow(columns);
                    Cell(row, 0, Line(role.RoleName, v => { role.RoleName = v; Changed(); }));
                    Cell(row, 1, Area(role.Description, 1, v => { role.Description = v; Changed(); }));
                    Cell(row, 2, Line(role.DutyMode, v => { role.DutyMode = v; Changed(); }));
                    var remove = RemoveButton(T("Usuń rolę", "Remove role") + " " + role.RoleName);
                    remove.VerticalAlignment = VerticalAlignment.Top;
                    remove.Click += (s, e) =>
                    {
                        day.CustomRolesAnnex.Remove(role);
                        Changed();
                        Fill();
                    };
                    Cell(row, 3, remove);
                    table.Children.Add(row);
                }
                var buttons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                var add = Button("AccentButton", "+ " + T("Dodaj rolę", "Add role"), null);
                add.Click += (s, e) =>
                {
                    day.CustomRolesAnnex.Add(new OpordRoleDefinitionRow { RoleName = "", Description = "", DutyMode = "" });
                    Changed();
                    Fill();
                };
                buttons.Children.Add(add);
                var restore = Button("LinkButton", T("Przywróć listę ról", "Restore the role list"),
                    T("Dziesięć ról z nowego rozkazu (Lider, Navi, RTO…) zamiast obecnej tabeli.", "The ten roles of a new order (Leader, Navi, RTO…) instead of the current table."));
                restore.Margin = new Thickness(12, 0, 0, 0);
                restore.Click += (s, e) =>
                {
                    var answer = MessageBox.Show(_win,
                        T("Zastąpić tabelę ról dziesięcioma rolami z nowego rozkazu?", "Replace the role table with the ten roles of a new order?"),
                        T("Załącznik 1", "Annex 1"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                    if (answer != MessageBoxResult.Yes) return;
                    day.CustomRolesAnnex = OpordBuilderManager.DefaultRolesAnnex();
                    if (En) OpordBuilderManager.TranslateOpordModelToCurrentLanguage(Model);
                    Changed();
                    Fill();
                };
                buttons.Children.Add(restore);
                table.Children.Add(buttons);
                tableHost.Child = table;
            }
            Fill();
            return stack;
        }

        /// <summary>
        /// Załącznik 3: mapa dnia (wcześniej mapa jednej strony, wstrzykiwana w formularz i trzymana tylko w pamięci).
        /// Obraz zapisuje się w pliku projektu; duży obraz Builder zmniejsza do 2400 px i zapisuje jako JPEG.
        /// </summary>
        private static FrameworkElement MapAnnexEditor(OpordDayPlanModel day, SampleMark mark)
        {
            var stack = new StackPanel();
            var details = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            stack.Children.Add(Switch(day.IncludeAnnex3Map, T("Dołącz mapę w tym dniu", "Attach the map on this day"), on =>
            {
                day.IncludeAnnex3Map = on;
                Changed();
                Fill();
            }));
            stack.Children.Add(details);

            void Fill()
            {
                details.Children.Clear();
                mark.Clear();
                if (!day.IncludeAnnex3Map)
                {
                    details.Children.Add(Note(T("Wyłączony w tym dniu — wydruk i telefon bez mapy.", "Off on this day — the printout and the phone have no map.")));
                    mark.Update();
                    return;
                }

                var buttons = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
                var capture = Button("SecondaryButton", "🗺 " + T("Pobierz arkusz z generatora map", "Take the sheet from the map generator"),
                    T("Obraz arkusza w obecnym stanie generatora map (siatka, AO, punkty).", "An image of the sheet as it is now in the map generator (grid, AO, points)."));
                capture.Margin = new Thickness(0, 0, 8, 4);
                capture.Click += (s, e) =>
                {
                    byte[]? png = null;
                    try { png = TacticalMapGeneratorView.CaptureCurrentMapSheetForOpordAnnex3Png(_win); } catch (Exception) { }
                    if (png == null || png.Length < 100 || !SetAnnexImage(day, png, T("Arkusz z generatora map", "Sheet from the map generator") + " · " + DateTime.Now.ToString("dd.MM HH:mm", CultureInfo.InvariantCulture)))
                    {
                        MessageBox.Show(_win,
                            T("Nie udało się pobrać arkusza z generatora map. Otwórz raz moduł „Generator map 1:1” i spróbuj ponownie albo wczytaj obraz z dysku.",
                              "Could not take the sheet from the map generator. Open the “1:1 Map Generator” module once and try again, or load an image file."),
                            T("Załącznik 3", "Annex 3"), MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    Changed();
                    Fill();
                };
                buttons.Children.Add(capture);
                var load = Button("SecondaryButton", "📂 " + T("Wczytaj obraz…", "Load image…"), T("Plik PNG, JPG albo BMP", "A PNG, JPG or BMP file"));
                load.Margin = new Thickness(0, 0, 8, 4);
                load.Click += (s, e) =>
                {
                    var dialog = new OpenFileDialog
                    {
                        Title = T("Obraz mapy do Załącznika 3", "Map image for Annex 3"),
                        Filter = T("Obrazy (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|Wszystkie pliki (*.*)|*.*",
                                   "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All files (*.*)|*.*")
                    };
                    bool? picked = _win != null ? dialog.ShowDialog(_win) : dialog.ShowDialog();
                    if (picked != true) return;
                    byte[] raw;
                    try { raw = File.ReadAllBytes(dialog.FileName); }
                    catch (Exception ex)
                    {
                        MessageBox.Show(_win, T("Nie udało się odczytać pliku: ", "Could not read the file: ") + ex.Message,
                            T("Załącznik 3", "Annex 3"), MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    if (!SetAnnexImage(day, raw, T("Plik ", "File ") + Path.GetFileName(dialog.FileName)))
                    {
                        MessageBox.Show(_win, T("To nie jest obraz, który Builder umie odczytać (PNG, JPG, BMP).", "This is not an image the Builder can read (PNG, JPG, BMP)."),
                            T("Załącznik 3", "Annex 3"), MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    Changed();
                    Fill();
                };
                buttons.Children.Add(load);

                byte[]? bytes = OpordProjectStore.ImageBytes(day.Annex3MapImageId);
                if (bytes != null)
                {
                    var remove = Button("LinkButton", T("Usuń obraz", "Remove image"), null);
                    remove.Margin = new Thickness(0, 0, 0, 4);
                    remove.Click += (s, e) =>
                    {
                        day.Annex3MapImageId = "";
                        day.Annex3MapSource = "";
                        Changed();
                        Fill();
                    };
                    buttons.Children.Add(remove);
                }
                details.Children.Add(buttons);

                if (bytes != null)
                {
                    var culture = CultureInfo.GetCultureInfo(En ? "en-US" : "pl-PL");
                    string source = string.IsNullOrWhiteSpace(day.Annex3MapSource) ? T("Obraz mapy", "Map image") : day.Annex3MapSource.Trim();
                    details.Children.Add(Note(source + " · " + PackageStatusSpec.SizeText(bytes.Length, culture)));
                    var preview = Preview(bytes);
                    if (preview != null)
                    {
                        details.Children.Add(new Border
                        {
                            Background = TacticalConfigPanel.BrushCardBg,
                            BorderBrush = TacticalConfigPanel.BrushTileBorder,
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(6),
                            Padding = new Thickness(6),
                            Margin = new Thickness(0, 6, 0, 10),
                            HorizontalAlignment = HorizontalAlignment.Left,
                            Child = preview
                        });
                    }
                }
                else
                {
                    var missing = Note(T("Bez obrazu — wydruk pokaże tylko tytuł i opis.", "No image — the printout shows only the title and the notes."));
                    missing.Foreground = WarnText;
                    details.Children.Add(missing);
                }

                details.Children.Add(Label(T("Tytuł mapy", "Map title"), 11.5, TacticalConfigPanel.BrushMutedText));
                var titleBox = Line(day.Annex3MapTitle, v => { day.Annex3MapTitle = v; Changed(); });
                titleBox.Margin = new Thickness(0, 3, 0, 8);
                mark.Watch(titleBox);
                details.Children.Add(titleBox);
                details.Children.Add(Label(T("Opis pod mapą — telefon pokazuje go przy rozkazie", "Notes under the map — the phone shows them with the order"), 11.5, TacticalConfigPanel.BrushMutedText));
                var notesBox = Area(day.Annex3MapNotes, 2, v => { day.Annex3MapNotes = v; Changed(); });
                notesBox.Margin = new Thickness(0, 3, 0, 0);
                mark.Watch(notesBox);
                details.Children.Add(notesBox);
                mark.Update();
            }
            Fill();
            return stack;
        }

        private static bool SetAnnexImage(OpordDayPlanModel day, byte[] raw, string source)
        {
            var prepared = PrepareAnnexImage(raw);
            if (prepared == null) return false;
            string id = OpordProjectStore.AddImage(prepared.Value.Bytes, prepared.Value.Mime);
            if (id.Length == 0) return false;
            day.Annex3MapImageId = id;
            day.Annex3MapSource = source;
            return true;
        }

        /// <summary>Obraz do projektu: PNG albo JPG do 2400 px i 3 MB bez zmian, większy — zmniejszony JPEG na białym tle.</summary>
        private static (byte[] Bytes, string Mime)? PrepareAnnexImage(byte[] raw)
        {
            if (raw == null || raw.Length < 16) return null;
            try
            {
                BitmapSource frame;
                using (var input = new MemoryStream(raw))
                {
                    var decoder = BitmapDecoder.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    frame = decoder.Frames[0];
                }
                int width = frame.PixelWidth, height = frame.PixelHeight;
                if (width <= 0 || height <= 0) return null;
                string mime = raw[0] == 0x89 && raw[1] == 0x50 ? "image/png" : raw[0] == 0xFF && raw[1] == 0xD8 ? "image/jpeg" : "";
                int longest = Math.Max(width, height);
                if (mime.Length > 0 && longest <= MaxImageSide && raw.Length <= KeepOriginalImageBytes) return (raw, mime);

                double scale = Math.Min(1.0, (double)MaxImageSide / longest);
                int w = Math.Max(1, (int)Math.Round(width * scale));
                int h = Math.Max(1, (int)Math.Round(height * scale));
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));
                    dc.DrawImage(frame, new Rect(0, 0, w, h));
                }
                var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                target.Render(visual);
                var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
                encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(target, PixelFormats.Bgr24, null, 0)));
                using var output = new MemoryStream();
                encoder.Save(output);
                return (output.ToArray(), "image/jpeg");
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Image? Preview(byte[] bytes)
        {
            try
            {
                var image = new BitmapImage();
                using (var stream = new MemoryStream(bytes))
                {
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth = 900;
                    image.StreamSource = stream;
                    image.EndInit();
                }
                image.Freeze();
                return new Image { Source = image, MaxHeight = 260, MaxWidth = 640, Stretch = Stretch.Uniform };
            }
            catch (Exception)
            {
                return null;
            }
        }

        // ------------------------------------------------------------------ tabele

        private static Grid TableRow(double[] stars, bool withRemove = true)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            foreach (double star in stars) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(star, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(withRemove ? 34 : 0) });
            return grid;
        }

        private static Grid HeaderRow(double[] stars, params string[] titles)
        {
            var grid = TableRow(stars);
            for (int i = 0; i < titles.Length; i++)
            {
                var title = Label(titles[i], 11.5, TacticalConfigPanel.BrushMutedText, FontWeights.SemiBold);
                title.Margin = new Thickness(2, 0, 6, 4);
                Grid.SetColumn(title, i);
                grid.Children.Add(title);
            }
            return grid;
        }

        private static void Cell(Grid row, int column, FrameworkElement element)
        {
            if (column < row.ColumnDefinitions.Count - 2) element.Margin = new Thickness(0, 0, 6, 0);
            else if (column == row.ColumnDefinitions.Count - 2) element.Margin = new Thickness(0, 0, 4, 0);
            Grid.SetColumn(element, column);
            row.Children.Add(element);
        }

        private static Button RemoveButton(string name)
        {
            var button = Button("IconButton", "✕", name);
            button.Width = 30;
            button.Height = 30;
            button.Padding = new Thickness(0);
            button.HorizontalAlignment = HorizontalAlignment.Right;
            AutomationProperties.SetName(button, name);
            return button;
        }

        private static TextBlock Note(string text)
        {
            var note = Wrapped(text, 12, TacticalConfigPanel.BrushMutedText);
            note.Margin = new Thickness(0, 6, 0, 0);
            return note;
        }
    }
}
