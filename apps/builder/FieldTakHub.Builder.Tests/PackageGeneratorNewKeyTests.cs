using System;
using System.IO;
using FieldTakHub.Builder.Services.Shell;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// „🎲 Nowy klucz” w karcie strony. Przycisk zmieniał klucz, ale karta wyglądała potem tak samo (klucz widać tylko pod
/// „zmień”, a znacznik „klucz prywatny” się nie zmienia), więc sprawiał wrażenie zepsutego. Teraz pyta przed zastąpieniem
/// klucza prywatnego, pod kanałem pokazuje odcisk nowego klucza i co zrobić dalej, a przy kanale z linku jest nieaktywny.
/// </summary>
public class PackageGeneratorNewKeyTests
{
    private const string Aes256Zeros = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";
    private const string Aes256Ones = "AQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQEBAQE=";
    private const string Aes128Zeros = "AAAAAAAAAAAAAAAAAAAAAA==";

    [Fact]
    public void FingerprintIsShortAndDifferentForEveryKey()
    {
        // Pierwsze 4 bajty SHA-256 klucza.
        Assert.Equal("6668-7AAD", ChannelKeySpec.Fingerprint(Aes256Zeros));
        Assert.Equal("72CD-6E84", ChannelKeySpec.Fingerprint(Aes256Ones));
        Assert.Equal("3747-08FF", ChannelKeySpec.Fingerprint(Aes128Zeros));
        Assert.Equal("6668-7AAD", ChannelKeySpec.Fingerprint("  " + Aes256Zeros + " "));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AQ==")]           // publiczny klucz domyślny Meshtastic
    [InlineData("AAAAAAAAAAA=")]   // 8 B — zła długość
    [InlineData("to nie Base64!")]
    public void OnlyPrivateKeysHaveAFingerprint(string? key)
    {
        Assert.Null(ChannelKeySpec.Fingerprint(key));
    }

    [Fact]
    public void TheCardSaysTheKeyIsNewAndWhatToDoNext()
    {
        string pl = FactionCardSpec.NewKeyNote("6668-7AAD", english: false);
        Assert.Contains("odcisk 6668-7AAD", pl);
        Assert.Contains("Zbuduj i rozdaj paczkę tej strony ponownie", pl);
        Assert.Contains("fingerprint 6668-7AAD", FactionCardSpec.NewKeyNote("6668-7AAD", english: true));
        Assert.DoesNotContain("odcisk", FactionCardSpec.NewKeyNote(null, english: false));

        Assert.Contains("OPFOR", FactionCardSpec.NewKeyQuestion(" OPFOR ", english: false));
        Assert.Contains("przestaną słyszeć ten kanał", FactionCardSpec.NewKeyQuestion("OPFOR", english: false));
        Assert.Contains("stop hearing this channel", FactionCardSpec.NewKeyQuestion("OPFOR", english: true));

        Assert.Contains("usuń link", FactionCardSpec.NewKeyToolTip(channelFromLink: true, english: false));
        Assert.Contains("AES-256", FactionCardSpec.NewKeyToolTip(channelFromLink: false, english: false));
    }

    [Fact]
    public void TheButtonAsksBeforeReplacingAPrivateKeyAndShowsTheNewOne()
    {
        string cards = File.ReadAllText(BuilderPath(Path.Combine("Services", "TacticalConfigPanel.FactionCards.cs")));
        int start = cards.IndexOf("newKeyBtn.Click +=", StringComparison.Ordinal);
        Assert.True(start > 0);
        int end = cards.IndexOf("AddCardRow(", start, StringComparison.Ordinal);
        Assert.True(end > start);
        string click = cards.Substring(start, end - start);

        // Pytanie tylko wtedy, gdy jest co stracić, domyślnie „Nie”.
        Assert.Contains("ChannelKeySpec.IsPrivate(fac.Psk)", click);
        Assert.Contains("MessageBoxResult.No", click);
        Assert.True(click.IndexOf("MessageBoxResult.No", StringComparison.Ordinal) < click.IndexOf("GenerateRandomBase64Psk()", StringComparison.Ordinal));
        // Po zmianie karta mówi, że klucz jest nowy.
        Assert.Contains("ShowNote(keyCheck, FactionCardSpec.NewKeyNote(ChannelKeySpec.Fingerprint(fac.Psk)", click);

        // Kanał z linku ma klucz w linku — przycisk nieaktywny z wyjaśnieniem w podpowiedzi.
        Assert.Contains("newKeyBtn.IsEnabled = !fromLink;", cards);
        Assert.Contains("ToolTipService.SetShowOnDisabled(newKeyBtn, true);", cards);
    }

    private static string BuilderPath(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            string builder = Path.Combine(dir.FullName, "FieldTakHub.Builder");
            if (File.Exists(Path.Combine(builder, "MainWindow.xaml")))
                return Path.Combine(builder, relative);
        }
        throw new InvalidOperationException("Nie znaleziono folderu FieldTakHub.Builder nad " + AppContext.BaseDirectory);
    }
}
