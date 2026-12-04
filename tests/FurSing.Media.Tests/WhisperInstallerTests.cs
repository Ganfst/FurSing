using System.IO.Compression;
using System.Security.Cryptography;
using FurSing.Core.Transcription;
using FurSing.Media.Transcription;

namespace FurSing.Media.Tests;

public sealed class WhisperInstallerTests : IDisposable
{
    private const string Url = "https://example.test/engine.zip";

    private readonly TempFolder _folder = new("instalador");

    public void Dispose() => _folder.Dispose();

    private string Local => _folder.Combine("local");

    private static byte[] MakeZip(params (string Name, string Text)[] entries)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            foreach (var (name, text) in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(text);
            }
        }

        return stream.ToArray();
    }

    private static WhisperEnginePackage PackageOf(byte[] zip) => new("t1", "engine.zip", Url, zip.Length,
        Convert.ToHexStringLower(SHA256.HashData(zip)), "Release/", ["whisper-cli.exe", "ggml.dll"]);

    private Task Install(byte[] zip, WhisperEnginePackage? package = null)
    {
        var client = new HttpClient(new FakeHttpHandler(zip));
        return WhisperInstaller.InstallEngineAsync(client, Local, package ?? PackageOf(zip), null, CancellationToken.None);
    }

    [Fact]
    public async Task ExtractsOnlyTheListedFilesAndIgnoresTheRest()
    {
        var zip = MakeZip(("Release/whisper-cli.exe", "cli"), ("Release/ggml.dll", "ggml"), ("Release/llama.dll", "extra"),
            ("Release/sub/x.dll", "extra"), ("readme.txt", "extra"));

        await Install(zip);

        var target = Path.Combine(Local, "engine", "t1");
        Assert.Equal(["ggml.dll", "whisper-cli.exe"], Directory.GetFiles(target).Select(Path.GetFileName).Order());
        Assert.Equal("cli", File.ReadAllText(Path.Combine(target, "whisper-cli.exe")));
        Assert.Empty(Directory.GetFiles(Path.Combine(Local, "engine")));
    }

    [Fact]
    public async Task FailedExtraction_LeavesNoEngineFolderNorStagingFolder()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("Release/whisper-cli.exe").Open()))
                writer.Write("cli");
            using var big = zip.CreateEntry("Release/ggml.dll", CompressionLevel.Optimal).Open();
            big.Write(new byte[65 * 1024 * 1024]);
        }

        var bytes = stream.ToArray();

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Install(bytes));

        Assert.Equal(DownloadFailure.BadArchive, ex.Reason);
        Assert.Empty(Directory.GetDirectories(Path.Combine(Local, "engine")));
    }

    [Fact]
    public async Task ReinstallingOverAnExistingEngineReplacesTheFiles()
    {
        var zip = MakeZip(("Release/whisper-cli.exe", "nuevo"), ("Release/ggml.dll", "ggml"));
        var target = Path.Combine(Local, "engine", "t1");
        Directory.CreateDirectory(target);
        await File.WriteAllTextAsync(Path.Combine(target, "whisper-cli.exe"), "viejo");

        await Install(zip);

        Assert.Equal("nuevo", File.ReadAllText(Path.Combine(target, "whisper-cli.exe")));
    }

    [Fact]
    public async Task EntryWithDotDot_IsRefusedAndNothingIsWrittenOutside()
    {
        var zip = MakeZip(("Release/whisper-cli.exe", "cli"), ("Release/ggml.dll", "ggml"), ("Release/../../evil.dll", "malo"));

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Install(zip));

        Assert.Equal(DownloadFailure.BadArchive, ex.Reason);
        Assert.False(File.Exists(Path.Combine(Local, "evil.dll")));
        Assert.False(File.Exists(Path.Combine(Local, "engine", "evil.dll")));
        Assert.False(Directory.Exists(Path.Combine(Local, "engine", "t1")));
    }

    [Fact]
    public async Task EntryWithBackslashOrDriveLetter_IsRefused()
    {
        foreach (var name in new[] { "Release\\..\\evil.dll", "C:/evil.dll", "/evil.dll" })
        {
            var zip = MakeZip(("Release/whisper-cli.exe", "cli"), ("Release/ggml.dll", "ggml"), (name, "malo"));

            var ex = await Assert.ThrowsAsync<DownloadException>(() => Install(zip));

            Assert.Equal(DownloadFailure.BadArchive, ex.Reason);
        }
    }

    [Fact]
    public async Task MissingFile_IsReportedByName()
    {
        var zip = MakeZip(("Release/whisper-cli.exe", "cli"));

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Install(zip));

        Assert.Equal(DownloadFailure.MissingFile, ex.Reason);
        Assert.Contains("ggml.dll", ex.Message);
        Assert.False(File.Exists(Path.Combine(Local, "engine", "t1", "whisper-cli.exe")));
    }

    [Fact]
    public async Task NamesAreMatchedExactly()
    {
        var zip = MakeZip(("release/whisper-cli.exe", "cli"), ("release/ggml.dll", "ggml"));

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Install(zip));

        Assert.Equal(DownloadFailure.MissingFile, ex.Reason);
    }

    [Fact]
    public async Task NotAZip_IsReportedAsBadArchive()
    {
        var junk = "esto no es un zip"u8.ToArray();

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Install(junk));

        Assert.Equal(DownloadFailure.BadArchive, ex.Reason);
    }

    [Fact]
    public async Task WrongHashOfTheArchive_IsRefusedBeforeOpeningIt()
    {
        var zip = MakeZip(("Release/whisper-cli.exe", "cli"), ("Release/ggml.dll", "ggml"));
        var package = PackageOf(zip) with { Sha256 = new string('0', 64) };

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Install(zip, package));

        Assert.Equal(DownloadFailure.WrongHash, ex.Reason);
        Assert.False(Directory.Exists(Path.Combine(Local, "engine", "t1")));
    }

    [Fact]
    public async Task Model_IsDownloadedIntoTheModelsFolderAndRecognisedByTheStore()
    {
        var content = Enumerable.Range(0, 5000).Select(i => (byte)(i % 200)).ToArray();
        var model = new WhisperModel(TranscriptionQuality.Fast, "ggml-prueba.bin", Url, content.Length,
            Convert.ToHexStringLower(SHA256.HashData(content)), "small");
        var client = new HttpClient(new FakeHttpHandler(content));

        await WhisperInstaller.InstallModelAsync(client, Local, model, null, CancellationToken.None);

        Assert.Equal(content, await File.ReadAllBytesAsync(Path.Combine(Local, "models", "ggml-prueba.bin")));
        var store = new WhisperModelStore(Local, [model]);
        Assert.True(store.IsInstalled(TranscriptionQuality.Fast));
        Assert.Equal(content.Length, store.InstalledBytes);
    }
}
