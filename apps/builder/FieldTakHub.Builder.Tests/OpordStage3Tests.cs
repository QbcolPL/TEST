using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FieldTakHub.Builder.Services;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Moduł OPORD, etap 3: dawny plik BuilderLocalizationAndOpordEngine.cs podzielony na pliki tematyczne — tłumaczenia
/// okna, klucze SARNEG, pogoda, modele rozkazu, rozkazy stron w pamięci i przejście na ekran rozkazu. Kod przeniesiony
/// bez zmian: te same klasy w tej samej przestrzeni nazw, więc działanie sprawdzają dalej testy etapów 1 i 2.
/// </summary>
public class OpordStage3Tests
{
    private const string OldEngine = "BuilderLocalizationAndOpordEngine";

    // Plik w Services → klasy, które w nim leżą (i tylko one).
    private static readonly (string File, Type[] Types)[] Topics =
    {
        ("BuilderI18n.cs", new[] { typeof(BuilderI18n) }),
        ("SarnegDictionaryService.cs", new[] { typeof(SarnegDictionaryService) }),
        ("OpordMetocWeatherService.cs", new[] { typeof(OpordMetocWeatherService) }),
        ("OpordModels.cs", new[]
        {
            typeof(OpordRosterRow), typeof(OpordRoleDefinitionRow), typeof(OpordCodewordRow), typeof(OpordChannelRow),
            typeof(OpordDayPlanModel), typeof(OpordParagraphModel),
            // FRAGO zapisuje się razem z rozkazem (OpordParagraphModel.Frago, opord.json w paczce) — to też modele rozkazu.
            typeof(OpordFragoModel), typeof(OpordFragoChange),
        }),
        ("OpordBuilderManager.cs", new[] { typeof(OpordBuilderManager) }),
        ("V34CleanOpordDataEngine.cs", new[] { typeof(V34CleanOpordDataEngine) }),
    };

    private static readonly Regex Declaration = new Regex(
        @"^[ \t]*(?:(?:public|internal|private|protected|static|sealed|partial|abstract|readonly|file)\s+)*(?:class|record|struct|enum|interface)\s+([A-Za-z_]\w*)",
        RegexOptions.Multiline);

    [Fact]
    public void TheOldEngineFileIsGoneAndNothingPointsToIt()
    {
        Assert.False(File.Exists(BuilderPath(Path.Combine("Services", OldEngine + ".cs"))));
        foreach (string file in BuilderSources())
            Assert.False(File.ReadAllText(file).Contains(OldEngine, StringComparison.Ordinal), OldEngine + " w " + Path.GetFileName(file));
    }

    [Fact]
    public void EachClassLivesInTheFileOfItsTopic()
    {
        foreach (var (file, types) in Topics)
        {
            string path = BuilderPath(Path.Combine("Services", file));
            Assert.True(File.Exists(path), file);
            var declared = Declaration.Matches(File.ReadAllText(path)).Select(m => m.Groups[1].Value).OrderBy(n => n, StringComparer.Ordinal).ToList();
            Assert.Equal(types.Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal).ToList(), declared);
            // Ta sama przestrzeń nazw co przed podziałem — reszta Buildera woła te klasy bez zmian.
            foreach (var type in types)
                Assert.Equal("FieldTakHub.Builder.Services", type.Namespace);
        }
    }

    [Theory]
    [InlineData("OpordModels.cs")]
    [InlineData("SarnegDictionaryService.cs")]
    [InlineData("OpordMetocWeatherService.cs")]
    public void ModelsSarnegAndWeatherNeedNoWindow(string file)
    {
        // Bez WPF — z kluczy SARNEG korzystają też reguły ekranu bez WPF (Services/Shell).
        string code = File.ReadAllText(BuilderPath(Path.Combine("Services", file)));
        Assert.DoesNotContain("using System.Windows", code);
    }

    [Fact]
    public void OnlyTheWeatherGoesToTheInternetFromTheOrderModule()
    {
        var files = Directory.EnumerateFiles(BuilderPath("Services"), "Opord*.cs", SearchOption.TopDirectoryOnly)
            .Concat(new[]
            {
                BuilderPath(Path.Combine("Services", "SarnegDictionaryService.cs")),
                BuilderPath(Path.Combine("Services", "V34CleanOpordDataEngine.cs")),
                BuilderPath(Path.Combine("Services", "Shell", "OpordScreenSpec.cs")),
            });
        var online = files
            .Where(f => new[] { "HttpClient", "WebClient", "WebRequest" }.Any(w => File.ReadAllText(f).Contains(w, StringComparison.Ordinal)))
            .Select(f => Path.GetFileName(f))
            .ToList();
        Assert.Equal(new List<string> { "OpordMetocWeatherService.cs" }, online);
    }

    private static IEnumerable<string> BuilderSources() =>
        Directory.EnumerateFiles(BuilderPath("Services"), "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(BuilderPath(""), "*.cs", SearchOption.TopDirectoryOnly))
            .Concat(Directory.EnumerateFiles(BuilderPath(""), "*.xaml", SearchOption.TopDirectoryOnly));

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
