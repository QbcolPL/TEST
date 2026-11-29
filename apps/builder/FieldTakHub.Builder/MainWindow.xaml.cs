using System.Windows;
using FieldTakHub.Builder.Services;

namespace FieldTakHub.Builder;

/// <summary>
/// Okno główne: ekran generatora paczek z MainWindow.xaml (nagłówek, wydarzenie, miejsce na strony konfliktu,
/// status, ostatnie paczki i podpis paczek). Pasek boczny, karty stron i pozostałe moduły dokłada po starcie
/// <see cref="TacticalConfigPanel.AttachToMainWindow"/>; paczki buduje CleanFactionPackageEngine.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ConfigureResponsiveWindow();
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

    // Szybkie przyciski ważności paczek. Zmianę pola zapisuje w projekcie TacticalConfigPanel (HookPackageValidityBox).
    private void SetIndefinite0_Click(object sender, RoutedEventArgs e) => PackageExpiryBox.Text = "0";
    private void SetPackage6_Click(object sender, RoutedEventArgs e) => PackageExpiryBox.Text = "6";
    private void SetPackage24_Click(object sender, RoutedEventArgs e) => PackageExpiryBox.Text = "24";
    private void SetPackage48_Click(object sender, RoutedEventArgs e) => PackageExpiryBox.Text = "48";

    // Karta „Ostatnie paczki .ftak”: folder ostatniej paczki (bez paczek — out\ obok folderu source).
    private void OpenPackagesFolder_Click(object sender, RoutedEventArgs e) => PackageStatusView.OpenPackagesFolder(this);

    // Karta „Podpis paczek”: kopia klucza podpisu (plik .fthkey chroniony hasłem) i wczytanie klucza z innego komputera.
    private void SaveSigningKeyBackup_Click(object sender, RoutedEventArgs e) => PackageSigningView.SaveBackup(this);
    private void ReadSigningKeyBackup_Click(object sender, RoutedEventArgs e) => PackageSigningView.ReadBackup(this);
}
