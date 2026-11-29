#pragma warning disable CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Okno „Rozdaj paczkę” (etap 2 porządkowania modułu 1): wszystkie sposoby przekazania paczki jednej strony w jednym
    /// miejscu — Wi-Fi z tego komputera, link z chmury, plik, kod z samymi ustawieniami — oraz plakat A4 z wybranym kodem.
    /// Zastępuje okno z kodem QR tylko ostatniej zbudowanej strony i przycisk „Plakat + QR” z karty strony.
    /// </summary>
    internal sealed class PackageDistributionWindow
    {
        private enum Method { Wifi, Cloud, File, Offline }

        // Okno otwiera się na ostatnio wybranym sposobie.
        private static Method _lastMethod = Method.Wifi;
        private static readonly HttpClient LinkCheckClient = CreateLinkCheckClient();

        private static readonly Brush Muted = TacticalConfigPanel.BrushMutedText;
        private static readonly Brush Accent = TacticalConfigPanel.BrushAccent;
        private static readonly Brush Good = TacticalConfigPanel.BrushGreenPlus;
        private static readonly Brush Bad = TacticalConfigPanel.BrushRedMinus;
        private static readonly Brush Warn = TacticalConfigPanel.CreateFrozenBrush(250, 176, 64);

        private readonly Window _owner;
        private readonly Window _dlg;
        private readonly DispatcherTimer _refreshTimer;
        private FactionProfileModel _fac;
        private Method _method;
        private bool _suspend;

        private ComboBox _sideCombo;
        private TextBlock _packageInfo;
        private Button _buildBtn;
        private TextBlock _statusLine;
        private Border _methodHost;
        private readonly Dictionary<Method, Button> _methodButtons = new Dictionary<Method, Button>();

        private TextBlock _serverState, _wifiNetNote, _wifiNote, _wifiDownloads;
        private Button _serverToggle, _wifiCopyBtn, _wifiSaveBtn;
        private TextBox _ssidBox, _passBox, _wifiLinkBox;
        private CheckBox _wpa3Chk;
        private QrView _wifiQr;
        private string _wifiUrl = "", _wifiPayload = "";

        private TextBox _cloudBox;
        private TextBlock _cloudNote, _cloudCheckResult;
        private Button _checkBtn, _cloudCopyBtn, _cloudSaveBtn;
        private QrView _cloudQr;
        private string _cloudPayload = "";
        private CancellationTokenSource _checkCts;

        private UIElement _posterCard;
        private RadioButton _posterNone, _posterCloud, _posterWifi;
        private CheckBox _chkTable, _chkTech, _chkSteps;
        private TextBlock _posterNote;

        public static void Show(Window owner, string sideName) => Open(owner, sideName, scrollToPoster: false);

        /// <summary>To samo okno przewinięte do plakatu A4 strony — przycisk „🖨 Plakat” w karcie „Paczki stron” (etap 5).</summary>
        public static void ShowPoster(Window owner, string sideName) => Open(owner, sideName, scrollToPoster: true);

        private static void Open(Window owner, string sideName, bool scrollToPoster)
        {
            var sides = TacticalConfigPanel.GetInternalFactionsList();
            if (sides == null || sides.Count == 0) return;
            string wanted = (sideName ?? "").Trim();
            var fac = sides.FirstOrDefault(f => string.Equals((f.Name ?? "").Trim(), wanted, StringComparison.OrdinalIgnoreCase)) ?? sides[0];

            var view = new PackageDistributionWindow(owner, fac);
            view.FillSides();
            view.SelectSide(fac);
            view._refreshTimer.Start();
            if (scrollToPoster)
                view._dlg.ContentRendered += (_, __) => (view._posterCard as FrameworkElement)?.BringIntoView();
            view._dlg.ShowDialog();
        }

        private PackageDistributionWindow(Window owner, FactionProfileModel fac)
        {
            _owner = owner;
            _fac = fac;
            _method = _lastMethod;
            _dlg = new Window
            {
                Width = 880,
                Height = Math.Max(560, Math.Min(840, SystemParameters.WorkArea.Height - 40)),
                MinWidth = 720,
                MinHeight = 520,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                Owner = owner,
                Background = TacticalConfigPanel.BrushCardBg,
                Foreground = Brushes.White,
                ResizeMode = ResizeMode.CanResize,
                ShowInTaskbar = false
            };
            _dlg.Content = BuildLayout();
            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _refreshTimer.Tick += (_, __) => RefreshDownloads();
            _dlg.Closed += (_, __) =>
            {
                _refreshTimer.Stop();
                CancelLinkCheck();
                _lastMethod = _method;
            };
        }

        private static bool English => string.Equals(BuilderI18n.CurrentLang, "EN", StringComparison.OrdinalIgnoreCase);
        private static string T(string pl, string en) => BuilderI18n.T(pl, en);
        private static CultureInfo Culture => English ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("pl-PL");
        private string EventName => TacticalConfigPanel.GetEventNameFromWindow(_owner);
        private string PackageLabel => ProvisionLinkSpec.Label(EventName, _fac.Name);
        private string OutDir => TacticalConfigPanel.GetFactionOutputDirectory(_owner, _fac.Name);
        private string PackagePath() => PackageFiles.FindLatest(OutDir);

        // =========================================================================
        // UKŁAD OKNA: strona i jej paczka · sposoby rozdania · plakat A4
        // =========================================================================
        private UIElement BuildLayout()
        {
            var root = new DockPanel { Margin = new Thickness(16, 12, 16, 12), LastChildFill = true };

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var sideRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var sideLabel = Txt(T("Strona:", "Faction:"), 12.5, Accent, true);
            sideLabel.VerticalAlignment = VerticalAlignment.Center;
            sideLabel.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(sideLabel, Dock.Left);
            sideRow.Children.Add(sideLabel);
            _buildBtn = Btn(T("⚡ Zbuduj paczkę tej strony", "⚡ Build this faction's package"), primary: true,
                tip: T("Buduje paczkę tej strony z tego, co widać na ekranie.", "Builds this faction's package from what is on screen."));
            _buildBtn.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(_buildBtn, Dock.Right);
            sideRow.Children.Add(_buildBtn);
            _sideCombo = new ComboBox
            {
                Height = 28,
                FontSize = 12,
                MinWidth = 220,
                MaxWidth = 360,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalContentAlignment = VerticalAlignment.Center,
                Tag = "INJECTED"
            };
            sideRow.Children.Add(_sideCombo);
            header.Children.Add(sideRow);
            _packageInfo = Txt("", 11, Muted);
            header.Children.Add(_packageInfo);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var closeBtn = Btn(T("Zamknij", "Close"));
            closeBtn.Margin = new Thickness(8, 0, 0, 0);
            closeBtn.Click += (_, __) => _dlg.Close();
            DockPanel.SetDock(closeBtn, Dock.Right);
            bottom.Children.Add(closeBtn);
            _statusLine = Txt("", 11, Accent);
            _statusLine.VerticalAlignment = VerticalAlignment.Center;
            _statusLine.Margin = new Thickness(0);
            bottom.Children.Add(_statusLine);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);

            var body = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
            body.Children.Add(Txt(T("Jak przekazać paczkę telefonom tej strony:", "How to get the package onto this faction's phones:"), 12.5, Accent, true));
            var methods = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 6) };
            AddMethodButton(methods, Method.Wifi, T("📡 Wi-Fi z tego komputera", "📡 Wi-Fi from this computer"));
            AddMethodButton(methods, Method.Cloud, T("☁️ Link z chmury", "☁️ Cloud link"));
            AddMethodButton(methods, Method.File, T("📄 Plik paczki", "📄 Package file"));
            AddMethodButton(methods, Method.Offline, T("📴 Kod bez sieci", "📴 Code without network"));
            body.Children.Add(methods);
            _methodHost = new Border();
            body.Children.Add(_methodHost);
            _posterCard = BuildPosterCard();
            body.Children.Add(_posterCard);
            root.Children.Add(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = body
            });

            _sideCombo.SelectionChanged += (_, __) =>
            {
                if (_suspend) return;
                if (_sideCombo.SelectedItem is ComboBoxItem item && item.Tag is FactionProfileModel f && !ReferenceEquals(f, _fac))
                    SelectSide(f);
            };
            _buildBtn.Click += async (_, __) => await BuildThisSideAsync();
            return root;
        }

        private void AddMethodButton(UniformGrid grid, Method method, string text)
        {
            var b = Btn(text);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.Click += (_, __) => ShowMethod(method);
            _methodButtons[method] = b;
            grid.Children.Add(b);
        }

        private void FillSides()
        {
            _suspend = true;
            try
            {
                _sideCombo.Items.Clear();
                foreach (var f in TacticalConfigPanel.GetInternalFactionsList())
                    _sideCombo.Items.Add(new ComboBoxItem { Content = f.Name, Tag = f });
                TacticalConfigPanel.ApplyUnifiedComboBoxTheme(_sideCombo, _owner);
            }
            finally
            {
                _suspend = false;
            }
        }

        private void SelectSide(FactionProfileModel fac)
        {
            _fac = fac;
            _suspend = true;
            try
            {
                foreach (object obj in _sideCombo.Items)
                {
                    if (obj is ComboBoxItem item && ReferenceEquals(item.Tag, fac))
                    {
                        _sideCombo.SelectedItem = item;
                        break;
                    }
                }
            }
            finally
            {
                _suspend = false;
            }

            CancelLinkCheck();
            _dlg.Title = T("📤 Rozdaj paczkę — ", "📤 Hand out package — ") + fac.Name;
            CleanFactionPackageEngine.SyncLanTokens();
            CleanFactionPackageEngine.RegisterExistingPackages(_owner);
            RefreshPackageInfo();
            LoadPosterSettings();
            ShowMethod(_method);
            Status("");
        }

        private void RefreshPackageInfo()
        {
            string path = PackagePath();
            if (path == null)
            {
                _packageInfo.Text = T("Paczka tej strony nie jest jeszcze zbudowana — kliknij „⚡ Zbuduj paczkę tej strony”.",
                    "This faction's package is not built yet — click “⚡ Build this faction's package”.");
                _packageInfo.Foreground = Warn;
                return;
            }

            var info = new FileInfo(path);
            // Podpis (etap 4): odcisk klucza z paczki — ten sam telefon pokaże w szczegółach paczki.
            string fingerprint = FtakArchiveWriter.ReadFingerprint(path);
            _packageInfo.Text = T("Paczka: ", "Package: ") + ShortPath(path) + "  ·  " + CloudLinkCheckSpec.HumanBytes(info.Length, English) +
                                "  ·  " + T("zbudowana ", "built ") + info.LastWriteTime.ToString("d MMM yyyy, HH:mm", Culture) +
                                T(". Po zmianach w kartach stron zbuduj ją ponownie.", ". Rebuild it after changing the faction cards.") +
                                "\n" + PackageSignatureSpec.PackageInfo(fingerprint, English);
            _packageInfo.Foreground = fingerprint == null ? Warn : Muted;
        }

        private void ShowMethod(Method method)
        {
            _method = method;
            foreach (var pair in _methodButtons) SetPrimary(pair.Value, pair.Key == method);
            _methodHost.Child = method switch
            {
                Method.Cloud => BuildCloudPanel(),
                Method.File => BuildFilePanel(),
                Method.Offline => BuildOfflinePanel(),
                _ => BuildWifiPanel()
            };
        }

        // =========================================================================
        // 📡 WI-FI Z TEGO KOMPUTERA
        // =========================================================================
        private UIElement BuildWifiPanel()
        {
            var stack = new StackPanel();
            stack.Children.Add(Txt(T(
                "Telefon pobiera paczkę z tego komputera. Działa, dopóki Builder jest włączony, a telefon jest w tej samej sieci — najprościej przez Hotspot mobilny Windows.",
                "Phones download the package from this computer. It works while Builder is running and the phone is on the same network — easiest with Windows Mobile hotspot."), 11, Muted));

            var serverRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            _serverToggle = Btn("");
            _serverToggle.Margin = new Thickness(8, 0, 0, 0);
            _serverToggle.Click += (_, __) => ToggleServer();
            DockPanel.SetDock(_serverToggle, Dock.Right);
            serverRow.Children.Add(_serverToggle);
            _serverState = Txt("", 12.5, Muted, true);
            _serverState.VerticalAlignment = VerticalAlignment.Center;
            _serverState.Margin = new Thickness(0);
            serverRow.Children.Add(_serverState);
            stack.Children.Add(serverRow);

            stack.Children.Add(Txt(T("Sieć Wi-Fi w kodzie (nieobowiązkowe — telefon połączy się z nią sam po zeskanowaniu kodu):",
                "Wi-Fi network in the code (optional — the phone joins it on its own after scanning):"), 11, Accent, true));
            var net = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            net.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            net.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            net.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            net.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            net.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var cfg = TacticalConfigPanel.Current;
            var nameLbl = Txt(T("Nazwa:", "Name:"), 11, Muted);
            nameLbl.Margin = new Thickness(0, 5, 6, 0);
            var passLbl = Txt(T("Hasło:", "Password:"), 11, Muted);
            passLbl.Margin = new Thickness(12, 5, 6, 0);
            _ssidBox = Input(cfg.DistributionWifiSsid);
            _passBox = Input(cfg.DistributionWifiPassword);
            _wpa3Chk = new CheckBox
            {
                Content = "WPA3",
                IsChecked = WifiNetworkSpec.NormalizeSecurity(cfg.DistributionWifiSecurity) == WifiNetworkSpec.Wpa3,
                Foreground = Brushes.White,
                FontSize = 11,
                Margin = new Thickness(12, 6, 0, 0),
                ToolTip = T("Zaznacz tylko wtedy, gdy hotspot używa wyłącznie WPA3. Zwykle jest WPA2.", "Tick only if the hotspot uses WPA3 only. Usually it is WPA2.")
            };
            Grid.SetColumn(nameLbl, 0);
            Grid.SetColumn(_ssidBox, 1);
            Grid.SetColumn(passLbl, 2);
            Grid.SetColumn(_passBox, 3);
            Grid.SetColumn(_wpa3Chk, 4);
            net.Children.Add(nameLbl);
            net.Children.Add(_ssidBox);
            net.Children.Add(passLbl);
            net.Children.Add(_passBox);
            net.Children.Add(_wpa3Chk);
            stack.Children.Add(net);
            _wifiNetNote = Txt("", 10.5, Warn);
            stack.Children.Add(_wifiNetNote);
            _ssidBox.TextChanged += (_, __) => OnWifiNetworkEdited();
            _passBox.TextChanged += (_, __) => OnWifiNetworkEdited();
            _wpa3Chk.Checked += (_, __) => OnWifiNetworkEdited();
            _wpa3Chk.Unchecked += (_, __) => OnWifiNetworkEdited();

            var qrRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            qrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            qrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _wifiQr = new QrView(230);
            qrRow.Children.Add(_wifiQr.Root);

            var right = new StackPanel();
            right.Children.Add(Txt(T("Adres paczki w sieci:", "Package address on the network:"), 11, Muted));
            _wifiLinkBox = Input("", readOnly: true);
            right.Children.Add(_wifiLinkBox);
            var buttons = new WrapPanel();
            _wifiCopyBtn = Btn(T("📋 Kopiuj link", "📋 Copy link"));
            _wifiCopyBtn.Click += (_, __) => CopyText(_wifiUrl);
            _wifiSaveBtn = Btn(T("💾 Zapisz kod QR", "💾 Save QR code"),
                tip: T("Zapisuje obraz kodu w folderze paczki — np. do wysłania w komunikatorze.", "Saves the code image in the package folder — e.g. to send in a chat."));
            _wifiSaveBtn.Click += (_, __) => SaveQrImage(_wifiPayload, "WiFi");
            var renewBtn = Btn(T("🔄 Nowy adres", "🔄 New address"),
                tip: T("Losuje nowy adres Wi-Fi tej strony. Dotychczasowe kody i plakaty Wi-Fi strony przestaną działać.",
                       "Draws a new Wi-Fi address for this faction. Existing Wi-Fi codes and posters of this faction stop working."));
            renewBtn.Click += (_, __) => RenewAddress();
            buttons.Children.Add(_wifiCopyBtn);
            buttons.Children.Add(_wifiSaveBtn);
            buttons.Children.Add(renewBtn);
            right.Children.Add(buttons);
            _wifiDownloads = Txt("", 11, Muted);
            right.Children.Add(_wifiDownloads);
            _wifiNote = Txt("", 10.5, Warn);
            right.Children.Add(_wifiNote);
            Grid.SetColumn(right, 1);
            qrRow.Children.Add(right);
            stack.Children.Add(qrRow);

            RefreshWifi();
            return Card(stack);
        }

        private void OnWifiNetworkEdited()
        {
            if (_suspend) return;
            var cfg = TacticalConfigPanel.Current;
            cfg.DistributionWifiSsid = (_ssidBox.Text ?? "").Trim();
            cfg.DistributionWifiPassword = _passBox.Text ?? "";
            cfg.DistributionWifiSecurity = _wpa3Chk.IsChecked == true ? WifiNetworkSpec.Wpa3 : WifiNetworkSpec.Wpa2;
            TacticalConfigPanel.MarkDirty();
            RefreshWifi();
            UpdatePosterNote();
        }

        /// <summary>Sieć z pól okna do kodu — null bez nazwy albo przy błędzie w polach (np. za krótkie hasło).</summary>
        private static WifiNetwork CurrentNetwork()
        {
            var cfg = TacticalConfigPanel.Current;
            if (WifiNetworkSpec.Describe(cfg.DistributionWifiSsid, cfg.DistributionWifiPassword, English) != null) return null;
            return WifiNetworkSpec.From(cfg.DistributionWifiSsid, cfg.DistributionWifiPassword, cfg.DistributionWifiSecurity);
        }

        private void RefreshWifi()
        {
            if (_serverState == null) return;
            bool running = CleanFactionPackageEngine.IsPcServerRunning;
            _serverState.Text = running ? T("● Serwer Wi-Fi paczek działa", "● Package Wi-Fi server is running") : T("○ Serwer Wi-Fi paczek jest wyłączony", "○ Package Wi-Fi server is off");
            _serverState.Foreground = running ? Good : Muted;
            _serverToggle.Content = running ? T("■ Wyłącz serwer", "■ Stop server") : T("▶ Włącz serwer Wi-Fi", "▶ Start Wi-Fi server");
            SetPrimary(_serverToggle, !running);

            var cfg = TacticalConfigPanel.Current;
            string netProblem = WifiNetworkSpec.Describe(cfg.DistributionWifiSsid, cfg.DistributionWifiPassword, English);
            _wifiNetNote.Text = netProblem ?? "";
            _wifiNetNote.Visibility = netProblem == null ? Visibility.Collapsed : Visibility.Visible;

            _wifiUrl = "";
            _wifiPayload = "";
            _wifiLinkBox.Text = "";
            _wifiNote.Text = "";
            _wifiCopyBtn.IsEnabled = false;
            _wifiSaveBtn.IsEnabled = false;
            RefreshDownloads();

            if (!running)
            {
                _wifiQr.Hide(T("Kliknij „▶ Włącz serwer Wi-Fi”, żeby pokazać kod.", "Click “▶ Start Wi-Fi server” to show the code."));
                return;
            }
            if (PackagePath() == null)
            {
                _wifiQr.Hide(T("Najpierw zbuduj paczkę tej strony.", "Build this faction's package first."));
                return;
            }

            string token = TacticalConfigPanel.EnsureLanToken(_fac);
            CleanFactionPackageEngine.SyncLanTokens();
            CleanFactionPackageEngine.RegisterExistingPackages(_owner);
            string host = CleanFactionPackageEngine.CurrentLanAddress() ?? "127.0.0.1";
            _wifiUrl = WifiServerSpec.PackageUrl(host, CleanFactionPackageEngine.PcServerPort, token);
            _wifiPayload = ProvisionLinkSpec.Build(_wifiUrl, PackageLabel, CurrentNetwork());
            _wifiLinkBox.Text = _wifiUrl;
            bool shown = _wifiQr.Show(_wifiPayload);
            _wifiCopyBtn.IsEnabled = true;
            _wifiSaveBtn.IsEnabled = shown;

            var notes = new List<string>();
            string reach = LanAddressHelper.DescribePhoneReachabilityProblem(_wifiUrl);
            if (reach != null) notes.Add(reach);
            int port = CleanFactionPackageEngine.PcServerPort;
            if (port != WifiServerSpec.PreferredPort)
            {
                notes.Add(T($"Port {WifiServerSpec.PreferredPort} zajmuje inny program — serwer działa na porcie {port}. Kod na ekranie działa, ale plakaty Wi-Fi mają port {WifiServerSpec.PreferredPort}.",
                            $"Port {WifiServerSpec.PreferredPort} is taken by another program — the server runs on port {port}. The on-screen code works, but Wi-Fi posters use port {WifiServerSpec.PreferredPort}."));
            }
            _wifiNote.Text = string.Join("\n", notes);
        }

        private void RefreshDownloads()
        {
            if (_wifiDownloads == null || _method != Method.Wifi) return;
            _wifiDownloads.Text = T("Pobrania paczki tej strony przez Wi-Fi od uruchomienia Buildera: ", "Downloads of this faction's package over Wi-Fi since Builder started: ") +
                                  CleanFactionPackageEngine.DownloadCount(_fac.Name).ToString(CultureInfo.InvariantCulture);
        }

        private void ToggleServer()
        {
            if (CleanFactionPackageEngine.IsPcServerRunning)
            {
                CleanFactionPackageEngine.StopPcFtakHttpServer();
                Status(T("Serwer Wi-Fi wyłączony — kody i plakaty Wi-Fi nie działają, dopóki go nie włączysz.",
                         "Wi-Fi server stopped — Wi-Fi codes and posters do not work until you start it."));
            }
            else
            {
                CleanFactionPackageEngine.SyncLanTokens();
                CleanFactionPackageEngine.RegisterExistingPackages(_owner);
                CleanFactionPackageEngine.EnsurePcFtakHttpServerStarted();
                Status(CleanFactionPackageEngine.IsPcServerRunning
                    ? T("✓ Serwer Wi-Fi działa, dopóki Builder jest włączony. Gdy Windows zapyta o zaporę, zezwól w sieciach prywatnych.",
                        "✓ The Wi-Fi server runs while Builder is open. If Windows asks about the firewall, allow private networks.")
                    : T("Nie udało się włączyć serwera — porty 8766–8768 zajmują inne programy.",
                        "Could not start the server — ports 8766–8768 are taken by other programs."));
            }
            RefreshWifi();
            UpdatePosterNote();
        }

        private void RenewAddress()
        {
            var answer = MessageBox.Show(_dlg,
                T("Strona „" + _fac.Name + "” dostanie nowy adres Wi-Fi. Dotychczasowe kody i plakaty Wi-Fi tej strony przestaną działać. Zmienić adres?",
                  "Faction “" + _fac.Name + "” gets a new Wi-Fi address. Existing Wi-Fi codes and posters of this faction stop working. Change the address?"),
                "Field TAK Hub Builder", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
            TacticalConfigPanel.RenewLanToken(_fac);
            CleanFactionPackageEngine.SyncLanTokens();
            RefreshWifi();
            Status(T("✓ Nowy adres Wi-Fi. Wydrukuj ponownie plakaty Wi-Fi tej strony.", "✓ New Wi-Fi address. Print this faction's Wi-Fi posters again."));
        }

        // =========================================================================
        // ☁️ LINK Z CHMURY
        // =========================================================================
        private UIElement BuildCloudPanel()
        {
            var stack = new StackPanel();
            var step1 = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var showFile = Btn(T("📂 Pokaż plik paczki", "📂 Show package file"));
            showFile.Margin = new Thickness(8, 0, 0, 0);
            showFile.Click += (_, __) => ShowPackageFile();
            DockPanel.SetDock(showFile, Dock.Right);
            step1.Children.Add(showFile);
            var step1Text = Txt(T("1. Wgraj plik paczki do chmury (Dysk Google, Dropbox albo własny serwer) i udostępnij go każdemu, kto ma link.",
                "1. Upload the package file to the cloud (Google Drive, Dropbox or your own server) and share it with everyone who has the link."));
            step1Text.Margin = new Thickness(0);
            step1Text.VerticalAlignment = VerticalAlignment.Center;
            step1.Children.Add(step1Text);
            stack.Children.Add(step1);

            stack.Children.Add(Txt(T("2. Wklej tutaj link udostępniania:", "2. Paste the sharing link here:")));
            _cloudBox = Input(_fac.CloudPackageUrl);
            _cloudBox.TextChanged += (_, __) =>
            {
                if (_suspend) return;
                _fac.CloudPackageUrl = (_cloudBox.Text ?? "").Trim();
                TacticalConfigPanel.MarkDirty();
                CancelLinkCheck();
                _cloudCheckResult.Text = "";
                RefreshCloud();
                UpdatePosterNote();
            };
            stack.Children.Add(_cloudBox);
            _cloudNote = Txt("", 10.5, Muted);
            stack.Children.Add(_cloudNote);

            var checkRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            _checkBtn = Btn(T("🔎 Sprawdź link", "🔎 Check link"),
                tip: T("Pobiera początek pliku spod linku i sprawdza, czy telefon dostanie paczkę .ftak (potrzebny internet).",
                       "Downloads the beginning of the file and checks that phones get a .ftak package (internet needed)."));
            _checkBtn.Click += async (_, __) => await CheckCloudLinkAsync();
            DockPanel.SetDock(_checkBtn, Dock.Left);
            checkRow.Children.Add(_checkBtn);
            _cloudCheckResult = Txt("", 11, Muted);
            _cloudCheckResult.VerticalAlignment = VerticalAlignment.Center;
            _cloudCheckResult.Margin = new Thickness(4, 0, 0, 6);
            checkRow.Children.Add(_cloudCheckResult);
            stack.Children.Add(checkRow);

            var qrRow = new Grid();
            qrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            qrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _cloudQr = new QrView(230);
            qrRow.Children.Add(_cloudQr.Root);
            var right = new StackPanel();
            var buttons = new WrapPanel();
            _cloudCopyBtn = Btn(T("📋 Kopiuj link", "📋 Copy link"),
                tip: T("Link do wklejenia w komunikatorze — w telefonie wklej go w aplikacji Field TAK Hub.", "A link to paste in a chat — on the phone paste it into the Field TAK Hub app."));
            _cloudCopyBtn.Click += (_, __) => CopyText(CloudLinkSpec.Analyze(_fac.CloudPackageUrl, English)?.DirectUrl);
            _cloudSaveBtn = Btn(T("💾 Zapisz kod QR", "💾 Save QR code"));
            _cloudSaveBtn.Click += (_, __) => SaveQrImage(_cloudPayload, "chmura");
            buttons.Children.Add(_cloudCopyBtn);
            buttons.Children.Add(_cloudSaveBtn);
            right.Children.Add(buttons);
            right.Children.Add(Txt(T("Po przebudowaniu paczki wgraj nowy plik pod ten sam link (Dysk Google: „Zarządzaj wersjami”; Dropbox: zastąp plik o tej samej nazwie) — kody i wydrukowane plakaty dalej będą działać.",
                "After rebuilding the package upload the new file under the same link (Google Drive: “Manage versions”; Dropbox: replace the file with the same name) — codes and printed posters keep working."), 10.5, Muted));
            Grid.SetColumn(right, 1);
            qrRow.Children.Add(right);
            stack.Children.Add(qrRow);

            RefreshCloud();
            return Card(stack);
        }

        private void RefreshCloud()
        {
            if (_cloudNote == null) return;
            CloudLink link = CloudLinkSpec.Analyze(_fac.CloudPackageUrl, English);
            _cloudPayload = "";
            _cloudCopyBtn.IsEnabled = false;
            _cloudSaveBtn.IsEnabled = false;
            _checkBtn.IsEnabled = false;
            if (link == null)
            {
                _cloudNote.Text = "";
                _cloudQr.Hide(T("Wklej link, żeby pokazać kod.", "Paste the link to show the code."));
                return;
            }
            if (link.Blocking)
            {
                _cloudNote.Text = link.Problem;
                _cloudNote.Foreground = Bad;
                _cloudQr.Hide(T("Popraw link, żeby pokazać kod.", "Fix the link to show the code."));
                return;
            }

            string info = T("Telefon pobierze plik spod adresu: ", "Phones download the file from: ") + link.DirectUrl;
            _cloudNote.Text = link.Problem == null ? info : link.Problem + "\n" + info;
            _cloudNote.Foreground = link.Problem == null ? Muted : Warn;
            _cloudPayload = ProvisionLinkSpec.Build(link.DirectUrl, PackageLabel, null);
            bool shown = _cloudQr.Show(_cloudPayload);
            _cloudCopyBtn.IsEnabled = true;
            _cloudSaveBtn.IsEnabled = shown;
            _checkBtn.IsEnabled = true;
        }

        private async Task CheckCloudLinkAsync()
        {
            CloudLink link = CloudLinkSpec.Analyze(_fac.CloudPackageUrl, English);
            if (link == null || link.Blocking) return;
            CancelLinkCheck();
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            _checkCts = cts;
            TextBlock target = _cloudCheckResult;
            Button button = _checkBtn;
            button.IsEnabled = false;
            target.Text = T("Sprawdzam link…", "Checking the link…");
            target.Foreground = Muted;
            string localPath = PackagePath();
            long? localBytes = localPath != null ? new FileInfo(localPath).Length : (long?)null;

            LinkCheckResult result;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, link.DirectUrl);
                request.Headers.Range = new RangeHeaderValue(0, 3);
                using HttpResponseMessage response = await LinkCheckClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                var first = new byte[4];
                int read = 0;
                if (response.IsSuccessStatusCode)
                {
                    using Stream body = await response.Content.ReadAsStreamAsync(cts.Token);
                    read = await body.ReadAtLeastAsync(first, first.Length, false, cts.Token);
                }
                long? remoteBytes = response.Content.Headers.ContentRange?.Length
                    ?? (response.StatusCode == HttpStatusCode.OK ? response.Content.Headers.ContentLength : null);
                result = CloudLinkCheckSpec.Describe((int)response.StatusCode, response.Content.Headers.ContentType?.MediaType,
                    first.Take(read).ToArray(), remoteBytes, localBytes, English);
            }
            catch (OperationCanceledException)
            {
                result = new LinkCheckResult(LinkCheckLevel.Error, T("Brak odpowiedzi w 25 s — sprawdź internet i link.", "No answer within 25 s — check the internet connection and the link."));
            }
            catch (Exception ex)
            {
                result = new LinkCheckResult(LinkCheckLevel.Error, T("Nie udało się połączyć: ", "Could not connect: ") + ex.Message);
            }

            // Inna strona, zmieniony link albo zamknięte okno — wynik nie dotyczy już tego, co na ekranie.
            if (!ReferenceEquals(_checkCts, cts)) return;
            _checkCts = null;
            cts.Dispose();
            button.IsEnabled = true;
            target.Text = result.Message;
            target.Foreground = result.Level == LinkCheckLevel.Ok ? Good : result.Level == LinkCheckLevel.Warning ? Warn : Bad;
        }

        private void CancelLinkCheck()
        {
            var cts = _checkCts;
            _checkCts = null;
            try { cts?.Cancel(); } catch { }
        }

        private static HttpClient CreateLinkCheckClient()
        {
            var handler = new HttpClientHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 10 };
            var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FieldTakHub-Builder/2.3");
            return client;
        }

        // =========================================================================
        // 📄 PLIK PACZKI · 📴 KOD BEZ SIECI
        // =========================================================================
        private UIElement BuildFilePanel()
        {
            var stack = new StackPanel();
            stack.Children.Add(Txt(T("Skopiuj plik paczki na telefon (kabel USB, karta pamięci, komunikator) i otwórz go aplikacją Field TAK Hub — ustawi ATAK, mapy i radio tak samo jak po zeskanowaniu kodu.",
                "Copy the package file to the phone (USB cable, memory card, chat app) and open it with the Field TAK Hub app — it sets up ATAK, maps and radio just like after scanning a code.")));
            string path = PackagePath();
            if (path == null)
            {
                stack.Children.Add(Txt(T("Paczka tej strony nie jest jeszcze zbudowana.", "This faction's package is not built yet."), 11, Warn));
                return Card(stack);
            }
            stack.Children.Add(Input(path, readOnly: true));
            var buttons = new WrapPanel();
            var showBtn = Btn(T("📂 Pokaż plik w folderze", "📂 Show file in folder"));
            showBtn.Click += (_, __) => ShowPackageFile();
            var copyBtn = Btn(T("📋 Kopiuj ścieżkę", "📋 Copy path"));
            copyBtn.Click += (_, __) => CopyText(path);
            buttons.Children.Add(showBtn);
            buttons.Children.Add(copyBtn);
            stack.Children.Add(buttons);
            return Card(stack);
        }

        private UIElement BuildOfflinePanel()
        {
            var stack = new StackPanel();
            stack.Children.Add(Txt(T("Kod z samymi ustawieniami strony: kanał i klucz Meshtastic, serwer TAK, kanały głosowe i SOS — bez map, wtyczek i APK. Działa bez internetu i bez Wi-Fi: telefon czyta wszystko z kodu.",
                "A code with just the faction settings: Meshtastic channel and key, TAK server, voice channels and SOS — no maps, plugins or APKs. Works without internet and Wi-Fi: the phone reads everything from the code.")));
            stack.Children.Add(Txt(T("⚠ Kod zawiera klucz kanału tej strony — pokazuj go tylko swoim graczom i nie drukuj na plakacie.",
                "⚠ The code contains this faction's channel key — show it only to your own players and do not print it on a poster."), 11, Warn, true));
            var qr = new QrView(260);
            stack.Children.Add(qr.Root);
            try
            {
                var snapshot = CleanFactionPackageEngine.ExtractWorkspaceSnapshot(_owner);
                string name = (_fac.Name ?? "").Trim();
                var side = snapshot.Factions.FirstOrDefault(f => string.Equals((f.Name ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase));
                if (side == null) qr.Hide(T("Nie znaleziono ustawień tej strony.", "This faction's settings were not found."));
                else qr.Show(CleanFactionPackageEngine.BuildOfflineSettingsJson(snapshot.EventName, side));
            }
            catch (Exception ex)
            {
                qr.Hide(T("Nie udało się przygotować kodu: ", "Could not prepare the code: ") + ex.Message);
            }
            return Card(stack);
        }

        // =========================================================================
        // 🖨️ PLAKAT A4
        // =========================================================================
        private UIElement BuildPosterCard()
        {
            var stack = new StackPanel();
            stack.Children.Add(Txt(T("🖨️ Plakat A4 tej strony", "🖨️ A4 poster for this faction"), 13, Accent, true));
            stack.Children.Add(Txt(T("Kod QR na plakacie:", "QR code on the poster:"), 11, Muted));
            _posterNone = PosterRadio(PosterQrModeSpec.None);
            _posterCloud = PosterRadio(PosterQrModeSpec.Cloud);
            _posterWifi = PosterRadio(PosterQrModeSpec.Wifi);
            stack.Children.Add(_posterNone);
            stack.Children.Add(_posterCloud);
            stack.Children.Add(_posterWifi);

            stack.Children.Add(Txt(T("Na plakacie:", "On the poster:"), 11, Muted));
            var checks = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            _chkTable = PosterCheck(T("Tabela kanałów głosowych i SOS", "Voice channel table and SOS"), v => _fac.PosterShowRadioTable = v);
            _chkTech = PosterCheck(T("Parametry radia (kanał, region, skoki)", "Radio parameters (channel, region, hops)"), v => _fac.PosterShowTechParams = v);
            _chkSteps = PosterCheck(T("Instrukcja w 3 krokach", "3-step instructions"), v => _fac.PosterShowSteps = v);
            checks.Children.Add(_chkTable);
            checks.Children.Add(_chkTech);
            checks.Children.Add(_chkSteps);
            stack.Children.Add(checks);

            _posterNote = Txt("", 10.5, Warn);
            stack.Children.Add(_posterNote);
            var save = Btn(T("💾 Zapisz plakat (PNG)", "💾 Save poster (PNG)"), primary: true,
                tip: T("Zapisuje plakat A4 w folderze paczki tej strony i otwiera go.", "Saves the A4 poster in this faction's package folder and opens it."));
            save.HorizontalAlignment = HorizontalAlignment.Left;
            save.Click += (_, __) => SavePoster();
            stack.Children.Add(save);
            return Card(stack, Accent);
        }

        private RadioButton PosterRadio(string mode)
        {
            var radio = new RadioButton
            {
                GroupName = "fthPosterQr",
                Content = new TextBlock { Text = PosterQrModeSpec.Label(mode, English), TextWrapping = TextWrapping.Wrap },
                Foreground = Brushes.White,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 5),
                Tag = mode
            };
            radio.Checked += (_, __) =>
            {
                if (_suspend) return;
                _fac.PosterQrMode = mode;
                TacticalConfigPanel.MarkDirty();
                UpdatePosterNote();
            };
            return radio;
        }

        private CheckBox PosterCheck(string text, Action<bool> apply)
        {
            var chk = new CheckBox { Content = text, Foreground = Brushes.White, FontSize = 11, Margin = new Thickness(0, 0, 14, 4) };
            chk.Checked += (_, __) =>
            {
                if (_suspend) return;
                apply(true);
                TacticalConfigPanel.MarkDirty();
            };
            chk.Unchecked += (_, __) =>
            {
                if (_suspend) return;
                apply(false);
                TacticalConfigPanel.MarkDirty();
            };
            return chk;
        }

        private void LoadPosterSettings()
        {
            _suspend = true;
            try
            {
                string mode = PosterQrModeSpec.Normalize(_fac.PosterQrMode);
                _posterNone.IsChecked = mode == PosterQrModeSpec.None;
                _posterCloud.IsChecked = mode == PosterQrModeSpec.Cloud;
                _posterWifi.IsChecked = mode == PosterQrModeSpec.Wifi;
                _chkTable.IsChecked = _fac.PosterShowRadioTable;
                _chkTech.IsChecked = _fac.PosterShowTechParams;
                _chkSteps.IsChecked = _fac.PosterShowSteps;
            }
            finally
            {
                _suspend = false;
            }
            UpdatePosterNote();
        }

        private void UpdatePosterNote()
        {
            if (_posterNote == null) return;
            string mode = PosterQrModeSpec.Normalize(_fac.PosterQrMode);
            var notes = new List<string>();
            if (mode == PosterQrModeSpec.Cloud)
            {
                CloudLink link = CloudLinkSpec.Analyze(_fac.CloudPackageUrl, English);
                if (link == null) notes.Add(T("Najpierw wklej link z chmury w części „☁️ Link z chmury” powyżej.", "Paste the cloud link in “☁️ Cloud link” above first."));
                else if (link.Problem != null) notes.Add(link.Problem);
            }
            else if (mode == PosterQrModeSpec.Wifi)
            {
                WifiNetwork net = CurrentNetwork();
                string host = WifiServerSpec.PosterHost(CleanFactionPackageEngine.CurrentLanAddress(), net != null);
                if (host == null)
                {
                    notes.Add(T("Ten komputer nie ma teraz sieci. Włącz Hotspot mobilny Windows albo wpisz nazwę i hasło sieci w części „📡 Wi-Fi z tego komputera”.",
                                "This computer has no network right now. Turn on Windows Mobile hotspot or enter the network name and password in “📡 Wi-Fi from this computer”."));
                }
                else
                {
                    int port = CleanFactionPackageEngine.IsPcServerRunning ? CleanFactionPackageEngine.PcServerPort : WifiServerSpec.PreferredPort;
                    notes.AddRange(WifiServerSpec.PosterNotes(host, port, net != null, English));
                }
                notes.Add(T("W dniu gry: uruchom Buildera, otwórz to okno i kliknij „▶ Włącz serwer Wi-Fi”.",
                            "On the day: start Builder, open this window and click “▶ Start Wi-Fi server”."));
            }
            _posterNote.Text = string.Join("\n", notes);
            _posterNote.Visibility = notes.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private void SavePoster()
        {
            string mode = PosterQrModeSpec.Normalize(_fac.PosterQrMode);
            PosterQrCode qr = null;
            string wifiName = null;
            if (mode == PosterQrModeSpec.Cloud)
            {
                CloudLink link = CloudLinkSpec.Analyze(_fac.CloudPackageUrl, English);
                if (link == null || link.Blocking)
                {
                    MessageBox.Show(_dlg, link?.Problem ?? T("Wklej najpierw link z chmury w części „☁️ Link z chmury”.", "Paste the cloud link in “☁️ Cloud link” first."),
                        "Field TAK Hub Builder", MessageBoxButton.OK, MessageBoxImage.Information);
                    ShowMethod(Method.Cloud);
                    return;
                }
                qr = new PosterQrCode(ProvisionLinkSpec.Build(link.DirectUrl, PackageLabel, null), PosterTextSpec.QrCaption(mode, link.Provider, null, English));
            }
            else if (mode == PosterQrModeSpec.Wifi)
            {
                WifiNetwork net = CurrentNetwork();
                string host = WifiServerSpec.PosterHost(CleanFactionPackageEngine.CurrentLanAddress(), net != null);
                if (host == null)
                {
                    MessageBox.Show(_dlg, T("Ten komputer nie ma teraz sieci, więc kod nie miałby adresu. Włącz Hotspot mobilny Windows albo wpisz nazwę i hasło sieci w części „📡 Wi-Fi z tego komputera”.",
                                            "This computer has no network right now, so the code would have no address. Turn on Windows Mobile hotspot or enter the network name and password in “📡 Wi-Fi from this computer”."),
                        "Field TAK Hub Builder", MessageBoxButton.OK, MessageBoxImage.Information);
                    ShowMethod(Method.Wifi);
                    return;
                }
                int port = CleanFactionPackageEngine.IsPcServerRunning ? CleanFactionPackageEngine.PcServerPort : WifiServerSpec.PreferredPort;
                string token = TacticalConfigPanel.EnsureLanToken(_fac);
                CleanFactionPackageEngine.SyncLanTokens();
                qr = new PosterQrCode(ProvisionLinkSpec.Build(WifiServerSpec.PackageUrl(host, port, token), PackageLabel, net),
                    PosterTextSpec.QrCaption(mode, CloudProvider.Other, net, English));
                wifiName = net?.Ssid;
            }

            try
            {
                string dir = OutDir;
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, FactionPoster.FileNameFor(EventName, _fac.Name));
                FactionPoster.SavePng(path, EventName, _fac, mode, qr, wifiName, FtakArchiveWriter.ReadFingerprint(PackagePath()), English);
                Status(T("✓ Zapisano plakat: ", "✓ Poster saved: ") + ShortPath(path));
                try { Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); } catch { }
            }
            catch (Exception ex)
            {
                MessageBox.Show(_dlg, T("Nie udało się zapisać plakatu: ", "Could not save the poster: ") + ex.Message,
                    "Field TAK Hub Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // =========================================================================
        // BUDOWANIE, SCHOWEK, PLIKI
        // =========================================================================
        private async Task BuildThisSideAsync()
        {
            var content = _dlg.Content as UIElement;
            if (content != null) content.IsEnabled = false;
            Status(T("Buduję paczkę strony…", "Building the faction package…"));
            try
            {
                string built = await CleanFactionPackageEngine.BuildIsolatedFactionPackagesAsync(
                    _owner, _fac.Name, openDistributionAfter: false, onStatusUpdated: msg => Status(msg), openFolderAfter: false);
                if (string.IsNullOrEmpty(built) && _statusLine.Text.StartsWith(T("Buduję", "Building"), StringComparison.Ordinal))
                    Status(T("Paczka nie została zbudowana.", "The package was not built."));
            }
            catch (Exception ex)
            {
                Status(T("⚠️ Błąd budowy paczki: ", "⚠️ Package build error: ") + ex.Message);
            }
            finally
            {
                if (content != null) content.IsEnabled = true;
            }
            CleanFactionPackageEngine.RegisterExistingPackages(_owner);
            RefreshPackageInfo();
            ShowMethod(_method);
            UpdatePosterNote();
        }

        private void Status(string text)
        {
            if (_statusLine != null) _statusLine.Text = text ?? "";
        }

        private void CopyText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            try
            {
                Clipboard.SetText(text);
                Status(T("✓ Skopiowano do schowka.", "✓ Copied to the clipboard."));
            }
            catch
            {
                Status(T("Nie udało się skopiować — spróbuj jeszcze raz.", "Could not copy — try again."));
            }
        }

        private void ShowPackageFile()
        {
            string path = PackagePath();
            if (path == null)
            {
                Status(T("Paczka tej strony nie jest jeszcze zbudowana.", "This faction's package is not built yet."));
                return;
            }
            ShowInExplorer(path);
        }

        private void SaveQrImage(string payload, string kind)
        {
            if (string.IsNullOrEmpty(payload)) return;
            try
            {
                string dir = OutDir;
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "Kod_QR_" + kind + "_" + TacticalConfigPanel.SanitizeFileName(EventName) + "_" +
                                                TacticalConfigPanel.SanitizeFileName(_fac.Name).ToUpperInvariant() + ".png");
                FactionPoster.SaveQrPng(path, payload);
                Status(T("✓ Zapisano kod QR: ", "✓ QR code saved: ") + ShortPath(path));
                ShowInExplorer(path);
            }
            catch (Exception ex)
            {
                Status(T("Nie udało się zapisać kodu QR: ", "Could not save the QR code: ") + ex.Message);
            }
        }

        private static void ShowInExplorer(string path)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "/select,\"" + path + "\"", UseShellExecute = true });
            }
            catch
            {
                TacticalConfigPanel.TryOpenFolderInExplorer(Path.GetDirectoryName(path));
            }
        }

        /// <summary>Ścieżka do pokazania: out\&lt;STRONA&gt;\plik.</summary>
        private static string ShortPath(string path)
        {
            try
            {
                return "out\\" + Path.GetFileName(Path.GetDirectoryName(path) ?? "") + "\\" + Path.GetFileName(path);
            }
            catch
            {
                return path;
            }
        }

        // =========================================================================
        // ELEMENTY OKNA
        // =========================================================================
        private static Button Btn(string text, bool primary = false, string tip = null)
        {
            var b = new Button
            {
                Content = text,
                Height = 30,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 0, 6, 6),
                BorderBrush = TacticalConfigPanel.BrushAccent,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand
            };
            SetPrimary(b, primary);
            if (tip != null) b.ToolTip = tip;
            return b;
        }

        private static void SetPrimary(Button b, bool primary)
        {
            b.Background = primary ? TacticalConfigPanel.BrushButtonAccent : TacticalConfigPanel.BrushItemBg;
            b.Foreground = primary ? TacticalConfigPanel.BrushDarkFg : Brushes.White;
            b.BorderThickness = new Thickness(primary ? 0 : 1.2);
        }

        private static TextBlock Txt(string text, double size = 11, Brush brush = null, bool bold = false)
        {
            return new TextBlock
            {
                Text = text ?? "",
                FontSize = size,
                Foreground = brush ?? Brushes.White,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            };
        }

        private static TextBox Input(string text, bool readOnly = false)
        {
            return new TextBox
            {
                Text = text ?? "",
                Height = 26,
                FontSize = 11,
                IsReadOnly = readOnly,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(5, 0, 5, 0),
                Background = TacticalConfigPanel.BrushInputBg,
                Foreground = readOnly ? TacticalConfigPanel.BrushAccent : Brushes.White,
                BorderBrush = TacticalConfigPanel.BrushInputBorder,
                BorderThickness = new Thickness(1),
                CaretBrush = Brushes.White,
                Margin = new Thickness(0, 0, 0, 6)
            };
        }

        private static Border Card(UIElement child, Brush border = null)
        {
            return new Border
            {
                Background = TacticalConfigPanel.BrushItemBg,
                BorderBrush = border ?? TacticalConfigPanel.BrushTileBorder,
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 10),
                Child = child
            };
        }

        /// <summary>Kod QR na ekranie z napisem zastępczym, gdy kodu (jeszcze) nie ma.</summary>
        private sealed class QrView
        {
            public readonly Grid Root;
            private readonly Image _image;
            private readonly TextBlock _placeholder;

            public QrView(double size)
            {
                _image = new Image { Stretch = Stretch.Uniform };
                _placeholder = new TextBlock
                {
                    Foreground = TacticalConfigPanel.BrushDarkFg,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(12)
                };
                var inner = new Grid();
                inner.Children.Add(_image);
                inner.Children.Add(_placeholder);
                var frame = new Border
                {
                    Width = size,
                    Height = size,
                    Background = Brushes.White,
                    BorderBrush = TacticalConfigPanel.BrushAccent,
                    BorderThickness = new Thickness(3),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10),
                    Child = inner
                };
                Root = new Grid { Margin = new Thickness(0, 0, 14, 8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
                Root.Children.Add(frame);
            }

            public bool Show(string payload)
            {
                try
                {
                    _image.Source = QrService.CreateImageSource(payload);
                    _placeholder.Text = "";
                    _placeholder.Visibility = Visibility.Collapsed;
                    return true;
                }
                catch (Exception ex)
                {
                    Hide(BuilderI18n.T("Nie można utworzyć kodu QR: ", "Cannot create the QR code: ") + ex.Message);
                    return false;
                }
            }

            public void Hide(string message)
            {
                _image.Source = null;
                _placeholder.Text = message ?? "";
                _placeholder.Visibility = Visibility.Visible;
            }
        }
    }
}
