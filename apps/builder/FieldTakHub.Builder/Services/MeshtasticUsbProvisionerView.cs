#pragma warning disable CS0414, CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FieldTakHub.Builder.Services.Shell;
using FieldTakHub.Builder.Services.Usb;
using Microsoft.Win32;

namespace FieldTakHub.Builder.Services
{
    internal static class NativeMeshtasticSerialEngine
    {
        /// <summary>
        /// Sprawdza klucz kanału przed programowaniem płytki. Zwraca opis problemu albo null, gdy klucz jest poprawny.
        /// Meshtastic przyjmuje klucz 16 B (AES-128) lub 32 B (AES-256); pusty klucz oznacza kanał bez szyfrowania.
        /// </summary>
        internal static string? DescribePskProblem(string? base64Psk)
        {
            if (string.IsNullOrWhiteSpace(base64Psk))
                return "Strona nie ma klucza PSK – płytka dostałaby kanał bez szyfrowania. Wygeneruj klucz w konfiguracji strony.";
            byte[] bytes;
            try { bytes = Convert.FromBase64String(base64Psk.Trim()); }
            catch (FormatException) { return "Klucz PSK strony nie jest poprawnym Base64. Popraw albo wygeneruj klucz w konfiguracji strony."; }
            if (bytes.Length != 16 && bytes.Length != 32)
                return $"Klucz PSK ma {bytes.Length} B – Meshtastic wymaga 16 B (AES-128) lub 32 B (AES-256).";
            return null;
        }
    }

    /// <summary>
    /// Programator płytek USB: po lewej strona (kanał, klucz, radio z karty strony), nazwy płytek i rola; po prawej
    /// podłączone płytki — każdy port ma wiersz ze stanem — oraz płytki zaprogramowane w tej sesji i log portu.
    /// Rozmowa z płytką idzie w tle (UsbBoardWorker), reguły i teksty są w UsbBoardSpec.
    /// </summary>
    public static class MeshtasticUsbProvisionerView
    {
        private enum RowState { Booting, Ready, Programming, Restarting, Checking, Verified, Different, SameBoard, NoResponse, Busy, NotBack, Failed }

        /// <summary>Jeden podłączony port i to, co programator o nim wie.</summary>
        private sealed class BoardRow
        {
            public string Port = "";
            public string Chip = "USB";
            public BoardSnapshot Board;
            public RowState State = RowState.Booting;
            public int Second = 1;
            public int Step = 1;
            public string Message = "";
            public string How = UsbBoardSpec.AfterRestart;
            public IReadOnlyList<BoardDiff> Diffs = Array.Empty<BoardDiff>();
            public BoardTarget Target;
            public BoardTarget Again;
            public HistoryEntry Entry;
            public HistoryEntry Known;
            public bool Working;
            public bool Queued;
            /// <summary>Podłączona, gdy programator był na ekranie — w trybie taśmowym programuje się sama.</summary>
            public bool Auto;
            public DateTime RetryAt;
            public DateTime ReadyAt;
            public readonly Border Root = new Border
            {
                Background = InputBg,
                BorderBrush = InputLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        /// <summary>Płytka zaprogramowana w tej sesji (tabela i lista .csv).</summary>
        private sealed class HistoryEntry
        {
            public DateTime When;
            public BoardTarget Target;
            public string Port = "";
            public string Board = "";
            public uint Node;
            public string Result = "";
            public Brush Color;
            /// <summary>Zapis wysłany — płytka ma już tę nazwę.</summary>
            public bool Done;
            /// <summary>Nie wróciła po restarcie — gdy wróci, programator sam ją sprawdzi.</summary>
            public bool Unchecked;
        }

        // Kolory z MainWindow.xaml (te same co w kartach stron) i z projektu ekranu.
        private static readonly Brush PageBg = TacticalConfigPanel.BrushCardBg;
        private static readonly Brush CardBg = TacticalConfigPanel.BrushItemBg;
        private static readonly Brush InputBg = TacticalConfigPanel.BrushInputBg;
        private static readonly Brush InputLine = TacticalConfigPanel.BrushInputBorder;
        private static readonly Brush CardLine = TacticalConfigPanel.BrushTileBorder;
        private static readonly Brush Accent = TacticalConfigPanel.BrushAccent;
        private static readonly Brush ButtonAccent = TacticalConfigPanel.BrushButtonAccent;
        private static readonly Brush Muted = TacticalConfigPanel.BrushMutedText;
        private static readonly Brush DarkText = TacticalConfigPanel.BrushDarkFg;
        private static readonly Brush SwitchOff = TacticalConfigPanel.BrushSwitchOff;
        private static readonly Brush ChipOn = TacticalConfigPanel.CreateFrozenBrush(0x13, 0x30, 0x3A);
        private static readonly Brush OkBg = TacticalConfigPanel.CreateFrozenBrush(0x12, 0x30, 0x2C);
        private static readonly Brush WarnBg = TacticalConfigPanel.CreateFrozenBrush(0x3A, 0x2A, 0x0C);
        private static readonly Brush Warn = TacticalConfigPanel.CreateFrozenBrush(0xFA, 0xB0, 0x40);
        private static readonly Brush WarnLine = TacticalConfigPanel.CreateFrozenBrush(0x5A, 0x44, 0x19);
        private static readonly Brush Bad = TacticalConfigPanel.CreateFrozenBrush(0xFF, 0x8A, 0x80);
        private static readonly Brush BadLine = TacticalConfigPanel.CreateFrozenBrush(0x5A, 0x2A, 0x2A);
        private static readonly FontFamily Mono = new FontFamily("Consolas");
        private static readonly Thickness CardPadding = new Thickness(16, 14, 16, 14);

        private static Window _win;
        private static Border _view;
        private static Button _tabUsbBtn, _refBuilderBtn, _refMapBtn;
        private static UIElement _refOriginalContent, _refMapOverlay;
        private static DispatcherTimer _timer;
        private static bool _visible;
        private static readonly CancellationTokenSource Closing = new CancellationTokenSource();

        private static string _side = "";
        private static readonly Dictionary<string, string> Prefixes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, int> Numbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static bool _increment = true, _onlySideChannels = true, _tape = true, _logOpen, _filling;
        private static readonly List<BoardRow> Rows = new List<BoardRow>();
        private static readonly List<HistoryEntry> History = new List<HistoryEntry>();
        private static readonly List<string> LogLines = new List<string>();
        private static BoardRow _programming;
        private static List<string> _skipped = new List<string>();
        private static string _rowsSignature = "";
        /// <summary>Pierwszy przegląd portów po otwarciu programatora: płytki już podłączone czekają na przycisk.</summary>
        private static bool _baseline = true;

        private static TextBlock _badge, _channelValue, _keyBadgeText, _keyFingerprint, _keyWarning, _radioValue, _nextName, _nextShort;
        private static TextBlock _roleHint, _roleWarnText, _tapeText, _skippedText, _historyTitle, _historyFolder;
        private static Border _badgeBox, _keyBadge, _roleWarn, _tapeTrack, _tapeKnob;
        private static WrapPanel _chips;
        private static TextBox _prefixBox, _numberBox, _logBox;
        private static StackPanel _rowsPanel, _historyRows;
        private static Button _sideLink, _csvButton, _cliButton, _logToggle, _tapeSwitch;
        private static readonly List<(BoardRole Role, Button Button)> RoleButtons = new List<(BoardRole Role, Button Button)>();

        // ================================================================== wejście z reszty Buildera

        public static void AttachUsbTab(
            Window win,
            StackPanel tabsStack,
            Grid contentHostGrid,
            Button tabBuilderBtn,
            Button tabMapBtn,
            UIElement originalWindowContent,
            Border mapOverlay)
        {
            if (win == null || tabsStack == null || contentHostGrid == null) return;
            _win = win;
            _refBuilderBtn = tabBuilderBtn;
            _refMapBtn = tabMapBtn;
            _refOriginalContent = originalWindowContent;
            _refMapOverlay = mapOverlay;

            _view = BuildView();
            _view.Visibility = Visibility.Collapsed;
            contentHostGrid.Children.Add(_view);

            // Przycisk dawnego górnego paska: pasek boczny ukrywa go po napisie „Programator USB”.
            _tabUsbBtn = new Button
            {
                Content = "🔌 Masowy Programator USB (LoRa)",
                Height = 32,
                Padding = new Thickness(16, 0, 16, 0),
                Margin = new Thickness(10, 0, 0, 0),
                Background = TacticalConfigPanel.BrushItemBg,
                Foreground = TacticalConfigPanel.BrushAccent,
                BorderBrush = TacticalConfigPanel.BrushAccent,
                BorderThickness = new Thickness(1.5),
                FontWeight = FontWeights.Bold,
                FontSize = 12,
                Cursor = Cursors.Hand
            };
            _tabUsbBtn.Click += (s, e) => ShowUsbProvisionerTab(win);
            tabsStack.Children.Add(_tabUsbBtn);

            // Porty sprawdzam tylko wtedy, gdy programator jest na ekranie — nie zajmuję portów innym programom.
            _timer = new DispatcherTimer(DispatcherPriority.Background, win.Dispatcher) { Interval = TimeSpan.FromMilliseconds(600) };
            _timer.Tick += (s, e) => Guard(Tick);
            win.Closed += (s, e) =>
            {
                _timer?.Stop();
                Closing.Cancel();
            };
        }

        /// <summary>Przycisk „Programuj płytki USB tej strony” w karcie strony.</summary>
        public static void ShowUsbProvisionerForFaction(Window win, string factionName)
        {
            if (!string.IsNullOrWhiteSpace(factionName)) _side = factionName.Trim();
            if (win != null) BuilderCoreSidebarAndProjectEngine.SwitchActiveModule(win, BuilderActiveModule.UsbProgrammer);
            else ShowUsbProvisionerTab(_win);
        }

        public static void ShowUsbProvisionerTab(Window win)
        {
            if (_view == null) return;
            if (win != null) _win = win;
            if (_refOriginalContent != null) _refOriginalContent.Visibility = Visibility.Collapsed;
            if (_refMapOverlay != null) _refMapOverlay.Visibility = Visibility.Collapsed;
            _view.Visibility = Visibility.Visible;
            _visible = true;
            _baseline = true;

            if (_tabUsbBtn != null) { _tabUsbBtn.Background = TacticalConfigPanel.BrushButtonAccent; _tabUsbBtn.Foreground = TacticalConfigPanel.BrushDarkFg; }
            if (_refBuilderBtn != null) { _refBuilderBtn.Background = TacticalConfigPanel.BrushItemBg; _refBuilderBtn.Foreground = Brushes.White; }
            if (_refMapBtn != null) { _refMapBtn.Background = TacticalConfigPanel.BrushItemBg; _refMapBtn.Foreground = TacticalConfigPanel.BrushAccent; }

            Guard(RefreshAll);
            Guard(Tick);
            _timer?.Start();
        }

        public static void HideUsbTabOnly()
        {
            if (_view != null) _view.Visibility = Visibility.Collapsed;
            _visible = false;
            _timer?.Stop();
            if (_tabUsbBtn != null)
            {
                _tabUsbBtn.Background = TacticalConfigPanel.BrushItemBg;
                _tabUsbBtn.Foreground = TacticalConfigPanel.BrushAccent;
            }
        }

        // ================================================================== budowa ekranu

        private static Border BuildView()
        {
            var page = new Grid { Margin = new Thickness(24, 18, 24, 24) };
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.Children.Add(BuildHeader());

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 330, MaxWidth = 470 });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star), MinWidth = 420 });
            var left = Stack(12, BuildSideCard(), BuildNamesCard(), BuildRoleCard());
            var right = Stack(12, BuildBoardsCard(), BuildHistoryCard(), BuildLogCard());
            Grid.SetColumn(right, 2);
            body.Children.Add(left);
            body.Children.Add(right);
            Grid.SetRow(body, 1);
            page.Children.Add(body);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Content = page
            };
            return new Border { Background = PageBg, Child = scroll };
        }

        private static Grid BuildHeader()
        {
            var header = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            FrameworkElement icon = FthIcons.Image(FthIcons.Usb, 34) ?? Txt("🔌", 26, Accent, wrap: false);
            icon.Margin = new Thickness(0, 0, 14, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(icon);

            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titles.Children.Add(Txt("Programator płytek USB", 21, Brushes.White, FontWeights.Bold));
            var lead = Txt("Płytka Meshtastic podłączona kablem USB dostaje kanał, klucz i radio wybranej strony — te same, które dostają telefony z jej paczki.", 12.5, Muted);
            lead.Margin = new Thickness(0, 2, 0, 0);
            titles.Children.Add(lead);
            Grid.SetColumn(titles, 1);
            header.Children.Add(titles);

            _badge = Txt("", 12, Accent, FontWeights.SemiBold, wrap: false);
            _badgeBox = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 5, 12, 5),
                Background = OkBg,
                Child = _badge,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 0, 0)
            };
            Grid.SetColumn(_badgeBox, 2);
            header.Children.Add(_badgeBox);
            return header;
        }

        private static Border BuildSideCard()
        {
            _chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };

            var info = new Grid();
            info.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            info.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < 3; i++) info.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _channelValue = Txt("—", 12.5, Brushes.White, FontWeights.SemiBold);
            _keyBadgeText = Txt("", 11, Accent, FontWeights.SemiBold, wrap: false);
            _keyBadge = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 1, 8, 1), Child = _keyBadgeText, VerticalAlignment = VerticalAlignment.Center };
            _keyFingerprint = Txt("", 12.5, Brushes.White);
            _keyFingerprint.Margin = new Thickness(6, 0, 0, 0);
            _keyFingerprint.VerticalAlignment = VerticalAlignment.Center;
            var keyLine = new StackPanel { Orientation = Orientation.Horizontal };
            keyLine.Children.Add(_keyBadge);
            keyLine.Children.Add(_keyFingerprint);
            _radioValue = Txt("—", 12.5, Brushes.White);
            AddInfoRow(info, 0, "Kanał", _channelValue);
            AddInfoRow(info, 1, "Klucz", keyLine);
            AddInfoRow(info, 2, "Radio", _radioValue);
            var infoBox = new Border
            {
                Background = InputBg,
                BorderBrush = InputLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10),
                Child = info
            };

            _keyWarning = Txt("", 11.5, Warn);
            _keyWarning.Margin = new Thickness(0, 8, 0, 0);
            _keyWarning.Visibility = Visibility.Collapsed;
            _sideLink = LinkButton("zmień w karcie strony ›", () =>
            {
                if (_win != null && _side.Length > 0) TacticalConfigPanel.FocusFactionCard(_win, _side);
            });
            _sideLink.Margin = new Thickness(0, 8, 0, 0);
            _sideLink.HorizontalAlignment = HorizontalAlignment.Left;

            return Card(CardPadding, Heading("1. STRONA"), Lead("Kanał, klucz i radio pochodzą z karty strony w generatorze paczek."),
                        _chips, infoBox, _keyWarning, _sideLink);
        }

        private static void AddInfoRow(Grid grid, int row, string label, FrameworkElement value)
        {
            var name = Txt(label, 12.5, Muted, wrap: false);
            double top = row == 0 ? 0 : 7;
            name.Margin = new Thickness(0, top, 10, 0);
            value.Margin = new Thickness(0, top, 0, 0);
            Grid.SetRow(name, row);
            Grid.SetRow(value, row);
            Grid.SetColumn(value, 1);
            grid.Children.Add(name);
            grid.Children.Add(value);
        }

        private static Border BuildNamesCard()
        {
            _prefixBox = new TextBox
            {
                MaxLength = UsbBoardSpec.MaxPrefix,
                CharacterCasing = CharacterCasing.Upper,
                Height = 32,
                Padding = new Thickness(10, 0, 10, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 13
            };
            _numberBox = new TextBox
            {
                MaxLength = 3,
                Height = 32,
                Padding = new Thickness(10, 0, 10, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 13
            };
            AutomationProperties.SetName(_prefixBox, "Prefiks nazw płytek");
            AutomationProperties.SetName(_numberBox, "Numer następnej płytki");
            _prefixBox.TextChanged += (s, e) => Guard(OnPrefixChanged);
            _numberBox.TextChanged += (s, e) => Guard(OnNumberChanged);

            var fields = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var prefix = Field("Prefiks", _prefixBox);
            var number = Field("Numer następnej", _numberBox);
            Grid.SetColumn(number, 2);
            fields.Children.Add(prefix);
            fields.Children.Add(number);

            var nextLabel = Txt("Następna płytka", 11.5, Muted, wrap: false);
            nextLabel.Margin = new Thickness(0, 0, 12, 0);
            nextLabel.VerticalAlignment = VerticalAlignment.Center;
            _nextName = Txt("", 18, Brushes.White, FontWeights.Bold, wrap: false);
            _nextName.Margin = new Thickness(0, 0, 12, 0);
            _nextName.VerticalAlignment = VerticalAlignment.Center;
            _nextShort = Txt("", 12.5, Muted, wrap: false);
            _nextShort.VerticalAlignment = VerticalAlignment.Center;
            var next = new WrapPanel();
            next.Children.Add(nextLabel);
            next.Children.Add(_nextName);
            next.Children.Add(_nextShort);
            var nextBox = new Border
            {
                Background = InputBg,
                BorderBrush = InputLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 8, 12, 8),
                Child = next
            };

            var increment = Check("Po każdej płytce numer +1 (osobno dla każdej strony)", _increment, on => _increment = on);
            increment.Margin = new Thickness(0, 10, 0, 0);

            return Card(CardPadding, Heading("2. NAZWY PŁYTEK"),
                        Lead("Długą nazwę widać w ATAK i w aplikacji Meshtastic, krótką (4 znaki) na ekranie płytki."),
                        fields, nextBox, increment);
        }

        private static StackPanel Field(string label, TextBox box)
        {
            var panel = new StackPanel();
            var text = Txt(label, 11.5, Muted, wrap: false);
            text.Margin = new Thickness(0, 0, 0, 4);
            panel.Children.Add(text);
            panel.Children.Add(box);
            return panel;
        }

        private static Border BuildRoleCard()
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RoleButtons.Clear();
            for (int i = 0; i < UsbBoardSpec.Roles.Count; i++)
            {
                var role = UsbBoardSpec.Roles[i];
                var button = StyledButton("SecondaryButton");
                button.Content = new TextBlock { Text = role.Label, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
                button.MinHeight = 38;
                button.Padding = new Thickness(10, 6, 10, 6);
                button.FontSize = 12.5;
                button.FontWeight = FontWeights.SemiBold;
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.Margin = new Thickness(i % 2 == 0 ? 0 : 4, 0, i % 2 == 0 ? 4 : 0, i < 2 ? 8 : 0);
                Grid.SetColumn(button, i % 2);
                Grid.SetRow(button, i / 2);
                button.Click += (s, e) => Guard(() => PickRole(role));
                grid.Children.Add(button);
                RoleButtons.Add((role, button));
            }

            _roleHint = Txt("", 12, Muted);
            _roleHint.Margin = new Thickness(0, 10, 0, 0);
            _roleWarnText = Txt("", 12, Warn);
            _roleWarn = new Border
            {
                Background = WarnBg,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 10, 0, 0),
                Child = _roleWarnText,
                Visibility = Visibility.Collapsed
            };
            var only = Check("Na płytce zostaje tylko kanał strony — kanały z poprzednich gier są wyłączane", _onlySideChannels, on => _onlySideChannels = on);
            only.Margin = new Thickness(0, 12, 0, 0);

            return Card(CardPadding, Heading("3. ROLA PŁYTKI"), Lead("Jak płytka pracuje w sieci strony."), grid, _roleHint, _roleWarn, only);
        }

        private static Border BuildBoardsCard()
        {
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = Heading("PODŁĄCZONE PŁYTKI");
            title.VerticalAlignment = VerticalAlignment.Center;
            var label = Txt("Tryb taśmowy", 12.5, Brushes.White, FontWeights.SemiBold, wrap: false);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.Margin = new Thickness(10, 0, 10, 0);
            BuildSwitch();
            Grid.SetColumn(label, 1);
            Grid.SetColumn(_tapeSwitch, 2);
            head.Children.Add(title);
            head.Children.Add(label);
            head.Children.Add(_tapeSwitch);

            _tapeText = Txt(UsbBoardSpec.TapeText(_tape), 11.5, Muted);
            _tapeText.Margin = new Thickness(0, 6, 0, 12);
            _rowsPanel = new StackPanel();
            _skippedText = Txt("", 11.5, Muted);
            _skippedText.Margin = new Thickness(0, 2, 0, 0);
            return Card(CardPadding, head, _tapeText, _rowsPanel, _skippedText);
        }

        private static void BuildSwitch()
        {
            _tapeKnob = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center };
            _tapeTrack = new Border { Width = 44, Height = 24, CornerRadius = new CornerRadius(12), BorderBrush = CardLine, BorderThickness = new Thickness(1), Child = _tapeKnob };
            _tapeSwitch = new Button { Template = PlainTemplate(), Content = _tapeTrack, Padding = new Thickness(0), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            _tapeSwitch.Click += (s, e) => Guard(() =>
            {
                _tape = !_tape;
                PaintSwitch();
                _tapeText.Text = UsbBoardSpec.TapeText(_tape);
                Log("", _tape ? "tryb taśmowy włączony" : "tryb ręczny");
                RenderAllRows();
                StartNext();
            });
            PaintSwitch();
        }

        private static void PaintSwitch()
        {
            _tapeTrack.Background = _tape ? ButtonAccent : SwitchOff;
            _tapeKnob.Background = _tape ? DarkText : Muted;
            _tapeKnob.HorizontalAlignment = _tape ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            AutomationProperties.SetName(_tapeSwitch, "Tryb taśmowy — " + (_tape ? "włączony" : "wyłączony"));
        }

        private static Border BuildHistoryCard()
        {
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _historyTitle = Heading("ZAPROGRAMOWANE W TEJ SESJI · 0");
            _historyTitle.VerticalAlignment = VerticalAlignment.Center;
            _csvButton = RowButton("Zapisz listę (.csv)", InputBg, CardLine, Brushes.White, SaveSessionCsv);
            _cliButton = RowButton("Skrypt Meshtastic CLI", InputBg, CardLine, Brushes.White, SaveCliScript);
            _csvButton.Margin = new Thickness(8, 0, 0, 0);
            _cliButton.Margin = new Thickness(8, 0, 0, 0);
            _cliButton.ToolTip = "Skrypt .bat dla Meshtastic CLI z kanałem, kluczem, radiem i rolą wybranej strony — na komputer bez Buildera.";
            Grid.SetColumn(_csvButton, 1);
            Grid.SetColumn(_cliButton, 2);
            head.Children.Add(_historyTitle);
            head.Children.Add(_csvButton);
            head.Children.Add(_cliButton);

            _historyRows = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            _historyFolder = Txt("", 11.5, Muted);
            _historyFolder.Margin = new Thickness(0, 8, 0, 0);
            return Card(CardPadding, head, _historyRows, _historyFolder);
        }

        private static Border BuildLogCard()
        {
            _logToggle = new Button
            {
                Template = PlainTemplate(),
                Content = LogLabel(),
                Foreground = Brushes.White,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(0, 4, 0, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Cursor = Cursors.Hand
            };
            _logToggle.Click += (s, e) => Guard(ToggleLog);
            _logBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                FontFamily = Mono,
                FontSize = 11.5,
                Foreground = Muted,
                Background = InputBg,
                BorderBrush = InputLine,
                Padding = new Thickness(12, 10, 12, 10),
                MinHeight = 60,
                MaxHeight = 240,
                Margin = new Thickness(0, 8, 0, 4),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Visibility = Visibility.Collapsed
            };
            AutomationProperties.SetName(_logBox, "Log portu");
            return Card(new Thickness(16, 10, 16, 10), _logToggle, _logBox);
        }

        private static string LogLabel() => (_logOpen ? "▾" : "▸") + " Szczegóły połączenia (log portu)";

        private static void ToggleLog()
        {
            _logOpen = !_logOpen;
            _logToggle.Content = LogLabel();
            _logBox.Visibility = _logOpen ? Visibility.Visible : Visibility.Collapsed;
            if (_logOpen)
            {
                _logBox.Text = string.Join(Environment.NewLine, LogLines);
                _logBox.ScrollToEnd();
            }
        }

        // ================================================================== strona, nazwy, rola

        private static List<FactionProfileModel> Sides() =>
            (TacticalConfigPanel.GetInternalFactionsList() ?? new List<FactionProfileModel>()).Where(f => f != null).ToList();

        private static FactionProfileModel SideByName(string name) =>
            Sides().FirstOrDefault(f => string.Equals((f.Name ?? "").Trim(), (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

        private static FactionProfileModel CurrentSide() => SideByName(_side);

        /// <summary>Kanał, klucz i radio strony — te same dane co link kanału w jej paczce.</summary>
        private static SideRadio RadioOf(FactionProfileModel side) => side == null ? null :
            UsbBoardSpec.SideRadioOf(side.ChannelName ?? side.Name ?? "TAK", side.Psk, side.ChannelUrl, side.LoraRegion, side.LoraModemPreset, side.HopLimit);

        private static string PrefixOf(string side)
        {
            if (!Prefixes.TryGetValue(side ?? "", out var prefix))
            {
                prefix = UsbBoardSpec.CleanPrefix(side);
                if (prefix.Length == 0) prefix = "PLYTKA";
                Prefixes[side ?? ""] = prefix;
            }
            return prefix;
        }

        /// <summary>Numer następnej płytki strony; pierwszy raz — z listy płytek w jej folderze (ciąg dalszy z poprzednich sesji).</summary>
        private static int NumberOf(string side)
        {
            if (!Numbers.TryGetValue(side ?? "", out int number))
            {
                number = 1;
                try
                {
                    string path = CsvPath(side);
                    if (path != null && File.Exists(path))
                    {
                        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var reader = new StreamReader(stream, Encoding.UTF8);
                        number = UsbBoardSpec.NextNumberFromCsv(reader.ReadToEnd(), PrefixOf(side));
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
                {
                    Log("", "nie mogę odczytać listy płytek strony " + side + ": " + e.Message);
                }
                Numbers[side ?? ""] = number;
            }
            return number;
        }

        private static string CsvPath(string side)
        {
            if (_win == null || string.IsNullOrWhiteSpace(side)) return null;
            return Path.Combine(TacticalConfigPanel.GetFactionOutputDirectory(_win, side), UsbBoardSpec.CsvFileName);
        }

        private static string NextLong() => UsbBoardSpec.LongName(PrefixOf(_side), NumberOf(_side));

        private static string NextShort() => UsbBoardSpec.ShortName(PrefixOf(_side), NumberOf(_side));

        private static void RefreshAll()
        {
            var sides = Sides();
            if (sides.Count == 0) _side = "";
            else if (SideByName(_side) == null) _side = (sides[0].Name ?? "").Trim();
            RefreshChips(sides);
            RefreshSideInfo();
            RefreshNames();
            RefreshRoles();
            RefreshHistory();
            RenderAllRows();
            RefreshRowsPanel(true);
        }

        private static void SelectSide(string name)
        {
            _side = (name ?? "").Trim();
            RefreshAll();
            StartNext();
        }

        private static void RefreshChips(List<FactionProfileModel> sides)
        {
            _chips.Children.Clear();
            if (sides.Count == 0)
            {
                var none = Txt("Brak stron — dodaj stronę w generatorze paczek.", 12.5, Muted);
                none.Margin = new Thickness(0, 0, 0, 8);
                _chips.Children.Add(none);
                return;
            }
            foreach (var side in sides)
            {
                string name = (side.Name ?? "").Trim();
                bool on = string.Equals(name, _side, StringComparison.OrdinalIgnoreCase);
                var dot = new Border
                {
                    Width = 11,
                    Height = 11,
                    CornerRadius = new CornerRadius(6),
                    Background = TacticalConfigPanel.BrushFromHex(side.ColorHex, Color.FromRgb(38, 132, 255)),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(dot);
                content.Children.Add(Txt(name, 12.5, Brushes.White, FontWeights.SemiBold, wrap: false));
                var chip = StyledButton("SecondaryButton");
                chip.Content = content;
                chip.Height = 36;
                chip.Padding = new Thickness(14, 0, 14, 0);
                chip.Margin = new Thickness(0, 0, 8, 8);
                chip.Background = on ? ChipOn : InputBg;
                chip.BorderBrush = on ? Accent : InputLine;
                AutomationProperties.SetName(chip, "Strona " + name + (on ? " — wybrana" : ""));
                chip.Click += (s, e) => Guard(() => SelectSide(name));
                _chips.Children.Add(chip);
            }
        }

        private static void RefreshSideInfo()
        {
            var side = CurrentSide();
            var radio = RadioOf(side);
            _sideLink.IsEnabled = side != null;
            if (radio == null)
            {
                _channelValue.Text = "—";
                _radioValue.Text = "—";
                _keyBadge.Background = WarnBg;
                _keyBadgeText.Foreground = Warn;
                _keyBadgeText.Text = "brak strony";
                _keyFingerprint.Visibility = Visibility.Collapsed;
                _keyWarning.Text = "! Dodaj stronę w generatorze paczek — programator bierze z niej kanał, klucz i radio.";
                _keyWarning.Visibility = Visibility.Visible;
                _cliButton.IsEnabled = false;
                return;
            }

            string channel = radio.ChannelName.Length > 0 ? radio.ChannelName : "bez nazwy (nazwa z presetu)";
            if (radio.Channels.Count > 1) channel += " (+" + (radio.Channels.Count - 1).ToString(CultureInfo.InvariantCulture) + " z linku)";
            _channelValue.Text = channel;

            if (radio.Ok)
            {
                _keyBadge.Background = OkBg;
                _keyBadgeText.Foreground = Accent;
                _keyBadgeText.Text = "prywatny";
                _keyFingerprint.Inlines.Clear();
                _keyFingerprint.Inlines.Add(new Run("odcisk "));
                _keyFingerprint.Inlines.Add(new Run(radio.KeyFingerprint) { FontWeight = FontWeights.Bold });
                _keyFingerprint.Visibility = Visibility.Visible;
            }
            else
            {
                _keyBadge.Background = WarnBg;
                _keyBadgeText.Foreground = Warn;
                _keyBadgeText.Text = radio.KeyMissing ? "brak klucza" : "do poprawy";
                _keyFingerprint.Visibility = Visibility.Collapsed;
            }

            _radioValue.Text = radio.Preset == null
                ? UsbBoardSpec.RegionText(radio.Region) + " · własne radio z linku · " + UsbBoardSpec.HopsText(radio.HopLimit)
                : FactionCardSpec.RadioSummary(LoraRegionSpec.NameOf(radio.Region), UsbBoardSpec.PresetName(radio.Preset.Value), radio.HopLimit, false);
            _keyWarning.Text = radio.Problem == null ? "" : "! " + radio.Problem;
            _keyWarning.Visibility = radio.Problem == null ? Visibility.Collapsed : Visibility.Visible;
            _cliButton.IsEnabled = radio.Ok;
        }

        private static void RefreshNames()
        {
            _filling = true;
            try
            {
                string prefix = PrefixOf(_side);
                if (_prefixBox.Text != prefix) _prefixBox.Text = prefix;
                int number = NumberOf(_side);
                if (UsbBoardSpec.ParseNumber(_numberBox.Text) != number) _numberBox.Text = UsbBoardSpec.NumberText(number);
            }
            finally
            {
                _filling = false;
            }
            UpdateNextPreview();
        }

        private static void UpdateNextPreview()
        {
            _nextName.Text = NextLong();
            _nextShort.Inlines.Clear();
            _nextShort.Inlines.Add(new Run("krótka "));
            _nextShort.Inlines.Add(new Run(NextShort()) { FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        }

        private static void OnPrefixChanged()
        {
            if (_filling) return;
            string clean = UsbBoardSpec.PrefixInput(_prefixBox.Text);
            if (clean != _prefixBox.Text)
            {
                _filling = true;
                try
                {
                    int caret = _prefixBox.CaretIndex;
                    _prefixBox.Text = clean;
                    _prefixBox.CaretIndex = Math.Min(caret, clean.Length);
                }
                finally
                {
                    _filling = false;
                }
            }
            Prefixes[_side] = clean;
            UpdateNextPreview();
            RenderAllRows();
        }

        private static void OnNumberChanged()
        {
            if (_filling) return;
            string digits = new string((_numberBox.Text ?? "").Where(c => c >= '0' && c <= '9').ToArray());
            if (digits.Length > 3) digits = digits.Substring(0, 3);
            if (digits != _numberBox.Text)
            {
                _filling = true;
                try
                {
                    _numberBox.Text = digits;
                    _numberBox.CaretIndex = digits.Length;
                }
                finally
                {
                    _filling = false;
                }
            }
            int? number = UsbBoardSpec.ParseNumber(digits);
            if (number == null) return;
            Numbers[_side] = number.Value;
            UpdateNextPreview();
            RenderAllRows();
        }

        private static void PickRole(BoardRole role)
        {
            var side = CurrentSide();
            if (side == null) return;
            if (!string.Equals(side.DeviceRole, role.Key, StringComparison.Ordinal))
            {
                // Rola jest zapisana w karcie strony (projekt) — następnym razem ta sama.
                side.DeviceRole = role.Key;
                TacticalConfigPanel.MarkDirty();
                Log("", "strona " + _side + ": " + role.Text);
            }
            RefreshRoles();
        }

        private static void RefreshRoles()
        {
            var role = UsbBoardSpec.RoleFor(CurrentSide()?.DeviceRole);
            foreach (var (r, button) in RoleButtons)
            {
                bool on = r.Key == role.Key;
                button.Background = on ? ButtonAccent : InputBg;
                button.Foreground = on ? DarkText : Brushes.White;
                button.BorderBrush = on ? Accent : InputLine;
                AutomationProperties.SetName(button, r.Label + (on ? " — wybrana" : ""));
            }
            _roleHint.Text = role.Hint;
            _roleHint.Visibility = role.Warn ? Visibility.Collapsed : Visibility.Visible;
            _roleWarnText.Text = "! " + role.Hint;
            _roleWarn.Visibility = role.Warn ? Visibility.Visible : Visibility.Collapsed;
        }

        // ================================================================== porty i płytki

        private static void Tick()
        {
            if (!_visible || _view == null) return;
            var skipped = new List<string>();
            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in UsbSerialLink.Ports())
            {
                var (chip, skip) = UsbBoardSpec.ClassifyPort(entry.Device);
                if (skip)
                {
                    skipped.Add(entry.Port);
                    continue;
                }
                present.Add(entry.Port);
                var row = Rows.FirstOrDefault(r => string.Equals(r.Port, entry.Port, StringComparison.OrdinalIgnoreCase));
                if (row == null)
                {
                    // Płytka podłączona przed otwarciem programatora (np. czyjś węzeł na ładowaniu) nie jest
                    // programowana sama — tryb taśmowy dotyczy płytek podłączanych przy otwartym programatorze.
                    row = new BoardRow { Port = entry.Port, Chip = chip, Auto = !_baseline };
                    Rows.Add(row);
                    Log(entry.Port, "nowy port (" + entry.Device + ")" + (_baseline ? " — był podłączony przed otwarciem programatora, czeka na przycisk" : ""));
                    StartProbe(row, false);
                }
                else if (row.State == RowState.Busy && !row.Working && DateTime.UtcNow >= row.RetryAt)
                {
                    StartProbe(row, true);
                }
            }
            foreach (var row in Rows.Where(r => !present.Contains(r.Port) && !r.Working).ToList())
            {
                Rows.Remove(row);
                if (_programming == row) _programming = null;
                Log(row.Port, "płytka odłączona");
            }
            var sorted = Rows.OrderBy(r => UsbSerialLink.PortNumber(r.Port)).ThenBy(r => r.Port, StringComparer.OrdinalIgnoreCase).ToList();
            Rows.Clear();
            Rows.AddRange(sorted);
            _skipped = skipped;
            _baseline = false;
            StartNext();
            RefreshRowsPanel(false);
        }

        /// <summary>Następna płytka do programowania: kliknięta (kolejka) albo — w trybie taśmowym — każda gotowa.</summary>
        private static void StartNext()
        {
            if (!_visible || _programming != null) return;
            var candidates = Rows.Where(r => !r.Working && (r.Queued || (_tape && r.Auto && r.State == RowState.Ready)))
                                 .OrderBy(r => r.Queued ? 0 : 1)
                                 .ThenBy(r => r.ReadyAt)
                                 .ToList();
            foreach (var next in candidates)
            {
                // Płytka, której strona nie ma jeszcze klucza, czeka — kolejka idzie dalej.
                var radio = RadioOf(next.Queued && next.Again != null ? SideByName(next.Again.Side) ?? CurrentSide() : CurrentSide());
                if (radio == null || !radio.Ok) continue;
                StartProgram(next, next.Queued ? next.Again : null);
                return;
            }
        }

        /// <summary>Port wciąż jest na liście Windows (HARDWARE\DEVICEMAP\SERIALCOMM).</summary>
        private static bool Listed(string port) =>
            UsbSerialLink.Ports().Any(p => string.Equals(p.Port, port, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Port zniknął w trakcie pracy: wiersz znika. Gdy Windows wciąż go pokazuje, a nie da się go otworzyć, wiersz
        /// zostaje z błędem — inaczej programator co chwilę dodawałby go od nowa.
        /// </summary>
        private static void PortGone(BoardRow row, WorkResult result)
        {
            if (!Listed(row.Port))
            {
                Rows.Remove(row);
                if (_programming == row) _programming = null;
                return;
            }
            row.State = RowState.Failed;
            row.Message = result.Error != 0
                ? UsbBoardSpec.OpenErrorText(result.Error)
                : "✗ Połączenie z płytką się urwało" + (result.Message.Length > 0 ? " (" + result.Message + ")" : "") + ". Odłącz ją i podłącz jeszcze raz.";
        }

        private static void RequestProgram(BoardRow row, BoardTarget again)
        {
            if (row.Working) return;
            if (_programming != null && _programming != row)
            {
                row.Queued = true;
                row.Again = again;
                RenderRow(row);
                return;
            }
            StartProgram(row, again);
        }

        private static async void StartProbe(BoardRow row, bool quiet)
        {
            if (row.Working) return;
            row.Working = true;
            row.Queued = false;
            if (!quiet)
            {
                row.State = RowState.Booting;
                row.Second = 1;
                RenderRow(row);
            }
            var progress = new Progress<int>(second => Guard(() =>
            {
                if (row.State != RowState.Booting && row.State != RowState.Busy) return;
                row.State = RowState.Booting;
                row.Second = second;
                RenderRow(row);
            }));
            string port = row.Port;
            WorkResult result;
            try
            {
                result = await Task.Run(() => UsbBoardWorker.Probe(port, progress, message => Log(port, message), Closing.Token));
            }
            catch (Exception e)
            {
                result = new WorkResult { Outcome = WorkOutcome.Failed, Message = e.Message };
            }
            row.Working = false;
            Guard(() => ApplyProbe(row, result));
        }

        private static void ApplyProbe(BoardRow row, WorkResult result)
        {
            RowState before = row.State;
            switch (result.Outcome)
            {
                case WorkOutcome.Ready:
                    row.Board = result.Before;
                    row.ReadyAt = DateTime.UtcNow;
                    var known = History.FirstOrDefault(h => h.Done && h.Node != 0 && h.Node == row.Board.NodeNum);
                    if (known != null && known.Unchecked)
                    {
                        // Wróciła płytka, która nie zdążyła po restarcie — sprawdzam ją od razu.
                        row.Target = known.Target;
                        row.Entry = known;
                        StartCheck(row);
                        return;
                    }
                    row.Known = known;
                    row.State = known != null ? RowState.SameBoard : RowState.Ready;
                    break;
                case WorkOutcome.NoResponse:
                    row.State = RowState.NoResponse;
                    break;
                case WorkOutcome.Busy:
                    if (before != RowState.Busy) Log(row.Port, "port zajęty przez inny program — sprawdzam co kilka sekund");
                    row.State = RowState.Busy;
                    row.RetryAt = DateTime.UtcNow.AddSeconds(4);
                    break;
                case WorkOutcome.Gone:
                    PortGone(row, result);
                    if (!Rows.Contains(row))
                    {
                        RefreshRowsPanel(false);
                        return;
                    }
                    break;
                case WorkOutcome.OpenFailed:
                    row.State = RowState.Failed;
                    row.Message = UsbBoardSpec.OpenErrorText(result.Error);
                    Log(row.Port, "nie mogę otworzyć portu (kod Windows " + result.Error.ToString(CultureInfo.InvariantCulture) + ")");
                    break;
                default:
                    row.State = RowState.Failed;
                    row.Message = "✗ " + result.Message;
                    break;
            }
            RenderRow(row);
            RefreshRowsPanel(false);
            StartNext();
        }

        private static async void StartProgram(BoardRow row, BoardTarget again)
        {
            if (row.Working) return;
            var side = again != null ? SideByName(again.Side) ?? CurrentSide() : CurrentSide();
            var radio = RadioOf(side);
            if (side == null || radio == null || !radio.Ok)
            {
                row.Queued = false;
                RenderRow(row);
                return;
            }

            string sideName = (side.Name ?? "").Trim();
            int number = NumberOf(sideName);
            string longName = again?.LongName ?? UsbBoardSpec.LongName(PrefixOf(sideName), number);
            string shortName = again?.ShortName ?? UsbBoardSpec.ShortName(PrefixOf(sideName), number);
            var target = UsbBoardSpec.Target(sideName, longName, shortName, radio, UsbBoardSpec.RoleFor(side.DeviceRole), _onlySideChannels);
            var previous = row.Target;

            row.Working = true;
            row.Queued = false;
            row.Again = null;
            row.Known = null;
            row.State = RowState.Programming;
            row.Step = 1;
            row.Target = target;
            _programming = row;
            var entry = new HistoryEntry
            {
                When = DateTime.Now,
                Target = target,
                Port = row.Port,
                Board = BoardLine(row),
                Node = row.Board?.NodeNum ?? 0,
                Result = "programuję…",
                Color = Muted
            };
            History.Insert(0, entry);
            row.Entry = entry;
            Log(row.Port, "programuję jako " + longName + " / " + shortName + " (strona " + sideName + ", " + target.Role.Text + ")");
            RefreshHistory();
            RenderAllRows();

            bool fresh = again == null;
            var progress = new Progress<int>(step => Guard(() => OnStep(row, entry, step, fresh, sideName, number)));
            string port = row.Port;
            WorkResult result;
            try
            {
                result = await Task.Run(() => UsbBoardWorker.Program(port, target, progress, message => Log(port, message), Closing.Token));
            }
            catch (Exception e)
            {
                result = new WorkResult { Outcome = WorkOutcome.Failed, Step = row.Step, Message = e.Message };
            }
            row.Working = false;
            Guard(() => ApplyProgram(row, entry, result, previous));
        }

        private static void OnStep(BoardRow row, HistoryEntry entry, int step, bool fresh, string side, int number)
        {
            if (step <= UsbBoardSpec.Steps)
            {
                row.Step = step;
                RenderRow(row);
                return;
            }
            // Zapis wysłany: płytka ma już nazwę, numer idzie dalej, a następna płytka może zaczynać.
            row.State = RowState.Restarting;
            entry.Done = true;
            entry.Result = "restart…";
            if (fresh && _increment && NumberOf(side) == number) Numbers[side] = Math.Min(number + 1, 999);
            if (_programming == row) _programming = null;
            RefreshNames();
            RefreshHistory();
            RenderAllRows();
            StartNext();
        }

        private static void ApplyProgram(BoardRow row, HistoryEntry entry, WorkResult result, BoardTarget previous)
        {
            if (_programming == row) _programming = null;
            if (result.Before != null) entry.Node = result.Before.NodeNum;
            if (result.After != null) row.Board = result.After;
            else if (result.Before != null) row.Board = result.Before;

            switch (result.Outcome)
            {
                case WorkOutcome.Verified:
                    entry.Done = true;
                    row.State = RowState.Verified;
                    row.How = result.How;
                    Finish(entry, UsbBoardSpec.VerifiedTable, Accent);
                    Sound(true);
                    break;
                case WorkOutcome.Different:
                    entry.Done = true;
                    row.State = RowState.Different;
                    row.Diffs = result.Diffs;
                    Finish(entry, UsbBoardSpec.DifferentTable(result.Diffs), Warn);
                    Sound(false);
                    break;
                case WorkOutcome.NotBack:
                    entry.Done = true;
                    entry.Unchecked = true;
                    row.State = RowState.NotBack;
                    Finish(entry, UsbBoardSpec.NotBackTable, Warn);
                    Sound(false);
                    break;
                case WorkOutcome.Failed when result.Step >= 2:
                    row.State = RowState.Failed;
                    row.Message = UsbBoardSpec.FailedText(result.Step, result.Message);
                    Finish(entry, UsbBoardSpec.FailedTable(result.Step), Bad);
                    Sound(false);
                    break;
                default:
                    // Krok 1: nic nie zapisano — płytka nie odpowiada, port jest zajęty albo zniknął.
                    History.Remove(entry);
                    row.Entry = null;
                    row.Target = previous;
                    if (result.Outcome == WorkOutcome.Busy)
                    {
                        Log(row.Port, "port zajęty przez inny program — sprawdzam co kilka sekund");
                        row.State = RowState.Busy;
                        row.RetryAt = DateTime.UtcNow.AddSeconds(4);
                    }
                    else if (result.Outcome == WorkOutcome.Gone)
                    {
                        PortGone(row, result);
                    }
                    else if (result.Outcome == WorkOutcome.OpenFailed)
                    {
                        row.State = RowState.Failed;
                        row.Message = UsbBoardSpec.OpenErrorText(result.Error);
                    }
                    else if (result.Outcome == WorkOutcome.NoResponse)
                    {
                        row.State = RowState.NoResponse;
                    }
                    else
                    {
                        row.State = RowState.Failed;
                        row.Message = "✗ " + result.Message;
                    }
                    break;
            }
            RefreshHistory();
            RenderAllRows();
            RefreshRowsPanel(false);
            StartNext();
        }

        private static async void StartCheck(BoardRow row)
        {
            if (row.Working || row.Target == null) return;
            row.Working = true;
            row.State = RowState.Checking;
            RenderRow(row);
            var target = row.Target;
            string port = row.Port;
            WorkResult result;
            try
            {
                result = await Task.Run(() => UsbBoardWorker.Check(port, target, message => Log(port, message), Closing.Token));
            }
            catch (Exception e)
            {
                result = new WorkResult { Outcome = WorkOutcome.Failed, Message = e.Message };
            }
            row.Working = false;
            Guard(() => ApplyCheck(row, result));
        }

        private static void ApplyCheck(BoardRow row, WorkResult result)
        {
            if (result.Before != null) row.Board = result.Before;
            var entry = row.Entry;
            switch (result.Outcome)
            {
                case WorkOutcome.Verified:
                    row.State = RowState.Verified;
                    row.How = result.How;
                    if (entry != null)
                    {
                        entry.Unchecked = false;
                        Finish(entry, UsbBoardSpec.VerifiedTable, Accent);
                    }
                    Sound(true);
                    break;
                case WorkOutcome.Different:
                    row.State = RowState.Different;
                    row.Diffs = result.Diffs;
                    if (entry != null)
                    {
                        entry.Unchecked = false;
                        Finish(entry, UsbBoardSpec.DifferentTable(result.Diffs), Warn);
                    }
                    Sound(false);
                    break;
                case WorkOutcome.NoResponse:
                    row.State = RowState.NoResponse;
                    break;
                case WorkOutcome.Busy:
                    row.State = RowState.Busy;
                    row.RetryAt = DateTime.UtcNow.AddSeconds(4);
                    break;
                case WorkOutcome.Gone:
                    PortGone(row, result);
                    break;
                case WorkOutcome.OpenFailed:
                    row.State = RowState.Failed;
                    row.Message = UsbBoardSpec.OpenErrorText(result.Error);
                    break;
                default:
                    row.State = RowState.Failed;
                    row.Message = "✗ " + result.Message;
                    break;
            }
            RefreshHistory();
            RenderAllRows();
            RefreshRowsPanel(false);
        }

        private static void Finish(HistoryEntry entry, string result, Brush color)
        {
            entry.Result = result;
            entry.Color = color;
            AppendCsv(entry);
        }

        private static void Sound(bool ok)
        {
            try
            {
                if (ok) SystemSounds.Asterisk.Play();
                else SystemSounds.Exclamation.Play();
            }
            catch (InvalidOperationException) { }
        }

        // ================================================================== wiersze płytek

        private static void RenderAllRows()
        {
            foreach (var row in Rows) RenderRow(row);
        }

        private static void RefreshRowsPanel(bool force)
        {
            if (_rowsPanel == null) return;
            string signature = string.Join("|", Rows.Select(r => r.Port));
            if (force || signature != _rowsSignature)
            {
                _rowsSignature = signature;
                _rowsPanel.Children.Clear();
                if (Rows.Count == 0)
                {
                    _rowsPanel.Children.Add(new Border
                    {
                        Background = InputBg,
                        BorderBrush = InputLine,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(12, 12, 12, 12),
                        Margin = new Thickness(0, 0, 0, 8),
                        Child = Txt("Podłącz płytkę kablem USB — pojawi się tutaj sama, a programator od razu zapyta ją o ustawienia.", 12.5, Muted)
                    });
                }
                foreach (var row in Rows) _rowsPanel.Children.Add(row.Root);
            }
            _badge.Text = UsbBoardSpec.BoardsBadge(Rows.Count);
            _badgeBox.Background = Rows.Count > 0 ? OkBg : InputBg;
            _badge.Foreground = Rows.Count > 0 ? Accent : Muted;
            _skippedText.Text = UsbBoardSpec.SkippedText(_skipped);
        }

        private static string BoardLine(BoardRow row) =>
            row.Board != null ? UsbBoardSpec.BoardText(row.Board.Hardware, row.Chip) : (row.Chip == "USB" ? "USB" : "USB · " + row.Chip);

        private static void RenderRow(BoardRow row)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var port = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            port.Children.Add(Txt(row.Port, 13, Brushes.White, FontWeights.Bold, wrap: false));
            port.Children.Add(Txt(BoardLine(row), 11.5, Muted, wrap: false));
            grid.Children.Add(port);

            var node = Txt(row.Board != null && row.Board.NodeNum != 0 ? row.Board.NodeHex : "—", 12, Muted, wrap: false);
            node.FontFamily = Mono;
            node.VerticalAlignment = VerticalAlignment.Center;
            node.Margin = new Thickness(0, 0, 14, 0);
            Grid.SetColumn(node, 1);
            grid.Children.Add(node);

            FrameworkElement main;
            FrameworkElement right = null;
            Brush line = InputLine;
            var current = RadioOf(CurrentSide());
            bool currentOk = current != null && current.Ok;

            if (row.Queued && !row.Working && _programming != null && _programming != row)
            {
                main = Txt(UsbBoardSpec.WaitingText(_programming.Port), 12.5, Brushes.White);
            }
            else switch (row.State)
            {
                case RowState.Booting:
                    main = Txt(UsbBoardSpec.BootingText(row.Second, _tape && row.Auto && _programming != null && _programming != row ? _programming.Port : null), 12.5, Muted);
                    break;
                case RowState.Ready:
                    if (_tape && row.Auto && currentOk && _programming != null && _programming != row)
                    {
                        main = Txt(UsbBoardSpec.WaitingText(_programming.Port), 12.5, Brushes.White);
                        break;
                    }
                    main = Txt(UsbBoardSpec.ReadyText(row.Board), 12.5, Brushes.White);
                    if (!_tape || !row.Auto || !currentOk) right = NewBoardButton(row, "Zaprogramuj jako " + NextLong(), true, current);
                    break;
                case RowState.Programming:
                {
                    var text = new TextBlock { FontSize = 12.5, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
                    text.Inlines.Add(new Run(UsbBoardSpec.StepText(row.Step)));
                    text.Inlines.Add(new Run(UsbBoardSpec.StepDetail(row.Step)) { Foreground = Muted });
                    var stack = new StackPanel();
                    stack.Children.Add(text);
                    stack.Children.Add(StepBar(row));
                    main = stack;
                    right = Txt(row.Target?.LongName ?? "", 12, Muted, wrap: false);
                    break;
                }
                case RowState.Restarting:
                    main = Txt(UsbBoardSpec.RestartText, 12.5, Muted);
                    right = Txt(row.Target?.LongName ?? "", 12, Muted, wrap: false);
                    break;
                case RowState.Checking:
                    main = Txt("Odczytuję ustawienia płytki i porównuję je ze stroną…", 12.5, Muted);
                    break;
                case RowState.Verified:
                    main = Txt(UsbBoardSpec.VerifiedText(row.Target, row.How), 12.5, Accent);
                    right = RowButton("Sprawdź ponownie", CardBg, CardLine, Brushes.White, () => StartCheck(row));
                    break;
                case RowState.Different:
                    main = Txt(UsbBoardSpec.DifferentText(row.Target.LongName, row.Diffs, UsbBoardSpec.CheckedFields(row.Target)), 12.5, Warn);
                    line = WarnLine;
                    right = AgainButton(row, Warn, Warn);
                    break;
                case RowState.SameBoard:
                    main = Txt(UsbBoardSpec.SameBoardText(row.Known.Target.LongName, row.Known.When.ToString("HH:mm", CultureInfo.InvariantCulture), _tape), 12.5, Brushes.White);
                    right = NewBoardButton(row, "Zaprogramuj mimo to", false, current);
                    break;
                case RowState.NoResponse:
                    main = Txt(UsbBoardSpec.NoResponseText, 12.5, Bad);
                    line = BadLine;
                    right = RowButton("Spróbuj ponownie", CardBg, CardLine, Brushes.White, () => StartProbe(row, false));
                    break;
                case RowState.Busy:
                    main = Txt(UsbBoardSpec.BusyText, 12.5, Bad);
                    line = BadLine;
                    break;
                case RowState.NotBack:
                    main = Txt(UsbBoardSpec.NotBackText(row.Target.LongName), 12.5, Warn);
                    line = WarnLine;
                    right = RowButton("Sprawdź ponownie", CardBg, CardLine, Brushes.White, () => StartCheck(row));
                    break;
                default:
                    main = Txt(row.Message, 12.5, Bad);
                    line = BadLine;
                    right = row.Target != null
                        ? AgainButton(row, Brushes.White, CardLine)
                        : RowButton("Spróbuj ponownie", CardBg, CardLine, Brushes.White, () => StartProbe(row, false));
                    break;
            }

            main.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(main, 2);
            grid.Children.Add(main);
            if (right != null)
            {
                right.Margin = new Thickness(14, 0, 0, 0);
                right.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(right, 3);
                grid.Children.Add(right);
            }
            row.Root.BorderBrush = line;
            row.Root.Child = grid;
            AutomationProperties.SetName(row.Root, row.Port);
        }

        /// <summary>„Zaprogramuj jako …”, „Zaprogramuj mimo to” — następna nazwa wybranej strony.</summary>
        private static Button NewBoardButton(BoardRow row, string text, bool primary, SideRadio current)
        {
            var button = primary
                ? PrimaryRowButton(text, () => RequestProgram(row, null))
                : RowButton(text, CardBg, CardLine, Brushes.White, () => RequestProgram(row, null));
            if (current == null || !current.Ok)
            {
                button.IsEnabled = false;
                button.ToolTip = current?.Problem ?? "Najpierw dodaj stronę w generatorze paczek.";
                ToolTipService.SetShowOnDisabled(button, true);
            }
            return button;
        }

        /// <summary>„Zaprogramuj ponownie” — ta sama nazwa, aktualne ustawienia strony tej płytki.</summary>
        private static Button AgainButton(BoardRow row, Brush foreground, Brush border)
        {
            var radio = RadioOf(SideByName(row.Target?.Side) ?? CurrentSide());
            var button = RowButton("Zaprogramuj ponownie", CardBg, border, foreground, () => RequestProgram(row, row.Target));
            if (radio == null || !radio.Ok)
            {
                button.IsEnabled = false;
                button.ToolTip = radio?.Problem ?? "Najpierw dodaj stronę w generatorze paczek.";
                ToolTipService.SetShowOnDisabled(button, true);
            }
            return button;
        }

        private static Border StepBar(BoardRow row)
        {
            int step = Math.Clamp(row.Step, 1, UsbBoardSpec.Steps);
            var bar = new Grid();
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(step, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(UsbBoardSpec.Steps - step, GridUnitType.Star) });
            bar.Children.Add(new Border { Height = 5, CornerRadius = new CornerRadius(3), Background = Accent });
            var track = new Border { Height = 5, CornerRadius = new CornerRadius(3), Background = CardLine, Margin = new Thickness(0, 6, 0, 0), Child = bar };
            AutomationProperties.SetName(track, "Postęp programowania " + row.Port + ": krok " + step.ToString(CultureInfo.InvariantCulture) +
                                                " z " + UsbBoardSpec.Steps.ToString(CultureInfo.InvariantCulture));
            return track;
        }

        // ================================================================== zaprogramowane w tej sesji

        private static string NodeHex(uint node) => node == 0 ? "—" : "!" + node.ToString("x8", CultureInfo.InvariantCulture);

        private static void RefreshHistory()
        {
            _historyTitle.Text = "ZAPROGRAMOWANE W TEJ SESJI · " + History.Count.ToString(CultureInfo.InvariantCulture);
            _historyRows.Children.Clear();
            _historyRows.Children.Add(HistoryLine(null));
            if (History.Count == 0)
            {
                var empty = Txt("Jeszcze żadna — płytka pojawi się tu, gdy ją zaprogramujesz.", 12.5, Muted);
                empty.Margin = new Thickness(8, 7, 8, 7);
                _historyRows.Children.Add(new Border { BorderBrush = CardLine, BorderThickness = new Thickness(0, 1, 0, 0), Child = empty });
            }
            foreach (var entry in History) _historyRows.Children.Add(HistoryLine(entry));
            _csvButton.IsEnabled = History.Count > 0;

            string folder = _side.Length > 0 ? TacticalConfigPanel.SanitizeFileName(_side).ToUpperInvariant() : "STRONA";
            _historyFolder.Text = "Lista zapisuje się sama w folderze strony: out\\" + folder + "\\" + UsbBoardSpec.CsvFileName + ".";
            string path = null;
            try { path = CsvPath(_side); }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is NotSupportedException) { }
            _historyFolder.ToolTip = path;
        }

        private static FrameworkElement HistoryLine(HistoryEntry entry)
        {
            var grid = new Grid();
            foreach (var width in new[]
            {
                new GridLength(56), new GridLength(1, GridUnitType.Star), new GridLength(1.3, GridUnitType.Star),
                new GridLength(60), new GridLength(96), new GridLength(2.2, GridUnitType.Star)
            })
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });

            string[] cells = entry == null
                ? new[] { "Godz.", "Strona", "Nazwa", "Krótka", "Węzeł", "Wynik" }
                : new[]
                {
                    entry.When.ToString("HH:mm", CultureInfo.InvariantCulture), entry.Target.Side, entry.Target.LongName,
                    entry.Target.ShortName, NodeHex(entry.Node), entry.Result
                };
            for (int i = 0; i < cells.Length; i++)
            {
                TextBlock cell;
                if (entry == null)
                {
                    cell = Txt(cells[i], 11.5, Muted, FontWeights.SemiBold, wrap: false);
                    cell.Margin = new Thickness(8, 6, 8, 6);
                }
                else
                {
                    cell = Txt(cells[i], 12.5, i == 5 ? entry.Color ?? Muted : Brushes.White, i == 2 ? FontWeights.SemiBold : (FontWeight?)null, wrap: i == 5);
                    if (i == 4) cell.FontFamily = Mono;
                    cell.Margin = new Thickness(8, 7, 8, 7);
                }
                Grid.SetColumn(cell, i);
                grid.Children.Add(cell);
            }
            if (entry == null) return grid;
            return new Border { BorderBrush = CardLine, BorderThickness = new Thickness(0, 1, 0, 0), Child = grid };
        }

        /// <summary>Wynik płytki dopisany do out\STRONA\plytki-usb.csv (lista z poprzednich sesji zostaje).</summary>
        private static void AppendCsv(HistoryEntry entry)
        {
            string path = null;
            try
            {
                path = CsvPath(entry.Target.Side);
                if (path == null) return;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                bool exists = File.Exists(path);
                using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
                using var writer = new StreamWriter(stream, new UTF8Encoding(!exists));
                if (!exists) writer.Write(UsbBoardSpec.CsvHeader + "\r\n");
                writer.Write(UsbBoardSpec.CsvLine(entry.When, entry.Target, NodeHex(entry.Node), entry.Port, entry.Board, entry.Result) + "\r\n");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                Log("", "nie mogę dopisać płytki do " + (path ?? UsbBoardSpec.CsvFileName) + " (" + e.Message + ") — zapisz listę przyciskiem „Zapisz listę (.csv)”");
            }
        }

        private static void SaveSessionCsv()
        {
            if (History.Count == 0) return;
            var dialog = new SaveFileDialog
            {
                Title = "Zapisz listę płytek",
                Filter = "Lista płytek (*.csv)|*.csv",
                FileName = "plytki-usb-" + DateTime.Now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture) + ".csv",
                AddExtension = true
            };
            if (dialog.ShowDialog(_win) != true) return;
            var sb = new StringBuilder(UsbBoardSpec.CsvHeader + "\r\n");
            for (int i = History.Count - 1; i >= 0; i--)
            {
                var e = History[i];
                sb.Append(UsbBoardSpec.CsvLine(e.When, e.Target, NodeHex(e.Node), e.Port, e.Board, e.Result)).Append("\r\n");
            }
            try
            {
                File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
                Log("", "lista płytek zapisana: " + dialog.FileName);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                MessageBox.Show(_win, "Nie udało się zapisać listy płytek: " + e.Message, "Programator płytek USB", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private static void SaveCliScript()
        {
            var side = CurrentSide();
            var radio = RadioOf(side);
            if (side == null || radio == null || !radio.Ok) return;
            var target = UsbBoardSpec.Target((side.Name ?? "").Trim(), NextLong(), NextShort(), radio, UsbBoardSpec.RoleFor(side.DeviceRole), _onlySideChannels);
            var dialog = new SaveFileDialog
            {
                Title = "Zapisz skrypt Meshtastic CLI",
                Filter = "Skrypt Windows (*.bat)|*.bat",
                FileName = "plytka-" + TacticalConfigPanel.SanitizeFileName(side.Name ?? "strona").ToLowerInvariant() + ".bat",
                AddExtension = true
            };
            if (dialog.ShowDialog(_win) != true) return;
            try
            {
                // Bez BOM — cmd.exe nie rozpoznaje pierwszej linii z BOM.
                File.WriteAllText(dialog.FileName, UsbBoardSpec.CliScript(target), new UTF8Encoding(false));
                Log("", "skrypt Meshtastic CLI zapisany: " + dialog.FileName);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                MessageBox.Show(_win, "Nie udało się zapisać skryptu: " + e.Message, "Programator płytek USB", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ================================================================== log

        private static void Log(string port, string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + (string.IsNullOrEmpty(port) ? "" : port + " ") + message;
            var dispatcher = _win?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess()) AddLog(line);
            else dispatcher.BeginInvoke(new Action(() => AddLog(line)));
        }

        private static void AddLog(string line)
        {
            LogLines.Add(line);
            if (LogLines.Count > 500) LogLines.RemoveRange(0, LogLines.Count - 500);
            if (_logOpen && _logBox != null)
            {
                _logBox.AppendText((_logBox.Text.Length > 0 ? Environment.NewLine : "") + line);
                _logBox.ScrollToEnd();
            }
        }

        // ================================================================== drobne elementy

        private static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log("", "błąd programatora: " + e.Message);
            }
        }

        private static TextBlock Txt(string text, double size, Brush color, FontWeight? weight = null, bool wrap = true) => new TextBlock
        {
            Text = text ?? "",
            FontSize = size,
            Foreground = color,
            FontWeight = weight ?? FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis
        };

        private static TextBlock Heading(string text) => Txt(text, 13, Accent, FontWeights.Bold);

        private static TextBlock Lead(string text)
        {
            var lead = Txt(text, 11.5, Muted);
            lead.Margin = new Thickness(0, 3, 0, 12);
            return lead;
        }

        private static Border Card(Thickness padding, params UIElement[] children)
        {
            var panel = new StackPanel();
            foreach (var child in children) panel.Children.Add(child);
            return new Border
            {
                Background = CardBg,
                BorderBrush = CardLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = padding,
                Child = panel
            };
        }

        private static StackPanel Stack(double gap, params FrameworkElement[] items)
        {
            var panel = new StackPanel();
            for (int i = 0; i < items.Length; i++)
            {
                if (i < items.Length - 1) items[i].Margin = new Thickness(0, 0, 0, gap);
                panel.Children.Add(items[i]);
            }
            return panel;
        }

        private static Button StyledButton(string styleKey)
        {
            var button = new Button { Cursor = Cursors.Hand };
            if (_win?.TryFindResource(styleKey) is Style style) button.Style = style;
            return button;
        }

        private static Button RowButton(string text, Brush background, Brush border, Brush foreground, Action click)
        {
            var button = StyledButton("SecondaryButton");
            button.Content = text;
            button.Height = 32;
            button.Padding = new Thickness(12, 0, 12, 0);
            button.FontSize = 12;
            button.FontWeight = FontWeights.SemiBold;
            button.Background = background;
            button.BorderBrush = border;
            button.Foreground = foreground;
            button.Click += (s, e) => Guard(click);
            return button;
        }

        private static Button PrimaryRowButton(string text, Action click)
        {
            var button = StyledButton("PrimaryButton");
            button.Content = text;
            button.Height = 34;
            button.Padding = new Thickness(14, 0, 14, 0);
            button.FontSize = 12.5;
            button.FontWeight = FontWeights.Bold;
            button.Background = ButtonAccent;
            button.BorderBrush = Accent;
            button.Foreground = DarkText;
            button.Click += (s, e) => Guard(click);
            return button;
        }

        private static Button LinkButton(string text, Action click)
        {
            var button = StyledButton("LinkButton");
            button.Content = text;
            if (button.Style == null)
            {
                button.Background = Brushes.Transparent;
                button.BorderThickness = new Thickness(0);
                button.Foreground = Accent;
            }
            button.Click += (s, e) => Guard(click);
            return button;
        }

        /// <summary>Pole wyboru jak w projekcie: kwadrat 16 px w kolorze akcentu i opis obok.</summary>
        private static Button Check(string text, bool on, Action<bool> changed)
        {
            var mark = new TextBlock
            {
                Text = "✓",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = DarkText,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var box = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
                Child = mark,
                Margin = new Thickness(0, 1, 8, 0),
                VerticalAlignment = VerticalAlignment.Top
            };
            var label = Txt(text, 12.5, Brushes.White);
            var content = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(box, Dock.Left);
            content.Children.Add(box);
            content.Children.Add(label);
            var button = new Button
            {
                Template = PlainTemplate(),
                Content = content,
                Padding = new Thickness(0, 2, 0, 2),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Cursor = Cursors.Hand
            };
            bool state = on;
            void Paint()
            {
                box.Background = state ? Accent : InputBg;
                box.BorderBrush = state ? Accent : InputLine;
                mark.Visibility = state ? Visibility.Visible : Visibility.Hidden;
                AutomationProperties.SetName(button, text + (state ? " — zaznaczone" : " — niezaznaczone"));
            }
            Paint();
            button.Click += (s, e) => Guard(() =>
            {
                state = !state;
                Paint();
                changed(state);
            });
            return button;
        }

        /// <summary>Przycisk bez ramki: przezroczyste tło (klikalne w całości) i treść z odstępem Padding.</summary>
        private static ControlTemplate PlainTemplate()
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
            border.AppendChild(presenter);
            return new ControlTemplate(typeof(Button)) { VisualTree = border };
        }
    }
}
