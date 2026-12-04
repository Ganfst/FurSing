using System.Runtime.InteropServices;
using NAudio.Wave;

namespace FurSing.Media;

/// <summary>Lee la duración de un audio sin cargarlo en el reproductor.</summary>
public static class AudioDuration
{
    /// <summary>Duración en milisegundos, o <c>null</c> si el archivo no se puede leer o está vacío.</summary>
    public static int? TryRead(string path)
    {
        try
        {
            using var reader = new MediaFoundationReader(path);
            var milliseconds = reader.TotalTime.TotalMilliseconds;
            return milliseconds is > 0 and <= int.MaxValue ? (int)Math.Round(milliseconds) : null;
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException
                                       or InvalidDataException or InvalidOperationException
                                       or NotSupportedException or ArgumentException)
        {
            // Un formato raro o un archivo dañado no tumba al llamador: simplemente no hay duración.
            return null;
        }
    }
}
