using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FurSing.App.Services;

/// <summary>
/// Datos que acompañan a una copia de seguridad (<c>autosave-{id}.json</c>): quién la escribió, de qué
/// archivo viene y cuándo.
/// </summary>
/// <param name="ProcessId">Proceso de FurSing que la escribió.</param>
/// <param name="OriginalPath">Archivo del proyecto en ese momento, o <c>null</c> si aún no tenía.</param>
/// <param name="SavedAt">Instante en UTC, en formato de ida y vuelta («O»).</param>
internal sealed record AutosaveSidecar(int ProcessId, string? OriginalPath, string SavedAt)
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static AutosaveSidecar Create(string? originalPath) =>
        new(Environment.ProcessId, originalPath, DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));

    /// <summary>El instante guardado en UTC, o <c>null</c> si el texto no es una fecha válida.</summary>
    [JsonIgnore]
    public DateTime? SavedAtUtc =>
        DateTime.TryParse(SavedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)
            ? value.ToUniversalTime()
            : null;

    /// <summary>
    /// Escribe de forma atómica: otro FurSing que recorra la carpeta nunca debe leer medio archivo y
    /// tomar la copia por una sin dueño.
    /// </summary>
    public void Write(string path)
    {
        var temporary = path + ".tmp";
        var moved = false;
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, Options));
            File.Move(temporary, path, overwrite: true);
            moved = true;
        }
        finally
        {
            if (!moved)
                TryDelete(temporary);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // El temporal sobrante lo borra la limpieza de la copia.
        }
    }

    /// <summary>Lee el archivo; <c>null</c> si falta o no tiene el formato esperado.</summary>
    public static AutosaveSidecar? TryRead(string path)
    {
        try
        {
            var sidecar = JsonSerializer.Deserialize<AutosaveSidecar>(File.ReadAllText(path), Options);
            return sidecar is { SavedAt: not null } && sidecar.SavedAtUtc is not null ? sidecar : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                                       or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }
}
