using FurSing.Media.Export;

namespace FurSing.Media.Tests;

public sealed class FfmpegLocatorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "fursing-loc-" + Guid.NewGuid().ToString("N"));

    public FfmpegLocatorTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, true);

    private string Touch(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
        return path;
    }

    [Fact]
    public void PrefersFfmpegFolderNextToApp()
    {
        var inFolder = Touch("app", "ffmpeg", "ffmpeg.exe");
        Touch("app", "ffmpeg.exe");
        var onPath = Touch("bin", "ffmpeg.exe");

        Assert.Equal(inFolder, FfmpegLocator.Find(Path.Combine(_root, "app"), Path.Combine(_root, "bin")));
        Assert.NotNull(onPath);
    }

    [Fact]
    public void FindsBesideExecutable()
    {
        var beside = Touch("app", "ffmpeg.exe");
        Assert.Equal(beside, FfmpegLocator.Find(Path.Combine(_root, "app"), null));
    }

    [Fact]
    public void FallsBackToFirstOnPath()
    {
        Directory.CreateDirectory(Path.Combine(_root, "empty"));
        var first = Touch("one", "ffmpeg.exe");
        Touch("two", "ffmpeg.exe");
        var fakePath = string.Join(Path.PathSeparator, Path.Combine(_root, "empty"), Path.Combine(_root, "one"), Path.Combine(_root, "two"));

        Assert.Equal(first, FfmpegLocator.Find(Path.Combine(_root, "app"), fakePath));
    }

    [Fact]
    public void ReturnsNullWhenNothing()
    {
        Assert.Null(FfmpegLocator.Find(Path.Combine(_root, "app"), Path.Combine(_root, "nada")));
        Assert.Null(FfmpegLocator.Find(Path.Combine(_root, "app"), null));
    }

    [Fact]
    public void RelativePathEntries_AreIgnored()
    {
        var planted = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
        File.WriteAllText(planted, "");
        try
        {
            Assert.Null(FfmpegLocator.Find(Path.Combine(_root, "app"), "."));
        }
        finally
        {
            File.Delete(planted);
        }
    }

    [Fact]
    public void ResultFromPathIsAFullPath()
    {
        var onPath = Touch("bin", "ffmpeg.exe");
        var found = FfmpegLocator.Find(Path.Combine(_root, "app"), Path.Combine(_root, "bin", "..", "bin"));

        Assert.NotNull(found);
        Assert.True(Path.IsPathRooted(found));
        Assert.Equal(onPath, found);
    }

    [FfmpegFact]
    public async Task ChooseVideoEncoder_CancelledByCaller_Throws()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            FfmpegLocator.ChooseVideoEncoderAsync(FfmpegFactAttribute.FfmpegPath!, cts.Token));
    }

    [FfmpegFact]
    public async Task ChooseVideoEncoder_ReturnsAnEncoderForRealFfmpeg()
    {
        var encoder = await FfmpegLocator.ChooseVideoEncoderAsync(FfmpegFactAttribute.FfmpegPath!, CancellationToken.None);
        Assert.Contains(encoder, new string?[] { "libx264", "h264_mf" });
    }

    [Fact]
    public async Task ChooseVideoEncoder_MissingExecutable_ReturnsNull()
    {
        Assert.Null(await FfmpegLocator.ChooseVideoEncoderAsync(Path.Combine(_root, "no.exe"), CancellationToken.None));
    }
}
