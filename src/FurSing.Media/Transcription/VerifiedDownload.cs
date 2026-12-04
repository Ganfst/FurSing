using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace FurSing.Media.Transcription;

/// <summary>
/// Descarga que se puede reanudar y que nunca deja con el nombre final un archivo sin comprobar:
/// escribe en <c>&lt;destino&gt;.part</c> y solo lo mueve cuando el tamaño y el SHA-256 coinciden.
/// </summary>
public static class VerifiedDownload
{
    private const int MaxRedirects = 8;
    private const int BufferSize = 81920;

    private static readonly ConcurrentDictionary<string, byte> Active = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Los redireccionamientos los sigue esta función a mano (también con un <see cref="HttpClient"/> que ya
    /// los siga), solo hacia https y conservando la cabecera <c>Range</c>. No envía ninguna cabecera propia.
    /// Un archivo que ya está en el destino y es correcto se deja como está, sin pedir nada.
    /// </summary>
    /// <exception cref="DownloadException">La descarga falló; con <see cref="DownloadFailure.Network"/> la parte descargada se conserva.</exception>
    /// <exception cref="OperationCanceledException">Se canceló; la parte descargada se conserva para el siguiente intento.</exception>
    public static async Task RunAsync(HttpClient client, string url, string destinationPath, long expectedBytes,
        string expectedSha256, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrEmpty(url);
        ArgumentException.ThrowIfNullOrEmpty(destinationPath);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedBytes);

        // La segunda descarga al mismo destino no debe tocar la parte de la primera, que tiene abierta.
        var key = Path.GetFullPath(destinationPath);
        if (!Active.TryAdd(key, 0))
            throw new DownloadException(DownloadFailure.AlreadyDownloading, "Ese archivo ya se está descargando.");

        try
        {
            await DownloadAsync(client, url, destinationPath, expectedBytes, expectedSha256, progress, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Active.TryRemove(key, out _);
        }
    }

    private static async Task DownloadAsync(HttpClient client, string url, string destinationPath, long expectedBytes,
        string expectedSha256, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        var partPath = destinationPath + ".part";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destinationPath))!);

            if (await IsVerifiedAsync(destinationPath, expectedBytes, expectedSha256, cancellationToken).ConfigureAwait(false))
                return;

            var existing = PartLength(partPath);
            if (existing > expectedBytes)
            {
                File.Delete(partPath);
                existing = 0;
            }

            if (existing < expectedBytes)
                await Transfer(client, url, partPath, existing, expectedBytes, progress, cancellationToken).ConfigureAwait(false);

            await Verify(partPath, expectedBytes, expectedSha256, cancellationToken).ConfigureAwait(false);
            File.Move(partPath, destinationPath, true);
            progress?.Report(new DownloadProgress(expectedBytes, expectedBytes));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new DownloadException(DownloadFailure.Disk, "No se pudo escribir el archivo descargado en el disco.", ex);
        }
    }

    private static async Task Transfer(HttpClient client, string url, string partPath, long existing, long expectedBytes,
        IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        using var response = await Send(client, url, existing, cancellationToken).ConfigureAwait(false);

        if (existing > 0 && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            // La parte guardada no sirve: se empieza de cero.
            File.Delete(partPath);
            await Transfer(client, url, partPath, 0, expectedBytes, progress, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!response.IsSuccessStatusCode)
            throw new DownloadException(DownloadFailure.Http, $"El servidor respondió {(int)response.StatusCode}.");

        var append = existing > 0 && response.StatusCode == HttpStatusCode.PartialContent && StartsAt(response, existing);
        var done = append ? existing : 0; // Sin rangos, llega el archivo entero y se empieza de nuevo.

        // Los errores al leer la respuesta son de red, también los IOException; solo los de escribir el archivo son de disco.
        await using var file = new FileStream(partPath, append ? FileMode.Append : FileMode.Create, FileAccess.Write,
            FileShare.None, BufferSize, true);
        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var buffer = new byte[BufferSize];
            progress?.Report(new DownloadProgress(done, expectedBytes));
            while (true)
            {
                var read = await body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (read == 0)
                    break;

                await WriteAsync(file, buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                done += read;
                if (done > expectedBytes)
                    break; // Más de lo esperado: la comprobación de tamaño lo rechaza.

                progress?.Report(new DownloadProgress(done, expectedBytes));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new DownloadException(DownloadFailure.Network, "Se cortó la descarga.", ex);
        }
    }

    private static async ValueTask WriteAsync(FileStream file, ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        try
        {
            await file.WriteAsync(data, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new DownloadException(DownloadFailure.Disk, "No se pudo escribir el archivo descargado en el disco.", ex);
        }
    }

    private static async Task<HttpResponseMessage> Send(HttpClient client, string url, long from, CancellationToken cancellationToken)
    {
        var uri = new Uri(url);
        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            if (from > 0)
                request.Headers.Range = new RangeHeaderValue(from, null);

            HttpResponseMessage response;
            try
            {
                response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                throw new DownloadException(DownloadFailure.Network, "No se pudo conectar con el servidor.", ex);
            }

            if (!IsRedirect(response.StatusCode))
                return response;

            var location = response.Headers.Location;
            response.Dispose();
            if (location is null)
                throw new DownloadException(DownloadFailure.Http, "El servidor redirigió sin decir adónde.");

            uri = location.IsAbsoluteUri ? location : new Uri(uri, location);
            if (uri.Scheme != Uri.UriSchemeHttps)
                throw new DownloadException(DownloadFailure.Http, "El servidor redirigió a una dirección que no es https.");
        }

        throw new DownloadException(DownloadFailure.Http, "Demasiados redireccionamientos.");
    }

    private static bool IsRedirect(HttpStatusCode code) =>
        code is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    private static bool StartsAt(HttpResponseMessage response, long from)
    {
        var range = response.Content.Headers.ContentRange;
        return range?.From is null || range.From == from;
    }

    private static long PartLength(string partPath)
    {
        var info = new FileInfo(partPath);
        return info.Exists ? info.Length : 0;
    }

    private static async Task<bool> IsVerifiedAsync(string path, long bytes, string sha256, CancellationToken cancellationToken)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length != bytes)
            return false;

        return string.Equals(await HashOf(path, cancellationToken).ConfigureAwait(false), sha256, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task Verify(string partPath, long bytes, string sha256, CancellationToken cancellationToken)
    {
        var length = PartLength(partPath);
        if (length != bytes)
        {
            File.Delete(partPath);
            throw new DownloadException(DownloadFailure.WrongSize, $"El archivo descargado pesa {length} bytes y se esperaban {bytes}.");
        }

        var hash = await HashOf(partPath, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(hash, sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(partPath);
            throw new DownloadException(DownloadFailure.WrongHash, "El archivo descargado no coincide con la huella esperada (SHA-256).");
        }
    }

    private static async Task<string> HashOf(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, true);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
    }
}
