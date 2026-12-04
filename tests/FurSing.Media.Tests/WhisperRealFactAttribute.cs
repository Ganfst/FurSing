namespace FurSing.Media.Tests;

/// <summary>
/// Prueba con el programa real: solo corre si la variable de entorno <c>FURSING_WHISPER_TEST</c> apunta a la carpeta
/// con el programa y los modelos pequeños. No hay búsqueda automática: son lentas y cargan el procesador.
/// </summary>
public sealed class WhisperRealFactAttribute : FactAttribute
{
    public const string Variable = "FURSING_WHISPER_TEST";

    public static string? Root { get; } = Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } value && Directory.Exists(value)
        ? value
        : null;

    public override string? Skip
    {
        get => Root is null ? $"Se omite: la variable {Variable} no apunta a la carpeta con el programa y los modelos de prueba." : base.Skip;
        set => base.Skip = value;
    }
}
