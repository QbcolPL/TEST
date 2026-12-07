#pragma warning disable CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Sekcja „2. Strony konfliktu” generatora paczek (etap 5): karty stron jedna pod drugą. Rozwinięta jest jedna,
    /// pozostałe pokazują jedną linię podsumowania. W karcie wiersze „etykieta — pole”; rzadziej zmieniane ustawienia
    /// (radio LoRa, własny link i klucz kanału, płytki USB, tabela kanałów głosowych) rozwijają się pod „zmień” i „edytuj”.
    /// Kolory jak w pozostałych modułach (Brush* z TacticalConfigPanel), przyciski ze stylów MainWindow.xaml.
    /// Teksty powstają w bieżącym języku, a po zmianie języka karty budują się od nowa.
    /// Na kartę można upuścić pliki tylko dla tej strony (etap 6, SourceDropView) — dlatego karty są zapisane w _factionCardSides.
    /// </summary>
    public static partial class TacticalConfigPanel
    {
        private const string NoI18nTag = "DYNAMIC_NO_I18N";

        /// <summary>Rozwinięta karta (-1 — wszystkie zwinięte). Po dodaniu strony rozwija się nowa.</summary>
        private static int _expandedFactionIndex;
        private static bool _factionLanguageHooked;
        private static readonly Dictionary<FactionProfileModel, TextBlock> _ownFilesLabels = new Dictionary<FactionProfileModel, TextBlock>();
        // Karty stron (zwinięte i rozwinięta) → ich strona: tu SourceDropView sprawdza, na którą kartę upuszczono pliki.
        private static readonly Dictionary<Border, FactionProfileModel> _factionCardSides = new Dictionary<Border, FactionProfileModel>();
        private static IReadOnlyList<SourceFileEntry> _lastSourceFiles = Array.Empty<SourceFileEntry>();

        private static UIElement BuildWrappedFactionsSection(Window win)
        {
            EnsureDefaultFactions();
            if (!_factionLanguageHooked)
            {
                _factionLanguageHooked = true;
                BuilderI18n.LanguageChanged += _ => RebuildWrappedFactionPanels(win);
            }
            var wrapper = new StackPanel { Tag = "INJECTED_FACTIONS" };
            _factionsListPanel = new StackPanel();
            wrapper.Children.Add(_factionsListPanel);
            RebuildWrappedFactionPanels(win);
            return wrapper;
        }

        private static void RebuildWrappedFactionPanels(Window win)
        {
            if (_factionsListPanel == null) return;
            EnsureDefaultFactions();
            _factionsListPanel.Children.Clear();
            _ownFilesLabels.Clear();
            _factionCardSides.Clear();
            if (_expandedFactionIndex >= _factions.Count) _expandedFactionIndex = _factions.Count - 1;
            for (int i = 0; i < _factions.Count; i++)
            {
                UIElement card = i == _expandedFactionIndex
                    ? BuildExpandedFactionCard(win, _factions[i], i)
                    : BuildCollapsedFactionCard(win, _factions[i], i);
                _factionsListPanel.Children.Add(card);
            }
            _factionsListPanel.Children.Add(BuildAddFactionButton(win));
            SyncActiveFactionToDefaultModel();
            UpdateFactionFileCounts(_lastSourceFiles);
        }

        /// <summary>
        /// Odnośnik „Zmień w karcie strony …” z rozkazu OPORD: generator paczek z rozwiniętą kartą tej strony.
        /// </summary>
        internal static void FocusFactionCard(Window win, string sideName)
        {
            if (win == null) return;
            string wanted = (sideName ?? "").Trim();
            int index = _factions.FindIndex(f => string.Equals((f?.Name ?? "").Trim(), wanted, StringComparison.OrdinalIgnoreCase));
            BuilderCoreSidebarAndProjectEngine.SwitchActiveModule(win, BuilderActiveModule.PackageGenerator);
            if (index < 0) return;
            _expandedFactionIndex = index;
            RebuildWrappedFactionPanels(win);
            var side = _factions[index];
            win.Dispatcher.BeginInvoke(new Action(() =>
            {
                var card = _factionCardSides.FirstOrDefault(kv => ReferenceEquals(kv.Value, side)).Key;
                card?.BringIntoView();
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>Strona karty (zwiniętej albo rozwiniętej) albo null, gdy to nie karta strony.</summary>
        internal static FactionProfileModel? FactionOfCard(Border? card) =>
            card != null && _factionCardSides.TryGetValue(card, out var side) ? side : null;

        /// <summary>Liczba plików tylko tej strony w rozwiniętej karcie — po każdym przeglądzie folderu source.</summary>
        private static void UpdateFactionFileCounts(IReadOnlyList<SourceFileEntry> files)
        {
            _lastSourceFiles = files ?? Array.Empty<SourceFileEntry>();
            bool english = IsEnglishUi();
            foreach (var pair in _ownFilesLabels)
            {
                int count = FactionCardSpec.CountOwnFiles(_lastSourceFiles, SanitizeFileName(pair.Key.Name).ToLowerInvariant());
                string text = FactionCardSpec.OwnFilesText(count, english);
                if (!string.Equals(pair.Value.Text, text, StringComparison.Ordinal)) pair.Value.Text = text;
            }
        }

        private static bool IsEnglishUi() => string.Equals(BuilderI18n.CurrentLang, "EN", StringComparison.OrdinalIgnoreCase);

        // ------------------------------------------------------------------ karta zwinięta

        private static Border BuildCollapsedFactionCard(Window win, FactionProfileModel fac, int index)
        {
            bool english = IsEnglishUi();
            var card = FactionCardFrame(expanded: false);
            var header = new Grid { Background = Brushes.Transparent };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dot = FactionDot(fac.ColorHex);
            var name = CardText(fac.Name, 13.5, Brushes.White);
            name.FontWeight = FontWeights.SemiBold;
            name.Margin = new Thickness(9, 0, 12, 0);
            var summary = CardText(FactionCardSpec.Summary(fac.ChannelName, fac.ChannelUrl, fac.OtsHost, fac.VoiceChannels?.Count ?? 0, english), 12, BrushMutedText);
            summary.TextTrimming = TextTrimming.CharacterEllipsis;
            var chevron = CardText("▸", 14, BrushMutedText);
            chevron.Margin = new Thickness(8, 0, 2, 0);

            Grid.SetColumn(name, 1);
            Grid.SetColumn(summary, 2);
            Grid.SetColumn(chevron, 3);
            header.Children.Add(dot);
            header.Children.Add(name);
            header.Children.Add(summary);
            header.Children.Add(chevron);
            // Cała karta jest „przyciskiem”: najechanie podświetla obwódkę jak przy przyciskach ekranu, kliknięcie rozwija kartę.
            card.Cursor = Cursors.Hand;
            BuilderShell.SetLiveToolTip(card, BuilderI18n.T(
                "Kliknij, żeby zmienić ustawienia strony " + fac.Name + ". Pliki upuszczone na kartę trafią tylko do jej paczki (aplikacje — do wszystkich).",
                "Click to change the settings of " + fac.Name + ". Files dropped on the card go only into its package (apps go into every package)."));
            card.MouseEnter += (_, __) => card.BorderBrush = BrushAccent;
            card.MouseLeave += (_, __) => card.BorderBrush = BrushTileBorder;
            card.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _expandedFactionIndex = index;
                RebuildWrappedFactionPanels(win);
            };
            card.Child = header;
            _factionCardSides[card] = fac;
            return card;
        }

        // ------------------------------------------------------------------ karta rozwinięta

        private static Border BuildExpandedFactionCard(Window win, FactionProfileModel fac, int index)
        {
            fac.VoiceChannels ??= new List<VoiceChannelModel>();
            bool english = IsEnglishUi();
            var card = FactionCardFrame(expanded: true);
            var stack = new StackPanel();

            // ── Nagłówek: kolor, nazwa, znacznik klucza kanału, usuń, zwiń ──
            var header = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dot = FactionDot(fac.ColorHex);
            var title = CardText(fac.Name, 15, Brushes.White);
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(9, 0, 10, 0);
            var badgeText = CardText("", 11, BrushAccent);
            badgeText.FontWeight = FontWeights.SemiBold;
            var badge = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center, Child = badgeText };
            void UpdateBadge()
            {
                var (level, text) = FactionCardSpec.KeyBadge(fac.Psk, fac.ChannelUrl, IsEnglishUi());
                badgeText.Text = text;
                badgeText.Foreground = LevelForeground(level);
                badge.Background = LevelBackground(level);
            }

            bool canRemove = _factions.Count > 1;
            var removeBtn = CardButton(win, "IconButton", "🗑", canRemove
                ? BuilderI18n.T("Usuń stronę " + fac.Name, "Remove " + fac.Name)
                : BuilderI18n.T("Musi zostać co najmniej jedna strona", "At least one faction has to stay"));
            removeBtn.IsEnabled = canRemove;
            removeBtn.Click += (_, __) =>
            {
                if (_factions.Count <= 1 || index >= _factions.Count) return;
                var answer = MessageBox.Show(win,
                    BuilderI18n.T("Usunąć stronę " + fac.Name + "?\n\nJej ustawienia znikną z projektu. Pliki w folderach out\\ i source\\factions\\ zostają.",
                                  "Remove " + fac.Name + "?\n\nIts settings leave the project. Files in the out\\ and source\\factions\\ folders stay."),
                    "Field TAK Hub Builder", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                if (answer != MessageBoxResult.Yes) return;
                _factions.RemoveAt(index);
                _expandedFactionIndex = Math.Max(0, index - 1);
                MarkDirty();
                RebuildWrappedFactionPanels(win);
            };
            var collapseBtn = CardButton(win, "IconButton", "▾", BuilderI18n.T("Zwiń kartę", "Collapse the card"));
            collapseBtn.Margin = new Thickness(4, 0, 0, 0);
            collapseBtn.Click += (_, __) =>
            {
                _expandedFactionIndex = -1;
                RebuildWrappedFactionPanels(win);
            };

            Grid.SetColumn(title, 1);
            Grid.SetColumn(badge, 2);
            Grid.SetColumn(removeBtn, 4);
            Grid.SetColumn(collapseBtn, 5);
            header.Children.Add(dot);
            header.Children.Add(title);
            header.Children.Add(badge);
            header.Children.Add(removeBtn);
            header.Children.Add(collapseBtn);
            stack.Children.Add(header);

            var rows = new Grid();
            rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ── Nazwa strony i kolor ──
            var nameBox = CardTextBox(fac.Name, v =>
            {
                string before = fac.Name;
                fac.Name = string.IsNullOrWhiteSpace(v) ? "STRONA" : v.Trim();
                // Rozkaz OPORD idzie za stroną (wcześniej po zmianie nazwy strona dostawała nowy, pusty rozkaz).
                OpordProjectStore.RenameSide(fac, before);
                title.Text = fac.Name;
                SyncActiveFactionToDefaultModel();
            });
            nameBox.FontWeight = FontWeights.SemiBold;
            var swatch = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = BrushFromHex(fac.ColorHex, Color.FromRgb(38, 132, 255)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            var colorLabel = new TextBlock { Text = BuilderI18n.T("Kolor", "Colour"), Tag = NoI18nTag, VerticalAlignment = VerticalAlignment.Center };
            var colorContent = new StackPanel { Orientation = Orientation.Horizontal };
            colorContent.Children.Add(swatch);
            colorContent.Children.Add(colorLabel);
            var colorBtn = CardButton(win, "SecondaryButton", "", BuilderI18n.T("Kolor strony na mapie, plakacie i w telefonie", "The faction's colour on the map, the poster and the phone"));
            colorLabel.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = colorBtn });
            colorBtn.Content = colorContent;
            colorBtn.Margin = new Thickness(8, 0, 0, 0);

            // Kolor zespołu w ATAK: ATAK ma tylko 14 kolorów — obok listy widać, który z nich telefon ustawi w ATAK.
            var atakTeamDot = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Margin = new Thickness(10, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            var atakTeamText = CardText("", 12, BrushMutedText);
            var atakTeamResult = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            atakTeamResult.Children.Add(atakTeamDot);
            atakTeamResult.Children.Add(atakTeamText);
            void UpdateAtakTeam()
            {
                string team = AtakTeamSpec.Resolve(fac.AtakTeam, fac.ColorHex);
                atakTeamDot.Background = BrushFromHex(AtakTeamSpec.HexOf(team), Color.FromRgb(255, 255, 255));
                atakTeamText.Text = AtakTeamSpec.ResultText(team, IsEnglishUi());
            }
            UpdateAtakTeam();

            colorBtn.Click += (_, __) =>
            {
                string picked = ShowRgbColorPickerDialog(win, fac.Name, fac.ColorHex);
                if (string.IsNullOrEmpty(picked)) return;
                fac.ColorHex = picked;
                var brush = BrushFromHex(picked, Color.FromRgb(38, 132, 255));
                swatch.Background = brush;
                dot.Background = brush;
                UpdateAtakTeam();
                MarkDirty();
                SyncActiveFactionToDefaultModel();
            };
            AddCardRow(rows, BuilderI18n.T("Nazwa strony", "Faction name"), Pair(nameBox, colorBtn));

            var atakTeamCombo = CardCombo(win, AtakTeamSpec.Choices(english), AtakTeamSpec.ChoiceFor(fac.AtakTeam, english), v =>
            {
                fac.AtakTeam = AtakTeamSpec.FromChoice(v);
                SyncActiveFactionToDefaultModel();
                UpdateAtakTeam();
            });
            BuilderShell.SetLiveToolTip(atakTeamCombo, AtakTeamSpec.ToolTip(english));
            AddCardRow(rows, BuilderI18n.T("Kolor w ATAK", "ATAK team colour"), Pair(atakTeamCombo, atakTeamResult));

            // ── Kanał Meshtastic: nazwa i nowy klucz; szczegóły kanału są pod „zmień” przy radiu ──
            var chNameCheck = CheckLine();
            var chLinkCheck = CheckLine();
            var keyCheck = CheckLine();
            TextBox pskBox = null;
            var newKeyBtn = CardButton(win, "AccentButton", BuilderI18n.T("🎲 Nowy klucz", "🎲 New key"));
            newKeyBtn.Margin = new Thickness(8, 0, 0, 0);
            ToolTipService.SetShowOnDisabled(newKeyBtn, true);
            void UpdateKeyCheck()
            {
                bool en = IsEnglishUi();
                // Kanał z linku ma klucz w linku — nowy klucz strony i tak nie trafiłby do paczki.
                bool fromLink = MeshChannelLinkSpec.IsChannelLink(fac.ChannelUrl);
                newKeyBtn.IsEnabled = !fromLink;
                BuilderShell.SetLiveToolTip(newKeyBtn, FactionCardSpec.NewKeyToolTip(fromLink, en));
                if (fromLink)
                    ShowCheck(keyCheck, null);
                else
                    ShowCheck(keyCheck, ChannelKeySpec.Describe(fac.Psk, en));
                UpdateBadge();
            }
            var chNameBox = CardTextBox(fac.ChannelName, v =>
            {
                fac.ChannelName = v.Trim();
                SyncActiveFactionToDefaultModel();
                ShowCheck(chNameCheck, ChannelNameSpec.Describe(fac.ChannelName, IsEnglishUi()));
            });
            newKeyBtn.Click += (_, __) =>
            {
                bool en = IsEnglishUi();
                // Strona ma już klucz prywatny: nowy odetnie telefony i płytki z obecnym — najpierw pytanie (domyślnie „Nie”).
                if (ChannelKeySpec.IsPrivate(fac.Psk))
                {
                    string question = FactionCardSpec.NewKeyQuestion(fac.Name, en);
                    var answer = win != null
                        ? MessageBox.Show(win, question, "Field TAK Hub Builder", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
                        : MessageBox.Show(question, "Field TAK Hub Builder", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                    if (answer != MessageBoxResult.Yes) return;
                }
                fac.Psk = TacticalConfigModel.GenerateRandomBase64Psk();
                if (pskBox != null) pskBox.Text = fac.Psk; // pole w „zmień” — jego obsługa zapisze projekt
                else MarkDirty();
                SyncActiveFactionToDefaultModel();
                UpdateKeyCheck();
                // Klucz widać tylko pod „zmień” przy radiu, a znacznik „klucz prywatny” się nie zmienia — wcześniej karta
                // wyglądała po kliknięciu tak samo i przycisk sprawiał wrażenie zepsutego. Wiersz pod kanałem mówi teraz,
                // że klucz jest nowy (odcisk jest inny dla każdego klucza) i co zrobić dalej.
                ShowNote(keyCheck, FactionCardSpec.NewKeyNote(ChannelKeySpec.Fingerprint(fac.Psk), en));
            };
            AddCardRow(rows, BuilderI18n.T("Kanał Meshtastic", "Meshtastic channel"), Pair(chNameBox, newKeyBtn));
            AddCardContinuation(rows, chNameCheck);
            AddCardContinuation(rows, keyCheck);

            // ── Radio LoRa: podsumowanie, a pod „zmień” region, preset, skoki, własny link i klucz kanału, płytki USB ──
            var radioSummary = CardText(FactionCardSpec.RadioSummary(fac.LoraRegion, fac.LoraModemPreset, fac.HopLimit, english), 12.5, Brushes.White);
            void UpdateRadioSummary() => radioSummary.Text = FactionCardSpec.RadioSummary(fac.LoraRegion, fac.LoraModemPreset, fac.HopLimit, IsEnglishUi());
            var radioDetails = DetailsPanel();
            var radioToggle = CardButton(win, "LinkButton", BuilderI18n.T("zmień", "change"));
            var radioStack = new StackPanel();

            var radioGrid = new Grid();
            radioGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            radioGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            radioGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            string regionInit = LoraRegionSpec.Normalize(fac.LoraRegion);
            var regionItems = LoraRegionSpec.Options.ToList();
            if (!regionItems.Contains(regionInit)) regionItems.Add(regionInit);
            var regionCombo = CardCombo(win, regionItems.ToArray(), regionInit, v =>
            {
                fac.LoraRegion = v;
                Current.LoraRegion = v;
                UpdateRadioSummary();
            });
            string presetInit = string.IsNullOrWhiteSpace(fac.LoraModemPreset) ? "SHORT_FAST" : fac.LoraModemPreset.Trim().ToUpperInvariant();
            var presetItems = new List<string> { "SHORT_FAST", "MEDIUM_FAST", "MEDIUM_SLOW", "LONG_FAST" };
            if (!presetItems.Contains(presetInit)) presetItems.Add(presetInit);
            var presetCombo = CardCombo(win, presetItems.ToArray(), presetInit, v =>
            {
                fac.LoraModemPreset = v;
                Current.LoraModemPreset = v;
                UpdateRadioSummary();
            });
            var hopsBox = CardTextBox(fac.HopLimit.ToString(System.Globalization.CultureInfo.InvariantCulture), v =>
            {
                if (int.TryParse(v.Trim(), out int hops))
                {
                    fac.HopLimit = Math.Clamp(hops, 1, 7);
                    UpdateRadioSummary();
                }
            });
            var regionField = LabeledField(BuilderI18n.T("Region", "Region"), regionCombo);
            var presetField = LabeledField(BuilderI18n.T("Profil radia (preset)", "Radio preset"), presetCombo);
            var hopsField = LabeledField(BuilderI18n.T("Skoki (1–7)", "Hops (1–7)"), hopsBox);
            regionField.Margin = new Thickness(0, 0, 8, 8);
            presetField.Margin = new Thickness(0, 0, 8, 8);
            hopsField.Margin = new Thickness(0, 0, 0, 8);
            Grid.SetColumn(presetField, 1);
            Grid.SetColumn(hopsField, 2);
            radioGrid.Children.Add(regionField);
            radioGrid.Children.Add(presetField);
            radioGrid.Children.Add(hopsField);
            radioStack.Children.Add(radioGrid);

            var chLinkBox = CardTextBox(fac.ChannelUrl, v =>
            {
                fac.ChannelUrl = v.Trim();
                ShowCheck(chLinkCheck, MeshChannelLinkSpec.Describe(fac.ChannelUrl, IsEnglishUi()));
                UpdateKeyCheck();
            });
            radioStack.Children.Add(LabeledField(BuilderI18n.T("Własny link kanału (opcjonalnie, zastępuje nazwę i klucz)", "Custom channel link (optional, replaces the name and key)"),
                HintBox(chLinkBox, "https://meshtastic.org/e/#…")));
            radioStack.Children.Add(chLinkCheck);

            pskBox = CardTextBox(fac.Psk, v =>
            {
                fac.Psk = v.Trim();
                SyncActiveFactionToDefaultModel();
                UpdateKeyCheck();
            });
            pskBox.FontFamily = new FontFamily("Consolas");
            radioStack.Children.Add(LabeledField(BuilderI18n.T("Klucz kanału (Base64, AES-256)", "Channel key (Base64, AES-256)"), pskBox));

            var usbBtn = CardButton(win, "SecondaryButton", BuilderI18n.T("🔌 Programuj płytki USB tej strony", "🔌 Program this faction's USB boards"));
            usbBtn.HorizontalAlignment = HorizontalAlignment.Left;
            usbBtn.Margin = new Thickness(0, 4, 0, 0);
            usbBtn.Click += (_, __) => MeshtasticUsbProvisionerView.ShowUsbProvisionerForFaction(win, fac.Name);
            radioStack.Children.Add(usbBtn);
            radioDetails.Child = radioStack;

            radioToggle.Click += (_, __) => ToggleDetails(radioDetails, radioToggle, BuilderI18n.T("zmień", "change"));
            AddCardRow(rows, BuilderI18n.T("Radio LoRa", "LoRa radio"), SummaryWithAction(radioSummary, radioToggle));
            AddCardContinuation(rows, radioDetails);

            // ── Serwer TAK i link rejestracji ──
            var hostCheck = CheckLine();
            var hostBox = CardTextBox(fac.OtsHost ?? "", v =>
            {
                fac.OtsHost = v.Trim();
                ShowCheck(hostCheck, TakServerAddress.Describe(fac.OtsHost, IsEnglishUi()));
            });
            AddCardRow(rows, BuilderI18n.T("Serwer TAK", "TAK server"),
                HintBox(hostBox, BuilderI18n.T("np. tak.example.org:8089 — puste: tylko sieć Meshtastic", "e.g. tak.example.org:8089 — empty: Meshtastic only")));
            AddCardContinuation(rows, hostCheck);

            var enrollCheck = CheckLine();
            var enrollBox = CardTextBox(fac.EnrollmentUri ?? "", v =>
            {
                fac.EnrollmentUri = v.Trim();
                ShowCheck(enrollCheck, EnrollmentLinkSpec.Describe(fac.EnrollmentUri, IsEnglishUi()));
            });
            AddCardRow(rows, BuilderI18n.T("Link rejestracji", "Enrollment link"),
                HintBox(enrollBox, BuilderI18n.T("wklej link z panelu OpenTAK (tak://…)", "paste the link from the OpenTAK panel (tak://…)")));
            AddCardContinuation(rows, enrollCheck);

            // ── Wysyłanie pozycji (lista w bieżącym języku; z powrotem na wartość modelu przez FromDisplay) ──
            var positionItems = PositionReportingSpec.Options.Select(o => english ? BuilderI18n.TranslateTextSmart(o, true) : o).ToArray();
            int positionIndex = PositionReportingSpec.Normalize(fac.PliStrategy) == PositionReportingSpec.Dynamic ? 1 : 0;
            var positionCombo = CardCombo(win, positionItems, positionItems[positionIndex], v =>
            {
                fac.PliStrategy = PositionReportingSpec.FromDisplay(v);
                Current.LocationReportingStrategy = fac.PliStrategy;
            });
            AddCardRow(rows, BuilderI18n.T("Wysyłanie pozycji", "Position reporting"), positionCombo);

            // ── Kanały głosowe: podsumowanie, a pod „edytuj” tabela ──
            var voiceSummary = CardText("", 12.5, Brushes.White);
            voiceSummary.TextTrimming = TextTrimming.CharacterEllipsis;
            void UpdateVoiceSummary() => voiceSummary.Text = FactionCardSpec.VoiceSummary(fac.VoiceChannels.Select(c => ((string?)c.RoleName, (string?)c.FreqMhz)), IsEnglishUi());
            var voiceDetails = DetailsPanel();
            var voiceToggle = CardButton(win, "LinkButton", BuilderI18n.T("edytuj", "edit"));
            voiceDetails.Child = BuildVoiceChannelsEditor(win, fac, UpdateVoiceSummary);
            voiceToggle.Click += (_, __) => ToggleDetails(voiceDetails, voiceToggle, BuilderI18n.T("edytuj", "edit"));
            UpdateVoiceSummary();
            AddCardRow(rows, BuilderI18n.T("Kanały głosowe", "Voice channels"), SummaryWithAction(voiceSummary, voiceToggle));
            AddCardContinuation(rows, voiceDetails);

            // ── Telefon SOS ──
            var sosBox = CardTextBox(fac.EmergencyPhone ?? "", v => { fac.EmergencyPhone = v.Trim(); });
            AddCardRow(rows, BuilderI18n.T("Telefon SOS", "SOS phone"),
                HintBox(sosBox, BuilderI18n.T("numer organizatora lub medyka", "the organiser's or medic's number")));

            // ── Pliki tylko tej strony (source\factions\<strona>\): liczba plików i folder ──
            var ownFilesCount = CardText(FactionCardSpec.OwnFilesText(0, english), 12.5, Brushes.White);
            _ownFilesLabels[fac] = ownFilesCount;
            var ownFilesBtn = CardButton(win, "LinkButton", BuilderI18n.T("📂 otwórz folder", "📂 open folder"),
                BuilderI18n.T("Pliki z tego folderu trafią tylko do paczki tej strony. Możesz też upuścić je na kartę strony.",
                              "Files in this folder go only into this faction's package. You can also drop them on the faction's card."));
            ownFilesBtn.Click += async (_, __) =>
            {
                try
                {
                    string srcDir = GetPrimarySourceDirectory(win);
                    string slug = SanitizeFileName(fac.Name).ToLowerInvariant();
                    await Task.Run(() => EnsureFactionFoldersInitialized(srcDir, new List<(string, string)> { (slug, fac.ColorHex) }));
                    TryOpenFolderInExplorer(Path.Combine(srcDir, "factions", slug));
                }
                catch { }
            };
            AddCardRow(rows, BuilderI18n.T("Pliki strony", "Faction files"), SummaryWithAction(ownFilesCount, ownFilesBtn));

            stack.Children.Add(rows);
            card.Child = stack;
            _factionCardSides[card] = fac;

            ShowCheck(chNameCheck, ChannelNameSpec.Describe(fac.ChannelName, english));
            ShowCheck(chLinkCheck, MeshChannelLinkSpec.Describe(fac.ChannelUrl, english));
            ShowCheck(hostCheck, TakServerAddress.Describe(fac.OtsHost, english));
            ShowCheck(enrollCheck, EnrollmentLinkSpec.Describe(fac.EnrollmentUri, english));
            UpdateKeyCheck();
            return card;
        }

        /// <summary>Tabela kanałów głosowych strony (rola, pasmo, częstotliwość, ton) i „+ Dodaj kanał”.</summary>
        private static UIElement BuildVoiceChannelsEditor(Window win, FactionProfileModel fac, Action changed)
        {
            var editor = new StackPanel();
            var header = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            var rowsHost = new StackPanel();
            var emptyNote = CardText(BuilderI18n.T("Brak kanałów — dodaj je, jeśli mają trafić do paczki i na plakat.",
                                                    "No channels — add them if they should go into the package and onto the poster."), 11.5, BrushMutedText);
            emptyNote.TextWrapping = TextWrapping.Wrap;
            emptyNote.Margin = new Thickness(0, 0, 0, 6);

            void Columns(Grid g)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            }
            Columns(header);
            string[] titles =
            {
                BuilderI18n.T("Rola / kanał", "Role / channel"),
                BuilderI18n.T("Pasmo", "Band"),
                BuilderI18n.T("Częstotliwość / CH", "Frequency / CH"),
                BuilderI18n.T("CTCSS / DCS / TG", "CTCSS / DCS / TG")
            };
            for (int i = 0; i < titles.Length; i++)
            {
                var t = CardText(titles[i], 11, BrushMutedText);
                t.Margin = new Thickness(2, 0, 4, 0);
                Grid.SetColumn(t, i);
                header.Children.Add(t);
            }
            editor.Children.Add(header);
            editor.Children.Add(emptyNote);
            editor.Children.Add(rowsHost);

            void RebuildRows()
            {
                rowsHost.Children.Clear();
                bool any = fac.VoiceChannels.Count > 0;
                header.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                emptyNote.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
                foreach (var channel in fac.VoiceChannels.ToList())
                {
                    var ch = channel;
                    var row = new Grid { Margin = new Thickness(0, 0, 0, 4) };
                    Columns(row);
                    var roleBox = CardTextBox(ch.RoleName, v => { ch.RoleName = v; changed(); });
                    string band = string.IsNullOrWhiteSpace(ch.BandType) ? "PMR" : ch.BandType.Trim();
                    var bands = new List<string> { "PMR", "VHF/UHF", "DMR" };
                    if (!bands.Contains(band)) bands.Add(band); // pasmo ze starszego projektu zostaje widoczne
                    var bandCombo = CardCombo(win, bands.ToArray(), band, v => { ch.BandType = v; changed(); });
                    var freqBox = CardTextBox(ch.FreqMhz, v => { ch.FreqMhz = v; changed(); });
                    BuilderShell.SetLiveToolTip(freqBox, BuilderI18n.T("Np. CH 1 (446.00625) albo 446.006 MHz", "E.g. CH 1 (446.00625) or 446.006 MHz"));
                    var toneBox = CardTextBox(ch.ToneOrCode, v => { ch.ToneOrCode = v; changed(); });
                    BuilderShell.SetLiveToolTip(toneBox, BuilderI18n.T("Np. CTCSS 67.0 Hz, DCS 023 albo CC1 TS1 TG99", "E.g. CTCSS 67.0 Hz, DCS 023 or CC1 TS1 TG99"));
                    var removeBtn = CardButton(win, "IconButton", "✕", BuilderI18n.T("Usuń kanał", "Remove the channel"));
                    removeBtn.Click += (_, __) =>
                    {
                        fac.VoiceChannels.Remove(ch);
                        MarkDirty();
                        changed();
                        RebuildRows();
                    };
                    roleBox.Margin = new Thickness(0, 0, 4, 0);
                    bandCombo.Margin = new Thickness(0, 0, 4, 0);
                    freqBox.Margin = new Thickness(0, 0, 4, 0);
                    toneBox.Margin = new Thickness(0, 0, 4, 0);
                    Grid.SetColumn(bandCombo, 1);
                    Grid.SetColumn(freqBox, 2);
                    Grid.SetColumn(toneBox, 3);
                    Grid.SetColumn(removeBtn, 4);
                    row.Children.Add(roleBox);
                    row.Children.Add(bandCombo);
                    row.Children.Add(freqBox);
                    row.Children.Add(toneBox);
                    row.Children.Add(removeBtn);
                    rowsHost.Children.Add(row);
                }
            }

            var addBtn = CardButton(win, "AccentButton", BuilderI18n.T("+ Dodaj kanał", "+ Add channel"));
            addBtn.HorizontalAlignment = HorizontalAlignment.Left;
            addBtn.Margin = new Thickness(0, 4, 0, 0);
            addBtn.Click += (_, __) =>
            {
                // Nowy wiersz bez wymyślonej częstotliwości i tonu — wpisuje je organizator.
                fac.VoiceChannels.Add(new VoiceChannelModel
                {
                    RoleName = BuilderI18n.T("Kanał ", "Channel ") + (fac.VoiceChannels.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    BandType = "PMR",
                    FreqMhz = "",
                    ToneOrCode = ""
                });
                MarkDirty();
                changed();
                RebuildRows();
            };
            editor.Children.Add(addBtn);
            RebuildRows();
            return editor;
        }

        /// <summary>„+ Dodaj stronę” pod kartami: nowa strona z własnym losowym kluczem i ustawieniami radia ostatniej strony.</summary>
        private static UIElement BuildAddFactionButton(Window win)
        {
            var addBtn = CardButton(win, "SecondaryButton", BuilderI18n.T("+ Dodaj stronę", "+ Add faction"),
                BuilderI18n.T("Każda strona dostaje własną paczkę i własny kanał Meshtastic.", "Each faction gets its own package and its own Meshtastic channel."));
            addBtn.HorizontalAlignment = HorizontalAlignment.Left;
            addBtn.Margin = new Thickness(0, 4, 0, 0);
            addBtn.Click += (_, __) =>
            {
                string[] palette = { "#2ECC71", "#F5B82E", "#9B59B6", "#FF9F43", "#1FE0C5", "#E84393", "#A3CB38", "#00CEC9", "#54A0FF", "#FF6B6B", "#5F27CD", "#10AC84" };
                int nextNum = _factions.Count + 1;
                while (_factions.Any(f => string.Equals(f.Name, nextNum == 3 ? "ORGA" : "STRONA-" + nextNum, StringComparison.OrdinalIgnoreCase)))
                    nextNum++;
                string newName = nextNum == 3 ? "ORGA" : "STRONA-" + nextNum;
                string newChannel = nextNum == 3 ? "ORGA-HQ" : "TAK-CH" + nextNum;
                var usedHexes = new HashSet<string>(_factions.Select(f => (f.ColorHex ?? "").Trim().ToUpperInvariant()), StringComparer.OrdinalIgnoreCase);
                string hex = palette.FirstOrDefault(p => !usedHexes.Contains(p.ToUpperInvariant()));
                if (string.IsNullOrEmpty(hex))
                {
                    var rng = new Random(Guid.NewGuid().GetHashCode());
                    do { hex = "#" + rng.Next(45, 240).ToString("X2") + rng.Next(55, 240).ToString("X2") + rng.Next(45, 240).ToString("X2"); } while (usedHexes.Contains(hex));
                }
                var template = _factions.Count > 0 ? _factions[_factions.Count - 1] : new FactionProfileModel();
                // Nowa strona: własny losowy klucz i pusta tabela kanałów głosowych (bez przykładowych częstotliwości).
                _factions.Add(new FactionProfileModel
                {
                    Name = newName,
                    ColorHex = hex,
                    ChannelName = newChannel,
                    Psk = TacticalConfigModel.GenerateRandomBase64Psk(),
                    PliStrategy = template.PliStrategy,
                    LoraRegion = template.LoraRegion,
                    LoraModemPreset = template.LoraModemPreset,
                    HopLimit = template.HopLimit,
                    OtsHost = template.OtsHost,
                    EmergencyPhone = template.EmergencyPhone,
                    VoiceChannels = new List<VoiceChannelModel>()
                });
                _expandedFactionIndex = _factions.Count - 1;
                MarkDirty();
                RebuildWrappedFactionPanels(win);
            };
            return addBtn;
        }

        // ------------------------------------------------------------------ elementy kart

        private static Border FactionCardFrame(bool expanded) => new Border
        {
            Background = BrushInputBg,
            BorderBrush = expanded ? BrushAccent : BrushTileBorder,
            BorderThickness = new Thickness(expanded ? 1.5 : 1),
            CornerRadius = new CornerRadius(8),
            Padding = expanded ? new Thickness(14, 12, 14, 8) : new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };

        internal static Border FactionDot(string colorHex) => new Border
        {
            Width = 12,
            Height = 12,
            CornerRadius = new CornerRadius(6),
            Background = BrushFromHex(colorHex, Color.FromRgb(38, 132, 255)),
            VerticalAlignment = VerticalAlignment.Center
        };

        internal static TextBlock CardText(string text, double size, Brush foreground) => new TextBlock
        {
            Text = text ?? "",
            FontSize = size,
            Foreground = foreground,
            Tag = NoI18nTag,
            VerticalAlignment = VerticalAlignment.Center
        };

        private static StackPanel LabeledField(string label, UIElement control)
        {
            var field = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var caption = CardText(label, 11.5, BrushMutedText);
            caption.Margin = new Thickness(0, 0, 0, 3);
            field.Children.Add(caption);
            field.Children.Add(control);
            return field;
        }

        /// <summary>Pole tekstowe karty — ten sam wygląd co pola pozostałych modułów, tylko wyższe. Zmiana zapisuje projekt.</summary>
        private static TextBox CardTextBox(string text, Action<string> changed)
        {
            var box = (TextBox)TextCtrl(text ?? "", changed);
            box.Height = 30;
            box.FontSize = 12.5;
            box.Padding = new Thickness(8, 0, 8, 0);
            box.CaretBrush = Brushes.White;
            return box;
        }

        private static ComboBox CardCombo(Window win, string[] items, string selected, Action<string> changed)
        {
            var combo = (ComboBox)ComboCtrl(items, selected, win, changed);
            combo.Height = 30;
            combo.FontSize = 12;
            return combo;
        }

        /// <summary>Przycisk ze stylem z MainWindow.xaml (SecondaryButton, AccentButton, LinkButton, IconButton).</summary>
        internal static Button CardButton(Window win, string styleKey, string text, string tooltip = null)
        {
            var button = new Button { Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            if (win?.TryFindResource(styleKey) is Style style) button.Style = style;
            if (!string.IsNullOrEmpty(text))
            {
                // Tekst jako TextBlock bez tłumacza interfejsu (powstaje już w bieżącym języku); kolor bierze z przycisku,
                // bo domyślny styl TextBlock z MainWindow.xaml ustawiłby biały także na jasnych przyciskach.
                var caption = new TextBlock { Text = text, Tag = NoI18nTag };
                caption.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = button });
                button.Content = caption;
            }
            if (!string.IsNullOrEmpty(tooltip)) BuilderShell.SetLiveToolTip(button, tooltip);
            return button;
        }

        private static Grid Pair(UIElement main, UIElement side)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(side, 1);
            grid.Children.Add(main);
            grid.Children.Add(side);
            return grid;
        }

        /// <summary>Podsumowanie (tekst) i link „zmień” / „edytuj” tuż za nim.</summary>
        private static UIElement SummaryWithAction(TextBlock summary, Button action)
        {
            var panel = new DockPanel { LastChildFill = true };
            action.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(action, Dock.Right);
            panel.Children.Add(action);
            panel.Children.Add(summary);
            return panel;
        }

        /// <summary>Pole z podpowiedzią widoczną, dopóki pole jest puste.</summary>
        private static Grid HintBox(TextBox box, string hint)
        {
            var grid = new Grid();
            var hintText = CardText(hint, 12, BrushMutedText);
            hintText.IsHitTestVisible = false;
            hintText.FontStyle = FontStyles.Italic;
            hintText.Margin = new Thickness(10, 0, 10, 0);
            hintText.TextTrimming = TextTrimming.CharacterEllipsis;
            hintText.Visibility = string.IsNullOrEmpty(box.Text) ? Visibility.Visible : Visibility.Collapsed;
            box.TextChanged += (_, __) => hintText.Visibility = string.IsNullOrEmpty(box.Text) ? Visibility.Visible : Visibility.Collapsed;
            grid.Children.Add(box);
            grid.Children.Add(hintText);
            return grid;
        }

        private static Border DetailsPanel() => new Border
        {
            Background = BrushCardBg,
            BorderBrush = BrushTileBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 10, 12, 6),
            Margin = new Thickness(0, 2, 0, 10),
            Visibility = Visibility.Collapsed
        };

        private static void ToggleDetails(Border details, Button toggle, string openCaption)
        {
            bool show = details.Visibility != Visibility.Visible;
            details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (toggle.Content is TextBlock caption) caption.Text = show ? BuilderI18n.T("zwiń", "hide") : openCaption;
        }

        private static void AddCardRow(Grid rows, string label, UIElement content)
        {
            int row = rows.RowDefinitions.Count;
            rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var caption = CardText(label, 12, BrushMutedText);
            caption.Margin = new Thickness(0, 0, 10, 8);
            caption.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(caption, row);
            if (content is FrameworkElement element) element.Margin = new Thickness(0, 0, 0, 8);
            Grid.SetRow(content, row);
            Grid.SetColumn(content, 1);
            rows.Children.Add(caption);
            rows.Children.Add(content);
        }

        private static void AddCardContinuation(Grid rows, UIElement content)
        {
            int row = rows.RowDefinitions.Count;
            rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(content, row);
            Grid.SetColumn(content, 1);
            rows.Children.Add(content);
        }

        /// <summary>
        /// Uwaga do pola — ten sam pomarańczowy co uwagi w „Gotowości” i w oknie „Rozdaj paczkę”; ukryta, gdy pole jest
        /// w porządku. Tekst powstaje w bieżącym języku.
        /// </summary>
        private static TextBlock CheckLine()
        {
            var line = CardText("", 11.5, BadgeWarningText);
            line.TextWrapping = TextWrapping.Wrap;
            line.Margin = new Thickness(0, -4, 0, 8);
            line.Visibility = Visibility.Collapsed;
            return line;
        }

        private static void ShowCheck(TextBlock line, string problem)
        {
            if (string.IsNullOrEmpty(problem))
            {
                line.Text = "";
                line.Visibility = Visibility.Collapsed;
                return;
            }
            line.Text = "! " + problem;
            line.Foreground = BadgeWarningText;
            line.Visibility = Visibility.Visible;
        }

        /// <summary>Potwierdzenie w wierszu pod polem (np. nowy klucz) — w kolorze „gotowe”, nie ostrzeżenia.</summary>
        private static void ShowNote(TextBlock line, string note)
        {
            line.Text = "✓ " + note;
            line.Foreground = LevelForeground(StatusLevel.Ok);
            line.Visibility = Visibility.Visible;
        }

        private static readonly SolidColorBrush BadgeOkBackground = CreateFrozenBrush(18, 48, 44);
        private static readonly SolidColorBrush BadgeWarningBackground = CreateFrozenBrush(58, 42, 12);
        private static readonly SolidColorBrush BadgeInfoBackground = CreateFrozenBrush(22, 38, 43);
        private static readonly SolidColorBrush BadgeWarningText = CreateFrozenBrush(250, 176, 64);

        internal static Brush LevelForeground(StatusLevel level) => level switch
        {
            StatusLevel.Ok => BrushAccent,
            StatusLevel.Warning => BadgeWarningText,
            _ => BrushMutedText
        };

        internal static Brush LevelBackground(StatusLevel level) => level switch
        {
            StatusLevel.Ok => BadgeOkBackground,
            StatusLevel.Warning => BadgeWarningBackground,
            _ => BadgeInfoBackground
        };
    }
}
