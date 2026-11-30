using System;
using System.IO;
using System.Linq;
using FieldTakHub.Builder.Services;
using Xunit;

namespace FieldTakHub.Builder.Tests;

/// <summary>
/// Moduł OPORD, etap 4: pliki z podziału silnika rozkazu bez wyłączonych ostrzeżeń kompilatora. Metody, które sprawdzają
/// null, mają to w podpisie i przyjmują null tak jak przedtem.
/// </summary>
[Collection("OPORD")]
public class OpordStage4Tests
{
    private static readonly string[] EngineFiles =
    {
        "BuilderI18n.cs", "SarnegDictionaryService.cs", "OpordMetocWeatherService.cs",
        "OpordModels.cs", "OpordBuilderManager.cs", "V34CleanOpordDataEngine.cs",
    };

    [Fact]
    public void FilesOfTheOrderEngineHaveNoSilencedWarnings()
    {
        foreach (string file in EngineFiles)
        {
            string code = File.ReadAllText(BuilderPath(Path.Combine("Services", file)));
            Assert.False(code.Contains("#pragma warning disable", StringComparison.Ordinal), "#pragma warning disable w " + file);
            Assert.False(code.Contains("#nullable disable", StringComparison.Ordinal), "#nullable disable w " + file);
        }
    }

    [Fact]
    public void ReadingOrdersSkipsEmptyEntriesAsBefore()
    {
        var before = OpordBuilderManager.AllModels.ToList();
        try
        {
            var kept = new OpordParagraphModel { TargetFaction = "  TEST-ETAP4  " };
            OpordBuilderManager.ReplaceModels(new OpordParagraphModel?[] { null, kept, new OpordParagraphModel { TargetFaction = "" } });
            var models = OpordBuilderManager.AllModels.ToList();
            Assert.Single(models);
            Assert.Same(kept, models[0]);
            Assert.Equal("TEST-ETAP4", kept.TargetFaction);
            Assert.NotEmpty(kept.Days);

            OpordBuilderManager.ReplaceModels(null);
            Assert.Empty(OpordBuilderManager.AllModels);
        }
        finally
        {
            OpordBuilderManager.ReplaceModels(before);
        }
    }

    [Fact]
    public void MethodsThatCheckForNullStillAcceptIt()
    {
        Assert.Equal("", SarnegDictionaryService.NormalizePolishChars(null));
        Assert.Equal(10, SarnegDictionaryService.DrawRandomSarnegWord(null).Length);
        Assert.True(V34CleanOpordDataEngine.IsGarbageFactionName(null));
        Assert.Equal("", OpordBuilderManager.MissionSentence(null));
        Assert.False(OpordBuilderManager.TranslateOpordModelToCurrentLanguage(null));
        Assert.False(OpordBuilderManager.RenameModel(null, "TEST-ETAP4"));
        OpordBuilderManager.EnsureDayShape(null);
        OpordBuilderManager.EnsureDefaultCollectionsInitialized(null);

        var copy = OpordBuilderManager.DuplicateDay(null);
        Assert.NotNull(copy.SquadRoster);
        Assert.True(copy.DayTitle.EndsWith("(kopia)", StringComparison.Ordinal) || copy.DayTitle.EndsWith("(copy)", StringComparison.Ordinal));
        var next = OpordBuilderManager.CreateNextDay(null, null);
        Assert.True(next.IncludeInExport);
        Assert.Equal(10, next.SarnegKeyWord10.Length);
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
