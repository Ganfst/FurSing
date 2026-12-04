using FurSing.Core.Transcription;

namespace FurSing.Core.Tests.Transcription;

/// <summary>Qué archivos de una carpeta se transcriben y dónde queda cada proyecto.</summary>
public sealed class BatchPlanTests
{
    private static readonly string[] Extensions = [".mp3", ".wav", ".m4a", ".aac", ".flac"];
    private static readonly string Folder = Path.GetFullPath("canciones de prueba");

    private static string P(string name) => Path.Combine(Folder, name);

    private static IReadOnlyList<BatchItem> Plan(string[] names, params string[] existingProjects)
        => BatchPlan.Build(Folder, names.Select(P), Extensions, path => existingProjects.Contains(Path.GetFileName(path)));

    private static string[] Names(IEnumerable<BatchItem> plan) => plan.Select(i => Path.GetFileName(i.AudioPath)).ToArray();

    [Fact]
    public void OnlyAudioFilesDirectlyInsideTheFolderAreListed()
    {
        var files = new[] { P("a.mp3"), P("notas.txt"), P("b.fursing"), Path.Combine(Folder, "sub", "c.mp3"), Path.Combine(Folder + "x", "d.mp3"), P("e.flac") };

        var plan = BatchPlan.Build(Folder, files, Extensions, _ => false);

        Assert.Equal(["a.mp3", "e.flac"], Names(plan));
    }

    [Theory]
    [InlineData("forward")]
    [InlineData("dotdot")]
    [InlineData("trailing")]
    public void EquivalentSpellingsOfTheFolderGiveTheSamePlanWithAbsolutePaths(string spelling)
    {
        var folder = spelling switch
        {
            "forward" => Folder.Replace('\\', '/'),
            "dotdot" => Path.Combine(Folder, "sub", ".."),
            _ => Folder + Path.DirectorySeparatorChar,
        };
        var files = new[] { folder + "/a.mp3", Path.Combine(Folder, "b.mp3") };

        var plan = BatchPlan.Build(folder, files, Extensions, _ => false);

        Assert.Equal([P("a.mp3"), P("b.mp3")], plan.Select(i => i.AudioPath));
        Assert.Equal([P("a.fursing"), P("b.fursing")], plan.Select(i => i.ProjectPath));
    }

    [Fact]
    public void ARelativeFolderIsResolvedAgainstTheCurrentDirectory()
    {
        var plan = BatchPlan.Build("canciones de prueba", [P("a.mp3")], Extensions, _ => false);

        Assert.Equal([P("a.mp3")], plan.Select(i => i.AudioPath));
        Assert.True(Path.IsPathRooted(plan[0].ProjectPath));
    }

    [Fact]
    public void ExtensionsAreMatchedIgnoringCase()
        => Assert.Equal(["a.MP3", "b.Wav"], Names(Plan(["a.MP3", "b.Wav"])));

    [Fact]
    public void AFolderGivenWithATrailingSeparatorStillMatches()
    {
        var plan = BatchPlan.Build(Folder + Path.DirectorySeparatorChar, [P("a.mp3")], Extensions, _ => false);

        Assert.Single(plan);
    }

    [Fact]
    public void NamesAreSortedLikeExplorerWithNumbersByValueIgnoringCaseAndAccents()
    {
        var plan = Plan(["Song 10.mp3", "song 2.mp3", "Song 1.MP3", "Zeta.mp3", "Árbol.mp3", "beta.mp3", "02 uno.mp3", "1 dos.mp3", "10 tres.mp3"]);

        Assert.Equal(["1 dos.mp3", "02 uno.mp3", "10 tres.mp3", "Árbol.mp3", "beta.mp3", "Song 1.MP3", "song 2.mp3", "Song 10.mp3", "Zeta.mp3"], Names(plan));
    }

    [Fact]
    public void ABigNumberDoesNotOverflowTheComparison()
        => Assert.Equal(["a 99999999999999999999.mp3", "a 100000000000000000000.mp3"], Names(Plan(["a 100000000000000000000.mp3", "a 99999999999999999999.mp3"])));

    [Fact]
    public void TheProjectSitsBesideTheAudioWithTheSameNameAndTheProjectExtension()
    {
        var item = Assert.Single(Plan(["canción ñ 日本.m4a"]));

        Assert.Equal(P("canción ñ 日本.fursing"), item.ProjectPath);
        Assert.Equal((BatchItemState.Pending, BatchSkipReason.None), (item.State, item.SkipReason));
    }

    [Fact]
    public void ASongWhoseProjectAlreadyExistsIsSkippedNeverOverwritten()
    {
        var plan = Plan(["a.mp3", "b.mp3"], "a.fursing");

        Assert.Equal((BatchItemState.Skipped, BatchSkipReason.ProjectExists), (plan[0].State, plan[0].SkipReason));
        Assert.Equal(BatchItemState.Pending, plan[1].State);
    }

    [Fact]
    public void TwoAudiosWithTheSameNameTheFirstByNameIsKeptAndTheOthersAreSkipped()
    {
        var plan = Plan(["tema.wav", "tema.mp3", "TEMA.flac", "otro.mp3"]);

        Assert.Equal(["otro.mp3", "TEMA.flac", "tema.mp3", "tema.wav"], Names(plan));
        Assert.Equal(
            [BatchSkipReason.None, BatchSkipReason.None, BatchSkipReason.DuplicateName, BatchSkipReason.DuplicateName],
            plan.Select(i => i.SkipReason));
        Assert.All(plan.Where(i => i.SkipReason == BatchSkipReason.DuplicateName), i => Assert.Equal(BatchItemState.Skipped, i.State));
    }

    [Fact]
    public void DuplicatesStayDuplicatesWhenTheProjectOfTheFirstAlreadyExists()
    {
        var plan = Plan(["tema.mp3", "tema.wav"], "tema.fursing");

        Assert.Equal([BatchSkipReason.ProjectExists, BatchSkipReason.DuplicateName], plan.Select(i => i.SkipReason));
    }

    [Fact]
    public void AnEmptyFolderGivesAnEmptyPlan() => Assert.Empty(Plan([]));
}
