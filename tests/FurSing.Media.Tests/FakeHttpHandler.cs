using System.Net;
using System.Net.Http.Headers;

namespace FurSing.Media.Tests;

/// <summary>
/// Servidor falso para las descargas: sirve un contenido (con o sin rangos), puede redirigir y puede
/// entregar el cuerpo a trozos para que una prueba actúe a mitad de la descarga. No toca la red.
/// </summary>
public sealed class FakeHttpHandler : HttpMessageHandler
{
    public const string FinalUrl = "https://example.test/files/model.bin";

    private readonly byte[] _content;

    public FakeHttpHandler(byte[] content) => _content = content;

    public bool SupportsRanges { get; init; } = true;

    /// <summary>Si no es <c>null</c>, esa dirección responde 302 hacia <see cref="RedirectTo"/>.</summary>
    public string? RedirectFrom { get; init; }

    public string? RedirectTo { get; init; }

    public HttpStatusCode? FailWith { get; init; }

    /// <summary>Tamaño de cada trozo del cuerpo.</summary>
    public int ChunkBytes { get; init; } = 1000;

    /// <summary>Se llama al entregar cada trozo, con el número de bytes ya entregados en esa respuesta.</summary>
    public Action<int>? OnChunk { get; init; }

    /// <summary>Corta la conexión (con un error de red) tras entregar tantos bytes; <c>null</c> = no corta.</summary>
    public int? BreakAfterBytes { get; init; }

    /// <summary>El corte llega como <see cref="IOException"/> sin causa interna, como el de una respuesta que termina antes de tiempo.</summary>
    public bool BreakWithIOException { get; init; }

    public List<(Uri Uri, RangeHeaderValue? Range, int HeaderCount)> Requests { get; } = [];

    public int BytesServed { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add((request.RequestUri!, request.Headers.Range, request.Headers.Count()));

        if (RedirectFrom is not null && request.RequestUri!.ToString() == RedirectFrom)
        {
            var redirect = new HttpResponseMessage(HttpStatusCode.Found);
            redirect.Headers.Location = new Uri(RedirectTo!);
            return Task.FromResult(redirect);
        }

        if (FailWith is { } status)
            return Task.FromResult(new HttpResponseMessage(status));

        var from = 0L;
        var code = HttpStatusCode.OK;
        if (SupportsRanges && request.Headers.Range?.Ranges.FirstOrDefault()?.From is { } start)
        {
            if (start >= _content.Length)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable));

            from = start;
            code = HttpStatusCode.PartialContent;
        }

        var inResponse = 0;
        var body = new ChunkStream(_content, (int)from, ChunkBytes, BreakAfterBytes, BreakWithIOException, count =>
        {
            inResponse += count;
            BytesServed += count;
            OnChunk?.Invoke(inResponse);
        });
        var response = new HttpResponseMessage(code) { Content = new StreamContent(body) };
        if (code == HttpStatusCode.PartialContent)
            response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, _content.Length - 1, _content.Length);

        return Task.FromResult(response);
    }

    private sealed class ChunkStream(byte[] content, int first, int chunk, int? breakAfter, bool ioError, Action<int> delivered) : Stream
    {
        private readonly int _start = first;
        private int _position = first;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Read(buffer.Span));
        }

        public override int Read(Span<byte> buffer)
        {
            if (breakAfter is { } limit && _position - _start >= limit)
                throw ioError ? new IOException("Conexión cortada.") : new HttpRequestException("Conexión cortada.");

            var take = Math.Min(Math.Min(chunk, buffer.Length), content.Length - _position);
            if (breakAfter is { } cut)
                take = Math.Min(take, cut - (_position - _start));

            content.AsSpan(_position, take).CopyTo(buffer);
            _position += take;
            if (take > 0)
                delivered(take);

            return take;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
