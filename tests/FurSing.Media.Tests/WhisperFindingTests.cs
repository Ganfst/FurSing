using FurSing.Core.Transcription;
using FurSing.Media.Transcription;

namespace FurSing.Media.Tests;

public sealed class WhisperFindingTests : IDisposable
{
    private readonly TempFolder _folder = new("buscar");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Locator_PrefersTheFolderBesideTheAppThenTheLocalFolderThenThePath()
    {
        var beside = _folder.Touch("app", "whisper", "whisper-cli.exe");
        foreach (var file in WhisperModels.Engine.Files)
            _folder.Touch("local", "engine", WhisperModels.Engine.Tag, file);
        var local = _folder.Combine("local", "engine", WhisperModels.Engine.Tag, "whisper-cli.exe");
        var onPath = _folder.Touch("bin", "whisper-cli.exe");
        var app = _folder.Combine("app");
        var localFolder = _folder.Combine("local");
        var path = _folder.Combine("bin");

        Assert.Equal(beside, WhisperLocator.Find(app, localFolder, path));
        File.Delete(beside);
        Assert.Equal(local, WhisperLocator.Find(app, localFolder, path));
        File.Delete(local);
        Assert.Equal(onPath, WhisperLocator.Find(app, localFolder, path));
        File.Delete(onPath);
        Assert.Null(WhisperLocator.Find(app, localFolder, path));
    }

    [Fact]
    public void Locator_IgnoresAHalfInstalledLocalEngineButNotTheOneBesideTheApp()
    {
        _folder.Touch("local", "engine", WhisperModels.Engine.Tag, "whisper-cli.exe");
        var beside = _folder.Touch("app", "whisper", "whisper-cli.exe");

        Assert.Null(WhisperLocator.Find(_folder.Combine("nada"), _folder.Combine("local"), null));
        Assert.Equal(beside, WhisperLocator.Find(_folder.Combine("app"), _folder.Combine("local"), null));
    }

    [Fact]
    public void Locator_IgnoresRelativeAndBrokenEntriesOfThePath()
    {
        var onPath = _folder.Touch("bin", "whisper-cli.exe");
        var path = string.Join(Path.PathSeparator, ".", "<>|\"", "", _folder.Combine("nada"), _folder.Combine("bin"));

        Assert.Equal(onPath, WhisperLocator.Find(_folder.Combine("app"), null, path));
        Assert.Null(WhisperLocator.Find(_folder.Combine("app"), null, null));
        Assert.Null(WhisperLocator.Find("", "", "  "));
    }

    [Fact]
    public void Runtime_NeedsAllFourLibraries()
    {
        var system = _folder.Combine("system32");
        Directory.CreateDirectory(system);
        Assert.False(VisualCppRuntime.IsInstalled(system));

        foreach (var file in VisualCppRuntime.RequiredFiles)
        {
            Assert.False(VisualCppRuntime.IsInstalled(system));
            _folder.Touch("system32", file);
        }

        Assert.True(VisualCppRuntime.IsInstalled(system));
        File.Delete(Path.Combine(system, "VCOMP140.dll"));
        Assert.False(VisualCppRuntime.IsInstalled(system));
        Assert.False(VisualCppRuntime.IsInstalled(""));
        Assert.False(VisualCppRuntime.IsInstalled(_folder.Combine("no-existe")));
    }

    [Fact]
    public void Runtime_ExitCodeIsTheWindowsDllNotFoundStatus()
    {
        Assert.Equal(unchecked((int)0xC0000135), VisualCppRuntime.DllNotFoundExitCode);
        Assert.Equal(4, VisualCppRuntime.RequiredFiles.Count);
    }

    [Fact]
    public void ModelStore_RequiresTheExpectedSize()
    {
        var fast = new WhisperModel(TranscriptionQuality.Fast, "a.bin", "https://x/a", 10, new string('a', 64), "small");
        var medium = new WhisperModel(TranscriptionQuality.Medium, "b.bin", "https://x/b", 20, new string('b', 64), "medium");
        var store = new WhisperModelStore(_folder.Combine("local"), [fast, medium]);

        Assert.False(store.IsInstalled(TranscriptionQuality.Fast));
        Assert.Equal(0, store.InstalledBytes);

        Directory.CreateDirectory(_folder.Combine("local", "models"));
        File.WriteAllBytes(store.PathOf(TranscriptionQuality.Fast), new byte[9]);
        Assert.False(store.IsInstalled(TranscriptionQuality.Fast));

        File.WriteAllBytes(store.PathOf(TranscriptionQuality.Fast), new byte[10]);
        File.WriteAllBytes(store.PathOf(TranscriptionQuality.Medium), new byte[20]);
        Assert.True(store.IsInstalled(TranscriptionQuality.Fast));
        Assert.Equal(30, store.InstalledBytes);
        Assert.Equal(Path.Combine(_folder.Combine("local", "models"), "a.bin"), store.PathOf(TranscriptionQuality.Fast));
    }

    [Fact]
    public void ModelStore_DeleteRemovesTheModelAndItsPartialDownload()
    {
        var fast = new WhisperModel(TranscriptionQuality.Fast, "a.bin", "https://x/a", 10, new string('a', 64), "small");
        var store = new WhisperModelStore(_folder.Combine("local"), [fast]);
        Directory.CreateDirectory(_folder.Combine("local", "models"));
        File.WriteAllBytes(store.PathOf(TranscriptionQuality.Fast), new byte[10]);
        File.WriteAllBytes(store.PathOf(TranscriptionQuality.Fast) + ".part", new byte[3]);

        Assert.True(store.Delete(TranscriptionQuality.Fast));

        Assert.False(File.Exists(store.PathOf(TranscriptionQuality.Fast)));
        Assert.False(File.Exists(store.PathOf(TranscriptionQuality.Fast) + ".part"));
        Assert.True(store.Delete(TranscriptionQuality.Fast));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.PathOf(TranscriptionQuality.Faithful));
    }

    [Fact]
    public void RecommendedThreads_IsBetweenOneAndEight()
    {
        Assert.InRange(WhisperEngine.RecommendedThreads, 1, 8);
        Assert.Equal(Math.Clamp(Environment.ProcessorCount / 2, 1, 8), WhisperEngine.RecommendedThreads);
    }
}
