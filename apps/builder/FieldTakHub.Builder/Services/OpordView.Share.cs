using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// „📡 Udostępnij przez Wi-Fi” (etap 2 modułu OPORD): kod QR rozkazu strony na serwerze paczek tego komputera
    /// (:8766), z losowym tokenem strony — tym samym co adres paczki w oknie „Rozdaj paczkę”. Z siecią Wi-Fi wpisaną
    /// w tamtym oknie kod łączy telefon z siecią jak kod paczki. Do etapu 2 okno włączało osobny serwer :8769, który
    /// wydawał rozkaz każdej strony po jej nazwie każdemu w tej samej sieci.
    /// </summary>
    internal static partial class OpordView
    {
        private static void ShowWifiShare(Window? owner, string sideName)
        {
            string wanted = (sideName ?? "").Trim();
            var side = TacticalConfigPanel.GetInternalFactionsList().FirstOrDefault(f =>
                f != null && string.Equals((f.Name ?? "").Trim(), wanted, StringComparison.OrdinalIgnoreCase));
            if (side == null)
            {
                Alert(owner, T("Strony „", "The side “") + wanted + T("” nie ma w generatorze paczek — dodaj ją tam, żeby udostępnić jej rozkaz.",
                    "” is not in the package generator — add it there to share its order."));
                return;
            }
            FactionProfileModel chosen = side;
            string name = chosen.Name.Trim();

            var dlg = new Window
            {
                Title = T("Rozkaz przez Wi-Fi — ", "Order over Wi-Fi — ") + name,
                Width = 640,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                Owner = owner,
                Background = TacticalConfigPanel.BrushCardBg,
                Foreground = Brushes.White,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false
            };

            var root = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
            root.Children.Add(Label("📡 " + T("Rozkaz strony ", "The order of ") + name + T(" przez Wi-Fi", " over Wi-Fi"), 15.5,
                TacticalConfigPanel.BrushAccent, FontWeights.Bold));
            var how = Wrapped("", 12, TacticalConfigPanel.BrushMutedText);
            how.Margin = new Thickness(0, 6, 0, 12);
            root.Children.Add(how);

            // Stan serwera: ten sam serwer wydaje paczki stron (okno „Rozdaj paczkę”).
            var serverRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            serverRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            serverRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var serverState = Label("", 12.5, TacticalConfigPanel.BrushMutedText, FontWeights.SemiBold);
            var toggle = Button("SecondaryButton", "", null);
            toggle.MinWidth = 170;
            Grid.SetColumn(toggle, 1);
            serverRow.Children.Add(serverState);
            serverRow.Children.Add(toggle);
            root.Children.Add(serverRow);

            // Kod QR i adres strony rozkazu.
            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var qrImage = new Image { Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(qrImage, BitmapScalingMode.NearestNeighbor);
            var qrPlaceholder = Wrapped("", 11.5, TacticalConfigPanel.BrushDarkFg, FontWeights.SemiBold);
            qrPlaceholder.TextAlignment = TextAlignment.Center;
            qrPlaceholder.VerticalAlignment = VerticalAlignment.Center;
            qrPlaceholder.Margin = new Thickness(10);
            var qrInner = new Grid();
            qrInner.Children.Add(qrImage);
            qrInner.Children.Add(qrPlaceholder);
            body.Children.Add(new Border
            {
                Width = 236,
                Height = 236,
                Background = Brushes.White,
                BorderBrush = TacticalConfigPanel.BrushAccent,
                BorderThickness = new Thickness(3),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 16, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = qrInner
            });

            var details = new StackPanel();
            Grid.SetColumn(details, 1);
            body.Children.Add(details);
            details.Children.Add(Label(T("Adres strony rozkazu (przeglądarka)", "Order page address (browser)"), 11.5,
                TacticalConfigPanel.BrushMutedText, FontWeights.SemiBold));
            var urlBox = new TextBox
            {
                IsReadOnly = true,
                FontSize = 11,
                FontFamily = new FontFamily("Consolas"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 8)
            };
            if (_win?.TryFindResource("FieldBox") is Style fieldStyle) urlBox.Style = fieldStyle;
            urlBox.Height = double.NaN;
            urlBox.MinHeight = 30;
            details.Children.Add(urlBox);

            var actions = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            var copy = Button("AccentButton", "📋 " + T("Kopiuj adres", "Copy address"), null);
            copy.Margin = new Thickness(0, 0, 8, 6);
            var open = Button("SecondaryButton", "🌐 " + T("Otwórz w przeglądarce", "Open in the browser"),
                T("Rozkaz tak, jak zobaczy go przeglądarka telefonu.", "The order as a phone browser shows it."));
            open.Margin = new Thickness(0, 0, 0, 6);
            actions.Children.Add(copy);
            actions.Children.Add(open);
            details.Children.Add(actions);

            var warning = Wrapped("", 11.5, WarnText, FontWeights.SemiBold);
            warning.Margin = new Thickness(0, 0, 0, 8);
            details.Children.Add(warning);
            var downloads = Label("", 11.5, TacticalConfigPanel.BrushMutedText);
            details.Children.Add(downloads);
            root.Children.Add(body);

            var notes = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            notes.Children.Add(ShareNote("🔒", T(
                "Adres ma losowy token strony — ten sam co adres paczki tej strony w oknie „Rozdaj paczkę”. Bez kodu rozkazu " +
                "nie pobierze nikt, także przeciwnik w tej samej sieci. „🔄 Nowy adres” w oknie „Rozdaj paczkę” unieważnia stare " +
                "kody tej strony — paczki i rozkazu.",
                "The address has the side's random token — the same as this side's package address in the hand-out window. " +
                "Nobody gets the order without the code, not even the opponent on the same network. “🔄 New address” in the " +
                "hand-out window cancels this side's old codes — package and order.")));
            notes.Children.Add(ShareNote("🔄", T(
                "Telefon pobiera rozkaz w chwili skanowania — po zmianach w rozkazie zeskanuj kod jeszcze raz. W rozkazie są dni zaznaczone ✓.",
                "The phone downloads the order when it scans the code — scan it again after changes. The order has the days marked ✓.")));
            notes.Children.Add(ShareNote("📡", T(
                "To ten sam serwer, który wydaje paczki stron. Działa, dopóki go nie wyłączysz albo nie zamkniesz Buildera.",
                "It is the same server that hands out the side packages. It runs until you stop it or close Builder.")));
            root.Children.Add(notes);

            var close = Button("SecondaryButton", T("Zamknij", "Close"), null);
            close.IsCancel = true;
            close.MinWidth = 110;
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(0, 14, 0, 0);
            close.Click += (s, e) => dlg.Close();
            root.Children.Add(close);

            string htmlUrl = "";
            bool startFailed = false;

            void Refresh()
            {
                bool running = CleanFactionPackageEngine.IsPcServerRunning;
                int port = CleanFactionPackageEngine.PcServerPort;
                serverState.Text = running
                    ? "● " + T("Serwer Wi-Fi Buildera działa · port ", "Builder's Wi-Fi server is running · port ") + port.ToString(CultureInfo.InvariantCulture)
                    : "○ " + T("Serwer Wi-Fi Buildera jest wyłączony", "Builder's Wi-Fi server is off");
                serverState.Foreground = running ? TacticalConfigPanel.BrushAccent : TacticalConfigPanel.BrushMutedText;
                if (_win?.TryFindResource(running ? "SecondaryButton" : "AccentButton") is Style toggleStyle) toggle.Style = toggleStyle;
                toggle.Content = Bound(Label(running ? "■ " + T("Wyłącz serwer", "Stop server") : "▶ " + T("Włącz serwer Wi-Fi", "Start Wi-Fi server"),
                    12, Brushes.White, FontWeights.SemiBold), toggle);

                var network = SharedWifiNetwork();
                how.Text = network != null
                    ? T("Zeskanuj kod w aplikacji Field TAK Hub (albo aparatem telefonu): telefon połączy się z siecią „",
                        "Scan the code in Field TAK Hub (or with the phone camera): the phone joins the network “") + network.Ssid +
                      T("” z okna „Rozdaj paczkę” i zapisze rozkaz w zakładce „Rozkaz”. Przeglądarka komputera albo tabletu — adres obok.",
                        "” from the hand-out window and saves the order in the Order tab. For a computer or tablet browser — the address next to the code.")
                    : T("Zeskanuj kod w aplikacji Field TAK Hub — rozkaz trafi do zakładki „Rozkaz”; aparat telefonu otworzy go w przeglądarce. " +
                        "Telefon musi być w tej samej sieci co ten komputer (najprościej Hotspot mobilny Windows). Gdy w oknie „Rozdaj paczkę” " +
                        "wpiszesz nazwę i hasło sieci, kod połączy telefon z siecią sam.",
                        "Scan the code in Field TAK Hub — the order goes to the Order tab; the phone camera opens it in the browser. " +
                        "The phone has to be on the same network as this computer (easiest: Windows Mobile hotspot). With the network name " +
                        "and password entered in the hand-out window, the code joins the phone to the network on its own.");

                if (!running)
                {
                    htmlUrl = "";
                    qrImage.Source = null;
                    qrPlaceholder.Text = startFailed
                        ? T("Nie udało się włączyć serwera — porty 8766–8768 zajmują inne programy.", "The server did not start — ports 8766–8768 are taken by other programs.")
                        : T("Serwer jest wyłączony — kliknij „▶ Włącz serwer Wi-Fi”.", "The server is off — click “▶ Start Wi-Fi server”.");
                    qrPlaceholder.Visibility = Visibility.Visible;
                    urlBox.Text = "";
                    copy.IsEnabled = false;
                    open.IsEnabled = false;
                    warning.Text = "";
                    warning.Visibility = Visibility.Collapsed;
                    return;
                }

                // Pierwsze udostępnienie strony bez adresu Wi-Fi losuje jej token — zapisuje się w projekcie, więc kod działa
                // także po ponownym uruchomieniu Buildera.
                string token = TacticalConfigPanel.EnsureLanToken(chosen);
                CleanFactionPackageEngine.SyncLanTokens();
                string host = CleanFactionPackageEngine.CurrentLanAddress() ?? "127.0.0.1";
                htmlUrl = WifiServerSpec.OpordUrl(host, port, token);
                string label = ProvisionLinkSpec.Label(TacticalConfigPanel.GetEventNameFromWindow(_win), T("Rozkaz ", "Order ") + name);
                string code = WifiServerSpec.OpordCode(host, port, token, label, network);
                urlBox.Text = htmlUrl;
                try
                {
                    qrImage.Source = QrService.CreateImageSource(code);
                    qrPlaceholder.Text = "";
                    qrPlaceholder.Visibility = Visibility.Collapsed;
                }
                catch (Exception ex)
                {
                    qrImage.Source = null;
                    qrPlaceholder.Text = T("Nie można utworzyć kodu QR: ", "Cannot create the QR code: ") + ex.Message;
                    qrPlaceholder.Visibility = Visibility.Visible;
                }
                copy.IsEnabled = true;
                open.IsEnabled = true;
                string reach = LanAddressHelper.DescribePhoneReachabilityProblem(htmlUrl) ?? "";
                warning.Text = reach;
                warning.Visibility = reach.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            }

            void StartServer()
            {
                CleanFactionPackageEngine.SyncLanTokens();
                CleanFactionPackageEngine.RegisterExistingPackages(owner ?? _win);
                CleanFactionPackageEngine.EnsurePcFtakHttpServerStarted();
                startFailed = !CleanFactionPackageEngine.IsPcServerRunning;
            }

            void ShowDownloads() =>
                downloads.Text = T("Pobrania tego rozkazu od uruchomienia Buildera: ", "Downloads of this order since Builder started: ") +
                                 OpordWifi.DownloadCount(name).ToString(CultureInfo.InvariantCulture);

            toggle.Click += (s, e) =>
            {
                if (CleanFactionPackageEngine.IsPcServerRunning)
                {
                    CleanFactionPackageEngine.StopPcFtakHttpServer();
                    startFailed = false;
                }
                else
                {
                    StartServer();
                }
                Refresh();
            };
            copy.Click += (s, e) =>
            {
                if (htmlUrl.Length == 0) return;
                try { Clipboard.SetText(htmlUrl); } catch (Exception) { return; }
                copy.Content = Bound(Label("✓ " + T("Skopiowano", "Copied"), 12, Brushes.White, FontWeights.SemiBold), copy);
                var reset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                reset.Tick += (s2, e2) =>
                {
                    reset.Stop();
                    copy.Content = Bound(Label("📋 " + T("Kopiuj adres", "Copy address"), 12, Brushes.White, FontWeights.SemiBold), copy);
                };
                reset.Start();
            };
            open.Click += (s, e) =>
            {
                if (htmlUrl.Length == 0) return;
                try { Process.Start(new ProcessStartInfo(htmlUrl) { UseShellExecute = true }); }
                catch (Exception ex) { Alert(dlg, T("Nie można otworzyć przeglądarki: ", "Cannot open the browser: ") + ex.Message); }
            };

            StartServer();
            Refresh();
            ShowDownloads();
            var ticker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            ticker.Tick += (s, e) => ShowDownloads();
            ticker.Start();
            dlg.Closed += (s, e) => ticker.Stop();

            dlg.Content = root;
            dlg.ShowDialog();
        }

        /// <summary>Sieć Wi-Fi wpisana w oknie „Rozdaj paczkę” — tylko poprawna (nazwa i hasło), inaczej kod bez sieci.</summary>
        private static WifiNetwork? SharedWifiNetwork()
        {
            var cfg = TacticalConfigPanel.Current;
            if (WifiNetworkSpec.Describe(cfg.DistributionWifiSsid, cfg.DistributionWifiPassword, En) != null) return null;
            return WifiNetworkSpec.From(cfg.DistributionWifiSsid, cfg.DistributionWifiPassword, cfg.DistributionWifiSecurity);
        }

        private static UIElement ShareNote(string icon, string text)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var glyph = Label(icon, 12, TacticalConfigPanel.BrushMutedText);
            glyph.VerticalAlignment = VerticalAlignment.Top;
            var note = Wrapped(text, 11.5, TacticalConfigPanel.BrushMutedText);
            Grid.SetColumn(note, 1);
            row.Children.Add(glyph);
            row.Children.Add(note);
            return row;
        }

        private static void Alert(Window? owner, string text)
        {
            string caption = T("Rozkaz przez Wi-Fi", "Order over Wi-Fi");
            if (owner != null) MessageBox.Show(owner, text, caption, MessageBoxButton.OK, MessageBoxImage.Information);
            else MessageBox.Show(text, caption, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
