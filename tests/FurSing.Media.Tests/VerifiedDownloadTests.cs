using System.Net;
using System.Security.Cryptography;
using FurSing.Media.Transcription;

namespace FurSing.Media.Tests;

public sealed class VerifiedDownloadTests : IDisposable
{
    private const string Url = FakeHttpHandler.FinalUrl;

    private readonly TempFolder _folder = new("descarga");
    private readonly byte[] _content = Enumerable.Range(0, 10_000).Select(i => (byte)(i * 31 % 251)).ToArray();

    public void Dispose() => _folder.Dispose();

    private string Destination => _folder.Combine("models", "model.bin");

    private static string Sha(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private Task Run(FakeHttpHandler handler, IProgress<DownloadProgress>? progress = null, CancellationToken token = default,
        long? bytes = null)
    {
        using var client = new HttpClient(handler);
        return VerifiedDownload.RunAsync(client, Url, Destination, bytes ?? _content.Length, Sha(_content), progress, token);
    }

    private sealed class Recorder : IProgress<DownloadProgress>
    {
        public List<DownloadProgress> Items { get; } = [];

        public void Report(DownloadProgress value) => Items.Add(value);
    }

    private void WritePart(byte[] data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Destination)!);
        File.WriteAllBytes(Destination + ".part", data);
    }

    [Fact]
    public async Task FreshDownload_WritesVerifiedFileAndReportsProgress()
    {
        var handler = new FakeHttpHandler(_content);
        var recorder = new Recorder();

        await Run(handler, recorder);

        Assert.Equal(_content, await File.ReadAllBytesAsync(Destination));
        Assert.False(File.Exists(Destination + ".part"));
        Assert.Single(handler.Requests);
        Assert.Equal(0, handler.Requests[0].HeaderCount);
        Assert.Null(handler.Requests[0].Range);
        Assert.Equal(new DownloadProgress(_content.Length, _content.Length), recorder.Items[^1]);
        Assert.All(recorder.Items, item => Assert.Equal(_content.Length, item.TotalBytes));
        Assert.Equal(recorder.Items.Select(item => item.BytesDone).Order(), recorder.Items.Select(item => item.BytesDone));
    }

    [Fact]
    public async Task PartialFile_IsResumedWithARangeRequest()
    {
        WritePart(_content[..4000]);
        var handler = new FakeHttpHandler(_content);

        await Run(handler);

        Assert.Equal(4000, handler.Requests[0].Range!.Ranges.Single().From);
        Assert.Equal(6000, handler.BytesServed);
        Assert.Equal(_content, await File.ReadAllBytesAsync(Destination));
        Assert.False(File.Exists(Destination + ".part"));
    }

    [Fact]
    public async Task ServerWithoutRanges_StartsOver()
    {
        WritePart(_content[..4000]);
        var handler = new FakeHttpHandler(_content) { SupportsRanges = false };

        await Run(handler);

        Assert.Equal(_content.Length, handler.BytesServed);
        Assert.Equal(_content, await File.ReadAllBytesAsync(Destination));
    }

    [Fact]
    public async Task PartialFileLargerThanExpected_IsDiscarded()
    {
        WritePart(new byte[_content.Length + 50]);
        var handler = new FakeHttpHandler(_content);

        await Run(handler);

        Assert.Null(handler.Requests[0].Range);
        Assert.Equal(_content, await File.ReadAllBytesAsync(Destination));
    }

    [Fact]
    public async Task CorruptPartialFileOfTheExactSize_IsRejectedByTheHash()
    {
        WritePart([.. _content[..9999], 0]);
        var handler = new FakeHttpHandler(_content);

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Run(handler));

        Assert.Equal(DownloadFailure.WrongHash, ex.Reason);
        Assert.False(File.Exists(Destination + ".part"));
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public async Task Redirect_IsFollowed()
    {
        var handler = new FakeHttpHandler(_content) { RedirectFrom = Url, RedirectTo = "https://cdn.example.test/blob/abc" };

        await Run(handler);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("cdn.example.test", handler.Requests[1].Uri.Host);
        Assert.Equal(_content, await File.ReadAllBytesAsync(Destination));
    }

    [Fact]
    public async Task RedirectToPlainHttp_IsRefused()
    {
        var handler = new FakeHttpHandler(_content) { RedirectFrom = Url, RedirectTo = "http://cdn.example.test/blob/abc" };

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Run(handler));

        Assert.Equal(DownloadFailure.Http, ex.Reason);
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public async Task WrongSize_DeletesPartialAndFails()
    {
        var handler = new FakeHttpHandler(_content[..9000]);

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Run(handler));

        Assert.Equal(DownloadFailure.WrongSize, ex.Reason);
        Assert.False(File.Exists(Destination + ".part"));
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public async Task WrongHash_DeletesPartialAndFails()
    {
        var other = _content.ToArray();
        other[5000] ^= 0xFF;
        var handler = new FakeHttpHandler(other);

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Run(handler));

        Assert.Equal(DownloadFailure.WrongHash, ex.Reason);
        Assert.False(File.Exists(Destination + ".part"));
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public async Task HttpError_FailsWithoutFiles()
    {
        var handler = new FakeHttpHandler(_content) { FailWith = HttpStatusCode.NotFound };

        var ex = await Assert.ThrowsAsync<DownloadException>(() => Run(handler));

        Assert.Equal(DownloadFailure.Http, ex.Reason);
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public async Task ConnectionCutByAnIOExceptionMidBody_IsANetworkFailureAndKeepsThePartialFile()
    {
        var ex = await Assert.ThrowsAsync<DownloadException>(
            () => Run(new FakeHttpHandler(_content) { BreakAfterBytes = 3000, BreakWithIOException = true }));

        Assert.Equal(DownloadFailure.Network, ex.Reason);
        Assert.Equal(3000, new FileInfo(Destination + ".part").Length);
    }

    [Fact]
    public async Task FailureOpeningThePartialFileForWriting_IsADiskFailureAndKeepsIt()
    {
        WritePart(_content[..2000]);
        var partPath = Destination + ".part";

        // Con la parte bloqueada por otro programa, abrirla para añadir falla en el disco, no en la red.
        using (new FileStream(partPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var ex = await Assert.ThrowsAsync<DownloadException>(() => Run(new FakeHttpHandler(_content)));

            Assert.Equal(DownloadFailure.Disk, ex.Reason);
        }

        Assert.Equal(2000, new FileInfo(partPath).Length);
    }

    [Fact]
    public async Task SecondDownloadToTheSameDestination_IsRefusedWithItsOwnReasonAndTheFirstFinishes()
    {
        Task? second = null;
        var handler = new FakeHttpHandler(_content)
        {
            OnChunk = delivered =>
            {
                if (delivered == 1000)
                    second = Run(new FakeHttpHandler(_content));
            },
        };

        await Run(handler);

        var ex = await Assert.ThrowsAsync<DownloadException>(() => second!);
        Assert.Equal(DownloadFailure.AlreadyDownloading, ex.Reason);
        Assert.Equal(_content, await File.ReadAllBytesAsync(Destination));
        Assert.False(File.Exists(Destination + ".part"));
    }

    [Fact]
    public async Task ConnectionCut_KeepsThePartialFileAndTheNextAttemptResumes()
    {
        var ex = await Assert.ThrowsAsync<DownloadException>(() => Run(new FakeHttpHandler(_content) { BreakAfterBytes = 3000 }));

        Assert.Equal(DownloadFailure.Network, ex.Reason);
        Assert.Equal(3000, new FileInfo(Destination + ".part").Length);
        Assert.False(File.Exists(Destination));

        var handler = new FakeHttpHandler(_content);
        await Run(handler);

        Assert.Equal(3000, handler.Requests[0].Range!.Ranges.Single().From);
        Assert.Equal(_content, await File.ReadAllBytesAsync(Destination));
    }

    [Fact]
    public async Task CancelHalfWay_KeepsThePartialFileAndTheNextAttemptResumes()
    {
        using var cts = new CancellationTokenSource();
        var first = new FakeHttpHandler(_content) { OnChunk = delivered => { if (delivered >= 5000) cts.Cancel(); } };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(first, token: cts.Token));

        var kept = new FileInfo(Destination + ".part");
        Assert.True(kept.Exists);
        Assert.InRange(kept.Length, 1, _content.Length - 1);
        Assert.False(File.Exists(Destination));

        var second = new FakeHttpHandler(_content);
        await Run(second);

        Assert.Equal(kept.Length, second.Requests[0].Range!.Ranges.Single().From);
        Assert.Equal(_content, await File.ReadAllBytesAsync(Destination));
    }

    [Fact]
    public async Task ExistingVerifiedDestination_IsLeftAloneWithoutAnyRequest()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Destination)!);
        await File.WriteAllBytesAsync(Destination, _content);
        var handler = new FakeHttpHandler(_content);

        await Run(handler);

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ExistingWrongDestination_IsReplacedOnlyAfterVerification()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Destination)!);
        await File.WriteAllBytesAsync(Destination, [1, 2, 3]);
        var bad = _content.ToArray();
        bad[0] ^= 1;

        await Assert.ThrowsAsync<DownloadException>(() => Run(new FakeHttpHandler(bad)));
        Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(Destination));

        await Run(new FakeHttpHandler(_content));
        Assert.Equal(_content, await File.ReadAllBytesAsync(Destination));
    }
}
