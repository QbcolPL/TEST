using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FieldTakHub.Builder.Services.Shell;
using Microsoft.Win32;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Podpis paczek w generatorze paczek: odcisk klucza, którym Builder podpisuje paczki stron (od etapu 5 — wiersz
    /// „Podpis paczek” w karcie „Gotowość”), oraz kopia klucza (.fthkey, chroniona hasłem) — żeby drugi komputer
    /// organizatora albo Windows po reinstalacji podpisywał paczki tym samym kluczem. Elementy są w MainWindow.xaml.
    /// </summary>
    internal static class PackageSigningView
    {
        private const string Caption = "Field TAK Hub Builder";
        private const int MinPasswordLength = 10; // to samo minimum co SigningKeyService (FTH-KEY-001)

        private static Window? _languageWindow;
        private static string? _fingerprint; // null — brak klucza albo nie da się go odczytać
        private static string? _problem;     // klucz jest, ale nie da się go odczytać

        /// <summary>Odczytuje stan klucza (w tle — DPAPI) i odświeża kartę. Wołane po starcie i po każdym budowaniu.</summary>
        public static async Task RefreshAsync(Window win)
        {
            if (win == null) return;
            if (_languageWindow == null)
            {
                _languageWindow = win;
                BuilderI18n.LanguageChanged += _ => Render(_languageWindow);
            }
            try
            {
                var state = await Task.Run(() => ReadKeyState());
                _fingerprint = state.Fingerprint;
                _problem = state.Problem;
            }
            catch (Exception ex)
            {
                _fingerprint = null;
                _problem = ex.Message;
            }
            Render(win);
        }

        private static (string? Fingerprint, string? Problem) ReadKeyState()
        {
            var keys = new SigningKeyService();
            if (!keys.HasKey) return (null, null);
            try
            {
                return (keys.Fingerprint(), null);
            }
            catch (Exception ex)
            {
                return (null, ex.Message);
            }
        }

        private static readonly FontFamily FingerprintFont = new FontFamily("Consolas");
        private static readonly FontFamily TextFont = new FontFamily("Segoe UI");

        /// <summary>Wiersz „Podpis paczek” w karcie „Gotowość” (etap 5): znak stanu, odcisk klucza i krótka podpowiedź.</summary>
        private static void Render(Window? win)
        {
            if (win == null) return;
            bool en = BuilderShell.IsEnglish;
            bool hasKey = _fingerprint != null || _problem != null;
            var level = PackageSignatureSpec.RowLevel(hasKey, _problem);
            string details = PackageSignatureSpec.CardStatus(hasKey, _problem, en)
                + (_fingerprint != null
                    ? "\n\n" + (en ? "Full key fingerprint (SHA-256 of the public key):\n" : "Pełny odcisk klucza (SHA-256 klucza publicznego):\n") + _fingerprint
                    : "");
            if (win.FindName("SigningRowGlyph") is TextBlock glyph)
            {
                glyph.Text = level == StatusLevel.Ok ? "✓" : level == StatusLevel.Warning ? "!" : "○";
                glyph.Foreground = TacticalConfigPanel.LevelForeground(level);
            }
            if (win.FindName("SigningRowValue") is TextBlock value)
            {
                value.Text = PackageSignatureSpec.RowValue(_fingerprint, hasKey, _problem, en);
                value.FontFamily = _fingerprint != null ? FingerprintFont : TextFont;
                value.Foreground = _fingerprint != null ? TacticalConfigPanel.BrushAccent : TacticalConfigPanel.LevelForeground(level);
                BuilderShell.SetLiveToolTip(value, details);
            }
            if (win.FindName("SigningStatusText") is TextBlock status)
            {
                status.Text = PackageSignatureSpec.RowHint(hasKey, _problem, en);
                BuilderShell.SetLiveToolTip(status, details);
            }
        }

        // ------------------------------------------------------------------ kopia klucza

        /// <summary>„💾 Kopia klucza”: hasło, miejsce zapisu, plik .fthkey. Bez klucza Builder najpierw go tworzy.</summary>
        public static async void SaveBackup(Window win)
        {
            bool en = BuilderShell.IsEnglish;
            try
            {
                string? password = AskPassword(win, en, newPassword: true);
                if (password == null) return;

                var keys = new SigningKeyService();
                string fingerprint = await Task.Run(() => keys.Fingerprint());
                var save = new SaveFileDialog
                {
                    Title = en ? "Save key backup" : "Zapisz kopię klucza",
                    Filter = (en ? "Field TAK key backup" : "Kopia klucza Field TAK") + " (*.fthkey)|*.fthkey",
                    FileName = PackageSignatureSpec.BackupFileName(fingerprint),
                    DefaultExt = ".fthkey",
                    AddExtension = true,
                    OverwritePrompt = true
                };
                if (save.ShowDialog(win) != true) return;

                Mouse.OverrideCursor = Cursors.Wait;
                try
                {
                    await Task.Run(() => keys.ExportEncryptedBackup(save.FileName, password));
                }
                finally
                {
                    Mouse.OverrideCursor = null;
                }
                MessageBox.Show(win,
                    (en ? "Key backup saved:\n" : "Zapisano kopię klucza:\n") + save.FileName + "\n\n" +
                    (en ? "Key: " : "Klucz: ") + PackageSignatureSpec.ShortFingerprint(fingerprint) + "\n\n" +
                    (en ? "Keep the file and its password off this computer (a USB stick, a password manager). Anyone with both can sign packages as you."
                        : "Trzymaj plik i hasło poza tym komputerem (pendrive, menedżer haseł). Kto ma oba, może podpisywać paczki jak Ty."),
                    Caption, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(win, (en ? "Could not save the key backup: " : "Nie udało się zapisać kopii klucza: ") + Describe(ex, en),
                    Caption, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                await RefreshAsync(win); // także po anulowaniu: klucz mógł właśnie powstać
            }
        }

        /// <summary>„📥 Wczytaj klucz”: plik .fthkey z innego komputera, potwierdzenie zamiany klucza i hasło kopii.</summary>
        public static async void ReadBackup(Window win)
        {
            bool en = BuilderShell.IsEnglish;
            try
            {
                var open = new OpenFileDialog
                {
                    Title = en ? "Load key backup" : "Wczytaj kopię klucza",
                    Filter = (en ? "Field TAK key backup" : "Kopia klucza Field TAK") + " (*.fthkey)|*.fthkey|" + (en ? "All files" : "Wszystkie pliki") + " (*.*)|*.*",
                    CheckFileExists = true
                };
                if (open.ShowDialog(win) != true) return;

                string? backupFingerprint = SigningKeyService.BackupFingerprint(open.FileName);
                if (string.IsNullOrWhiteSpace(backupFingerprint))
                {
                    MessageBox.Show(win, en ? "This file is not a Field TAK key backup." : "Ten plik nie jest kopią klucza Field TAK.",
                        Caption, MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var current = await Task.Run(() => ReadKeyState());
                if (current.Fingerprint != null && current.Fingerprint.Equals(backupFingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(win, (en ? "This computer already uses this key: " : "Ten komputer już używa tego klucza: ") + PackageSignatureSpec.ShortFingerprint(backupFingerprint),
                        Caption, MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (current.Fingerprint != null &&
                    MessageBox.Show(win, PackageSignatureSpec.ReplaceKeyQuestion(current.Fingerprint, backupFingerprint, en),
                        Caption, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                    return;

                string? password = AskPassword(win, en, newPassword: false, backupFingerprint);
                if (password == null) return;

                var keys = new SigningKeyService();
                string fingerprint;
                Mouse.OverrideCursor = Cursors.Wait;
                try
                {
                    fingerprint = await Task.Run(() => keys.ImportEncryptedBackup(open.FileName, password));
                }
                finally
                {
                    Mouse.OverrideCursor = null;
                }
                MessageBox.Show(win,
                    (en ? "Key loaded: " : "Wczytano klucz: ") + PackageSignatureSpec.ShortFingerprint(fingerprint) + "\n\n" +
                    (en ? "Build the packages again to sign them with this key." : "Zbuduj paczki ponownie, żeby podpisać je tym kluczem."),
                    Caption, MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(win, (en ? "Could not load the key: " : "Nie udało się wczytać klucza: ") + Describe(ex, en),
                    Caption, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                await RefreshAsync(win);
            }
        }

        private static string Describe(Exception ex, bool en)
        {
            if (ex.Message.Contains("FTH-KEY-", StringComparison.Ordinal)) return PackageSignatureSpec.DescribeKeyError(ex.Message, en);
            if (ex is JsonException || ex is KeyNotFoundException || ex is FormatException || ex is InvalidOperationException)
                return en ? "this is not a Field TAK key backup, or the file is damaged." : "to nie jest kopia klucza Field TAK albo plik jest uszkodzony.";
            return ex.Message;
        }

        // ------------------------------------------------------------------ okno hasła

        /// <summary>Hasło kopii klucza; null — anulowano.</summary>
        /// <param name="newPassword">Zapis kopii: hasło wpisane dwa razy, co najmniej 10 znaków.</param>
        /// <param name="fingerprint">Klucz w kopii (przy wczytywaniu) — do pokazania w oknie.</param>
        private static string? AskPassword(Window? owner, bool en, bool newPassword, string? fingerprint = null)
        {
            var dlg = new Window
            {
                Title = en ? "Key backup password" : "Hasło kopii klucza",
                Owner = owner,
                WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                SizeToContent = SizeToContent.Height,
                Width = 470,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false,
                Background = TacticalConfigPanel.BrushCardBg,
                Foreground = Brushes.White
            };

            var stack = new StackPanel { Margin = new Thickness(18, 16, 18, 14) };
            stack.Children.Add(Text(newPassword
                ? (en ? "The password protects the key backup. Without it the backup cannot be loaded — store it somewhere safe. At least " + MinPasswordLength + " characters."
                      : "Hasło chroni kopię klucza. Bez niego kopii nie wczytasz — zapisz je w bezpiecznym miejscu. Co najmniej " + MinPasswordLength + " znaków.")
                : (en ? "Enter the password of the key backup " : "Wpisz hasło kopii klucza ") + PackageSignatureSpec.ShortFingerprint(fingerprint) + ".",
                12.5, Brushes.White));

            stack.Children.Add(Text(en ? "Password" : "Hasło", 11.5, TacticalConfigPanel.BrushMutedText));
            var first = PasswordInput();
            stack.Children.Add(first);
            PasswordBox? second = null;
            if (newPassword)
            {
                stack.Children.Add(Text(en ? "Repeat the password" : "Powtórz hasło", 11.5, TacticalConfigPanel.BrushMutedText));
                second = PasswordInput();
                stack.Children.Add(second);
            }
            var error = Text("", 11.5, BuilderShell.UnsavedBrush);
            error.Visibility = Visibility.Collapsed;
            stack.Children.Add(error);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            var ok = DialogButton(newPassword ? (en ? "Next" : "Dalej") : (en ? "Load key" : "Wczytaj klucz"), primary: true);
            ok.IsDefault = true;
            var cancel = DialogButton(en ? "Cancel" : "Anuluj", primary: false);
            cancel.IsCancel = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            stack.Children.Add(buttons);
            dlg.Content = stack;

            string? result = null;
            ok.Click += (_, __) =>
            {
                string? problem = null;
                if (newPassword && first.Password.Length < MinPasswordLength)
                    problem = en ? "The password must have at least " + MinPasswordLength + " characters." : "Hasło musi mieć co najmniej " + MinPasswordLength + " znaków.";
                else if (newPassword && first.Password != second!.Password)
                    problem = en ? "The passwords are different." : "Hasła są różne.";
                else if (first.Password.Length == 0)
                    problem = en ? "Enter the password." : "Wpisz hasło.";
                if (problem != null)
                {
                    error.Text = problem;
                    error.Visibility = Visibility.Visible;
                    return;
                }
                result = first.Password;
                dlg.DialogResult = true;
            };
            dlg.Loaded += (_, __) => first.Focus();
            return dlg.ShowDialog() == true ? result : null;
        }

        private static TextBlock Text(string? text, double size, Brush brush) => new TextBlock
        {
            Text = text ?? "",
            FontSize = size,
            Foreground = brush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 6)
        };

        private static PasswordBox PasswordInput() => new PasswordBox
        {
            Height = 34,
            FontSize = 13,
            Padding = new Thickness(8, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = TacticalConfigPanel.BrushInputBg,
            Foreground = Brushes.White,
            CaretBrush = Brushes.White,
            BorderBrush = TacticalConfigPanel.BrushInputBorder,
            Margin = new Thickness(0, 0, 0, 10)
        };

        private static Button DialogButton(string text, bool primary) => new Button
        {
            Content = text,
            Height = 32,
            MinWidth = 96,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(6, 0, 0, 0),
            FontWeight = FontWeights.Bold,
            Cursor = Cursors.Hand,
            Background = primary ? TacticalConfigPanel.BrushButtonAccent : TacticalConfigPanel.BrushItemBg,
            Foreground = primary ? TacticalConfigPanel.BrushDarkFg : Brushes.White,
            BorderBrush = TacticalConfigPanel.BrushAccent,
            BorderThickness = new Thickness(primary ? 0 : 1.2)
        };
    }
}
