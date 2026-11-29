using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace FieldTakHub.Builder.Services
{
    /// <summary>„Udostępnij przez Wi-Fi”: kod QR z adresem rozkazu strony w sieci lokalnej (serwer OPORD Buildera).</summary>
    internal static partial class OpordView
    {
        private static void ShowWifiShare(Window? owner, string factionName)
        {
            string baseUrl = OpordBuilderManager.EnsureOpordLanServerStarted(owner);
            string htmlUrl = baseUrl + "/opord/" + Uri.EscapeDataString(factionName) + ".html";

            var dlg = new Window
            {
                Title = BuilderI18n.T("Rozkaz OPORD przez Wi-Fi (" + factionName + ")", "OPORD over Wi-Fi (" + factionName + ")"),
                Width = 480,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                Owner = owner,
                Background = TacticalConfigPanel.BrushCardBg,
                Foreground = Brushes.White,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.ToolWindow
            };

            var root = new StackPanel { Margin = new Thickness(18, 14, 18, 14) };
            root.Children.Add(new TextBlock
            {
                Text = BuilderI18n.T("Rozkaz strony " + factionName + " przez Wi-Fi", "The order of " + factionName + " over Wi-Fi"),
                Foreground = TacticalConfigPanel.BrushAccent,
                FontWeight = FontWeights.Bold,
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            root.Children.Add(new TextBlock
            {
                Text = BuilderI18n.T(
                    "Zeskanuj kod w aplikacji Field TAK Hub (albo aparatem telefonu) w tej samej sieci Wi-Fi, żeby otworzyć rozkaz dni zaznaczonych ✓.",
                    "Scan the code in Field TAK Hub (or with the phone camera) on the same Wi-Fi network to open the order of the days marked ✓."),
                Foreground = TacticalConfigPanel.BrushMutedText,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 6, 0, 10)
            });

            var qrImg = new Image { Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
            root.Children.Add(new Border
            {
                Width = 270,
                Height = 270,
                Background = Brushes.White,
                BorderBrush = TacticalConfigPanel.BrushAccent,
                BorderThickness = new Thickness(3),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10),
                Child = qrImg
            });

            var urlBox = new TextBox
            {
                Text = htmlUrl,
                IsReadOnly = true,
                Height = 28,
                FontSize = 11,
                FontFamily = new FontFamily("Consolas"),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Background = TacticalConfigPanel.BrushInputBg,
                Foreground = TacticalConfigPanel.BrushAccent,
                BorderBrush = TacticalConfigPanel.BrushInputBorder,
                Padding = new Thickness(6, 0, 6, 0),
                Margin = new Thickness(0, 0, 0, 8)
            };
            root.Children.Add(urlBox);

            string? lanWarning = LanAddressHelper.DescribePhoneReachabilityProblem(htmlUrl);
            if (lanWarning != null)
            {
                root.Children.Add(new TextBlock
                {
                    Text = lanWarning,
                    Foreground = Brushes.OrangeRed,
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 8)
                });
            }

            // Kod QR generowany lokalnie – bez wysyłania adresu do zewnętrznej usługi QR i bez wymogu internetu.
            try
            {
                qrImg.Source = QrService.CreateImageSource(htmlUrl);
            }
            catch (Exception ex)
            {
                urlBox.Text = BuilderI18n.T("⚠ Nie można utworzyć kodu QR: ", "⚠ Cannot create QR code: ") + ex.Message;
            }

            var buttons = new UniformGrid { Columns = 2 };
            var copy = TacticalConfigPanel.CardButton(owner, "AccentButton", BuilderI18n.T("Kopiuj adres", "Copy address"));
            copy.Margin = new Thickness(0, 0, 5, 0);
            copy.Click += (s, e) =>
            {
                try { Clipboard.SetText(htmlUrl); } catch (Exception) { }
            };
            var close = TacticalConfigPanel.CardButton(owner, "SecondaryButton", BuilderI18n.T("Zamknij", "Close"));
            close.Margin = new Thickness(5, 0, 0, 0);
            close.IsCancel = true;
            close.Click += (s, e) => dlg.Close();
            buttons.Children.Add(copy);
            buttons.Children.Add(close);
            root.Children.Add(buttons);

            dlg.Content = root;
            dlg.ShowDialog();
        }
    }
}
