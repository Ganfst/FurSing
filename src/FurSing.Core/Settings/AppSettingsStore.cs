using System.Security;
using System.Text.Json;

namespace FurSing.Core.Settings;

/// <summary>Lectura y escritura de las preferencias en un archivo JSON (camelCase).</summary>
public static class AppSettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    /// <summary>
    /// Lee las preferencias. Si el archivo no existe, no se puede leer, no es JSON válido o tiene valores de tipo
    /// incorrecto, devuelve los valores por defecto sin lanzar excepción. Las propiedades desconocidas se ignoran
    /// y los valores leídos se limitan a su rango válido.
    /// </summary>
    public static AppSettings Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath), Options);
            if (settings is null)
                return new AppSettings();

            settings.Clamp();
            return settings;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException
            or NotSupportedException or SecurityException or ArgumentException)
        {
            return new AppSettings();
        }
    }

    /// <summary>
    /// Lee el archivo tal como está en disco ahora mismo. Devuelve <c>null</c> si no existe o no se puede
    /// leer, para que quien llama no confunda «no lo sé» con los valores por defecto. Sirve para no pisar lo
    /// que haya guardado otra ventana de la app.
    /// </summary>
    public static AppSettings? TryLoad(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath), Options);
            settings?.Clamp();
            return settings;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException
            or NotSupportedException or SecurityException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Lee solo la lista de proyectos recientes que hay ahora mismo en el archivo; <c>null</c> en los casos de <see cref="TryLoad"/>.</summary>
    public static List<string>? LoadRecentProjects(string filePath) => TryLoad(filePath)?.RecentProjects;

    /// <summary>
    /// Guarda las preferencias creando la carpeta si hace falta. Escribe un archivo temporal en la misma carpeta y lo mueve
    /// sobre el destino; si algo falla, borra el temporal y la excepción de E/S se propaga.
    /// </summary>
    public static void Save(AppSettings settings, string filePath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        var fullPath = Path.GetFullPath(filePath);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(directory, $"{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, Options));
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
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
            // Mejor esfuerzo: la excepción original es la que importa.
        }
    }
}
