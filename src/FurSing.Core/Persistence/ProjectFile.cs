using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using FurSing.Core.Languages;
using FurSing.Core.Model;

namespace FurSing.Core.Persistence;

/// <summary>Lectura y escritura de proyectos en el formato <c>.fursing</c> (JSON en UTF-8).</summary>
public static class ProjectFile
{
    public const string Extension = ".fursing";

    public const int CurrentFormatVersion = 5;

    private const string FormatVersionProperty = "formatVersion";

    private const string LanguageProperty = "language";
    private const string LanguagesProperty = "languages";

    private const string StyleProperty = "style";
    private const string TitleCardProperty = "titleCard";
    private const string PageInProperty = "pageIn";
    private const string PageOutProperty = "pageOut";
    private const string NoTransition = "none";
    private const string BackgroundProperty = "background";
    private const string BackgroundModeProperty = "backgroundMode";
    private const string BackgroundImagesProperty = "backgroundImages";
    private const string BackgroundVideoProperty = "backgroundVideo";

    private static readonly (string Name, Type Type)[] StyleEnums =
    [
        ("textCase", typeof(TextCase)),
        ("verticalPosition", typeof(VerticalPosition)),
        ("pageIn", typeof(PageTransition)),
        ("pageOut", typeof(PageTransition)),
        ("wordEffect", typeof(WordEffect)),
        (BackgroundModeProperty, typeof(BackgroundMode)),
    ];

    private static readonly (string Name, Func<double, double> Clamp)[] StyleNumbers =
    [
        ("letterSpacing", StyleLimits.ClampLetterSpacing),
        ("wordSpacing", StyleLimits.ClampWordSpacing),
        ("outlineOpacity", StyleLimits.ClampOutlineOpacity),
        ("outlineWidth", StyleLimits.ClampOutlineWidth),
        ("shadowOpacity", StyleLimits.ClampShadowOpacity),
        ("shadowOffset", StyleLimits.ClampShadowOffset),
        ("shadowBlur", StyleLimits.ClampShadowBlur),
        ("verticalMargin", StyleLimits.ClampVerticalMargin),
        ("transitionMs", value => StyleLimits.ClampTransitionMs((int)ClampToInt(value))),
        ("slideSeconds", StyleLimits.ClampSlideSeconds),
        ("slideTransitionMs", value => StyleLimits.ClampSlideTransitionMs((int)ClampToInt(value))),
        ("backgroundDim", StyleLimits.ClampBackgroundDim),
        ("reactiveStrength", StyleLimits.ClampReactiveStrength),
    ];

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        // El codificador por defecto escribe "canción" y "don't". El archivo es local y no
        // se incrusta en HTML, así que se prefiere que la letra se pueda leer tal cual.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        RespectNullableAnnotations = true,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new RgbColorJsonConverter(),
        },
    };

    /// <summary>Convierte el proyecto a JSON sin tocar sus rutas.</summary>
    public static string Serialize(KaraokeProject project) => ToNode(project).ToJsonString(Options);

    /// <summary>Lee un proyecto desde JSON sin tocar sus rutas.</summary>
    /// <exception cref="ProjectFormatException">El texto no es un proyecto válido.</exception>
    public static KaraokeProject Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return FromNode(ParseRoot(json));
    }

    /// <summary>
    /// Guarda el proyecto. Las rutas del audio y del fondo se escriben relativas a la carpeta del
    /// proyecto cuando el archivo está dentro de ella, para que la carpeta se pueda mover entera.
    /// </summary>
    public static void Save(KaraokeProject project, string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        var root = ToNode(project);
        var projectDirectory = DirectoryOf(filePath);
        RewritePaths(root, path => ToStoredPath(path, projectDirectory));

        // Se escribe en un archivo temporal y se sustituye al final: si algo falla a mitad,
        // el proyecto anterior sigue intacto.
        var temporaryPath = filePath + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, root.ToJsonString(Options));
            File.Move(temporaryPath, filePath, overwrite: true);
        }
        catch
        {
            // El destino sigue intacto; el temporal no debe quedar huérfano.
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }

            throw;
        }
    }

    /// <summary>Abre un proyecto. Las rutas relativas se resuelven contra la carpeta del archivo.</summary>
    /// <exception cref="ProjectFormatException">El archivo no es un proyecto válido.</exception>
    public static KaraokeProject Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        var root = ParseRoot(File.ReadAllText(filePath));
        var projectDirectory = DirectoryOf(filePath);
        try
        {
            RewritePaths(root, path => Path.GetFullPath(path, projectDirectory));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ProjectFormatException(
                ProjectFormatError.InvalidContent,
                $"El contenido del proyecto no es válido: una ruta guardada no es válida ({ex.Message}).",
                ex);
        }

        return FromNode(root);
    }

    private static JsonObject ToNode(KaraokeProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        var root = JsonSerializer.SerializeToNode(project, Options)!.AsObject();
        // Una lista inválida puesta desde código no debe llegar al disco.
        root[LanguagesProperty] = JsonSerializer.SerializeToNode(LanguageCodes.Normalize(project.Languages), Options);
        root.Insert(0, FormatVersionProperty, CurrentFormatVersion);
        return root;
    }

    private static JsonObject ParseRoot(string json)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new ProjectFormatException(ProjectFormatError.InvalidJson, "El archivo no contiene JSON válido.", ex);
        }

        if (node is not JsonObject root)
            throw new ProjectFormatException(ProjectFormatError.InvalidJson, "El archivo no contiene un objeto JSON.");

        if (root[FormatVersionProperty] is not JsonValue versionValue
            || !versionValue.TryGetValue(out int version)
            || version < 1)
        {
            throw new ProjectFormatException(
                ProjectFormatError.InvalidFormatVersion,
                $"Falta '{FormatVersionProperty}' o no es un entero positivo.");
        }

        if (version > CurrentFormatVersion)
        {
            throw new ProjectFormatException(
                ProjectFormatError.UnsupportedVersion,
                $"El proyecto usa la versión de formato {version} y esta versión de FurSing solo lee hasta la {CurrentFormatVersion}.");
        }

        // Las migraciones se aplican sobre el JSON, antes de convertirlo en el modelo.
        if (version == 1)
            MigrateFromVersion1(root);

        if (version <= 2)
            MigrateFromVersion2(root);

        if (version <= 3)
            MigrateFromVersion3(root);

        if (version <= 4)
            MigrateFromVersion4(root);

        RepairNewFields(root);
        return root;
    }

    // La versión 1 guardaba un solo idioma en "language"; la 2 guarda la lista en "languages".
    private static void MigrateFromVersion1(JsonObject root)
    {
        if (root.TryGetPropertyValue(LanguageProperty, out var language))
        {
            if (language is not JsonValue value || !value.TryGetValue(out string? code))
            {
                throw new ProjectFormatException(
                    ProjectFormatError.InvalidContent,
                    "El contenido del proyecto no es válido: 'language' debe ser un texto.");
            }

            root.Remove(LanguageProperty);
            root[LanguagesProperty] = new JsonArray(JsonValue.Create(code));
        }

        root[FormatVersionProperty] = 2;
    }

    // La versión 3 añade el texto, el contorno, la sombra y la tarjeta de título. Los proyectos
    // anteriores no tenían tarjeta, y los nuevos la empiezan activada.
    private static void MigrateFromVersion2(JsonObject root)
    {
        if (!root.ContainsKey(TitleCardProperty))
            root[TitleCardProperty] = new JsonObject { ["enabled"] = false };

        root[FormatVersionProperty] = 3;
    }

    // La versión 4 añade las transiciones de página y los efectos de palabra. Los proyectos
    // anteriores se veían sin transición, y los nuevos empiezan con desvanecimiento.
    private static void MigrateFromVersion3(JsonObject root)
    {
        if (!root.ContainsKey(StyleProperty))
            root[StyleProperty] = new JsonObject();

        if (root[StyleProperty] is JsonObject style)
        {
            style[PageInProperty] = NoTransition;
            style[PageOutProperty] = NoTransition;
        }

        root[FormatVersionProperty] = 4;
    }

    // La versión 5 añade las fuentes de fondo. Un proyecto anterior con imagen de fondo la sigue usando.
    private static void MigrateFromVersion4(JsonObject root)
    {
        if (!root.ContainsKey(StyleProperty))
            root[StyleProperty] = new JsonObject();

        if (root[StyleProperty] is JsonObject style)
        {
            var hasImage = style[BackgroundProperty] is JsonValue value
                && value.TryGetValue(out string? path)
                && !string.IsNullOrEmpty(path);
            style[BackgroundModeProperty] = hasImage ? "image" : "default";
        }

        root[FormatVersionProperty] = 5;
    }

    // Un archivo editado a mano puede traer textos de enumeración desconocidos o números fuera de
    // rango: se corrigen aquí, antes de convertir el JSON, igual que los tiempos y los idiomas.
    private static void RepairNewFields(JsonObject root)
    {
        if (root[StyleProperty] is JsonObject style)
        {
            foreach (var (name, type) in StyleEnums)
                RepairEnum(style, name, type);

            foreach (var (name, clamp) in StyleNumbers)
                RepairNumber(style, name, clamp);

            RepairImageList(style);
        }

        if (root[TitleCardProperty] is JsonObject titleCard)
            RepairNumber(titleCard, "durationMs", value => StyleLimits.ClampTitleCardDurationMs((int)ClampToInt(value)));

        if (root["lines"] is not JsonArray lines)
            return;

        foreach (var line in lines)
        {
            if (line is JsonObject lineObject && lineObject["words"] is JsonArray words)
            {
                foreach (var word in words)
                {
                    if (word is JsonObject wordObject)
                        RepairEnum(wordObject, "effect", typeof(WordEffect));
                }
            }
        }
    }

    // Un texto que no es ninguno de los nombres se quita para que valga el predeterminado.
    private static void RepairEnum(JsonObject owner, string property, Type enumType)
    {
        if (owner[property] is JsonValue value
            && value.TryGetValue(out string? text)
            && !Enum.GetNames(enumType).Any(name => string.Equals(name, text, StringComparison.OrdinalIgnoreCase)))
        {
            owner.Remove(property);
        }
    }

    // Solo cuentan los textos no vacíos, y hasta el máximo; lo que no es una lista se quita.
    private static void RepairImageList(JsonObject style)
    {
        if (!style.TryGetPropertyValue(BackgroundImagesProperty, out var node))
            return;

        if (node is not JsonArray array)
        {
            style.Remove(BackgroundImagesProperty);
            return;
        }

        var kept = new JsonArray();
        foreach (var item in array)
        {
            if (kept.Count < StyleLimits.MaxBackgroundImages
                && item is JsonValue value
                && value.TryGetValue(out string? path)
                && !string.IsNullOrEmpty(path))
            {
                kept.Add(JsonValue.Create(path));
            }
        }

        style[BackgroundImagesProperty] = kept;
    }

    private static void RepairNumber(JsonObject owner, string property, Func<double, double> clamp)
    {
        if (owner[property] is JsonValue value && value.TryGetValue(out double number))
            owner[property] = clamp(number);
    }

    private static double ClampToInt(double value) =>
        double.IsNaN(value) ? 0 : Math.Clamp(Math.Round(value), int.MinValue, int.MaxValue);

    private static KaraokeProject FromNode(JsonObject root)
    {
        KaraokeProject? project;
        try
        {
            project = root.Deserialize<KaraokeProject>(Options);
        }
        catch (JsonException ex)
        {
            throw new ProjectFormatException(
                ProjectFormatError.InvalidContent,
                $"El contenido del proyecto no es válido: {ex.Message}",
                ex);
        }

        // RespectNullableAnnotations no cubre los elementos de las listas.
        if (project is null || project.Lines.Any(line => line is null || line.Words.Any(word => word is null)))
        {
            throw new ProjectFormatException(
                ProjectFormatError.InvalidContent,
                "El contenido del proyecto no es válido: hay frases o palabras nulas.");
        }

        if (project.Languages.Any(code => code is null))
        {
            throw new ProjectFormatException(
                ProjectFormatError.InvalidContent,
                "El contenido del proyecto no es válido: hay idiomas nulos.");
        }

        project.Languages = [.. LanguageCodes.Normalize(project.Languages)];
        return project;
    }

    private static void RewritePaths(JsonObject root, Func<string, string> rewrite)
    {
        RewritePath(root["audio"], "path", rewrite);
        RewritePath(root["style"], BackgroundProperty, rewrite);
        RewritePath(root["style"], BackgroundVideoProperty, rewrite);

        if (root["style"] is JsonObject style && style[BackgroundImagesProperty] is JsonArray images)
        {
            for (var i = 0; i < images.Count; i++)
            {
                if (images[i] is JsonValue value && value.TryGetValue(out string? path) && path.Length > 0)
                    images[i] = rewrite(path);
            }
        }
    }

    private static void RewritePath(JsonNode? parent, string property, Func<string, string> rewrite)
    {
        if (parent is JsonObject obj
            && obj[property] is JsonValue value
            && value.TryGetValue(out string? path)
            && path.Length > 0)
        {
            obj[property] = rewrite(path);
        }
    }

    private static string ToStoredPath(string path, string projectDirectory)
    {
        var fullPath = Path.GetFullPath(path, projectDirectory);
        var relativePath = Path.GetRelativePath(projectDirectory, fullPath);

        var isInsideProject = !Path.IsPathRooted(relativePath)
            && relativePath != ".."
            && !relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);

        // Con "/" la ruta relativa se lee mejor en el JSON (sin "\\") y Windows la acepta igual.
        return isInsideProject ? relativePath.Replace(Path.DirectorySeparatorChar, '/') : fullPath;
    }

    private static string DirectoryOf(string filePath) => Path.GetDirectoryName(Path.GetFullPath(filePath))!;
}
