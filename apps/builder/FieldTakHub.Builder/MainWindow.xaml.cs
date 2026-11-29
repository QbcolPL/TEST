using System.Windows;
using System.Windows.Controls;
using FieldTakHub.Builder.Services;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder;

/// <summary>
/// Okno główne: ekran generatora paczek z MainWindow.xaml (1. Wydarzenie, 2. Strony konfliktu, 3. Pliki wspólne,
/// po prawej „Gotowość” i „Paczki stron”). Pasek boczny, karty stron i pozostałe moduły dokłada po starcie
/// <see cref="TacticalConfigPanel.AttachToMainWindow"/>; paczki buduje CleanFactionPackageEngine przez PackageStatusView,
/// a pliki przeciągnięte na ekran rozkłada do folderu source <see cref="SourceDropView"/>.
/// </summary>
public partial class MainWindow : Window
{
    private bool _showingValidityChoice;

    public MainWindow()
    {
        InitializeComponent();
        ConfigureResponsiveWindow();
        WireValidityChoice();
        // Linie wyniku budowania i serwera Wi-Fi nie zajmują miejsca, dopóki PackageStatusView nie ma czego w nich pokazać.
        BuildResultText.Visibility = Visibility.Collapsed;
        WifiServerText.Visibility = Visibility.Collapsed;
        // Dymek przeciągania plików pokazuje się dopiero przy przeciąganiu, kopiowaniu i po nim.
        DropToast.Visibility = Visibility.Collapsed;
        SourceDropView.Attach(this);
        Loaded += (_, __) =>
        {
            TacticalConfigPanel.AttachToMainWindow(this);
            _ = PackageSigningView.RefreshAsync(this);
        };
    }

    private void ConfigureResponsiveWindow()
    {
        // WPF uses device-independent pixels. Keep the Builder inside the usable
        // work area on Full HD and high-DPI displays instead of forcing a window
        // that is too large for the desktop.
        var work = SystemParameters.WorkArea;
        var targetWidth = Math.Min(1510, work.Width * 0.94);
        var targetHeight = Math.Min(1000, work.Height * 0.96);
        Width = Math.Max(Math.Min(targetWidth, work.Width), MinWidth);
        Height = Math.Max(Math.Min(targetHeight, work.Height), MinHeight);
        MaxWidth = work.Width;
        MaxHeight = work.Height;
    }

    // ── 1. Wydarzenie: ważność paczek ──
    // Przyciski „bez limitu”, „24 h”, „48 h” wpisują liczbę godzin do PackageExpiryBox; „własna” odsłania to pole.
    // Zmianę pola zapisuje w projekcie TacticalConfigPanel (HookPackageValidityBox).

    private void WireValidityChoice()
    {
        ValidityUnlimitedButton.Checked += (_, __) => ChooseValidity(ValidityChoice.Unlimited);
        Validity24Button.Checked += (_, __) => ChooseValidity(ValidityChoice.Hours24);
        Validity48Button.Checked += (_, __) => ChooseValidity(ValidityChoice.Hours48);
        ValidityCustomButton.Checked += (_, __) => ChooseValidity(ValidityChoice.Custom);
        PackageExpiryBox.TextChanged += (_, __) =>
        {
            // Wartość z projektu albo sesji: zaznacz pasujący przycisk. Wpisywanie własnej liczby nie przełącza przycisków.
            if (!PackageExpiryBox.IsKeyboardFocusWithin) ShowValidityChoice(ValidityChoiceSpec.FromText(PackageExpiryBox.Text));
            PackageStatusView.UpdateBuildCaption(this);
        };
        ShowValidityChoice(ValidityChoiceSpec.FromText(PackageExpiryBox.Text));
    }

    private void ChooseValidity(ValidityChoice choice)
    {
        if (_showingValidityChoice) return;
        ValidityCustomPanel.Visibility = choice == ValidityChoice.Custom ? Visibility.Visible : Visibility.Collapsed;
        switch (choice)
        {
            case ValidityChoice.Unlimited: PackageExpiryBox.Text = "0"; break;
            case ValidityChoice.Hours24: PackageExpiryBox.Text = "24"; break;
            case ValidityChoice.Hours48: PackageExpiryBox.Text = "48"; break;
            default:
                PackageExpiryBox.Focus();
                PackageExpiryBox.SelectAll();
                break;
        }
    }

    private void ShowValidityChoice(ValidityChoice choice)
    {
        _showingValidityChoice = true;
        try
        {
            RadioButton selected = choice switch
            {
                ValidityChoice.Unlimited => ValidityUnlimitedButton,
                ValidityChoice.Hours24 => Validity24Button,
                ValidityChoice.Hours48 => Validity48Button,
                _ => ValidityCustomButton
            };
            selected.IsChecked = true;
            ValidityCustomPanel.Visibility = choice == ValidityChoice.Custom ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _showingValidityChoice = false;
        }
    }

    // ── 3. Pliki wspólne ──
    private void OpenSourceFolder_Click(object sender, RoutedEventArgs e) => PackageStatusView.OpenSourceFolder(this);

    // ── Gotowość: budowanie paczek wszystkich stron i kopia klucza podpisu (plik .fthkey chroniony hasłem) ──
    private void BuildAll_Click(object sender, RoutedEventArgs e) => _ = PackageStatusView.BuildAllAsync(this);
    private void SaveSigningKeyBackup_Click(object sender, RoutedEventArgs e) => PackageSigningView.SaveBackup(this);
    private void ReadSigningKeyBackup_Click(object sender, RoutedEventArgs e) => PackageSigningView.ReadBackup(this);

    // ── Paczki stron: folder out\ (bez paczek — tworzony obok folderu source) ──
    private void OpenPackagesFolder_Click(object sender, RoutedEventArgs e) => PackageStatusView.OpenPackagesFolder(this);
}
