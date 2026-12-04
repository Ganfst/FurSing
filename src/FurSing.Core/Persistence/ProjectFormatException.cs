namespace FurSing.Core.Persistence;

/// <summary>Motivo por el que un archivo no se puede abrir como proyecto.</summary>
public enum ProjectFormatError
{
    /// <summary>El contenido no es un objeto JSON.</summary>
    InvalidJson,

    /// <summary>Falta <c>formatVersion</c> o no es un entero positivo.</summary>
    InvalidFormatVersion,

    /// <summary>El archivo lo escribió una versión de FurSing más nueva que esta.</summary>
    UnsupportedVersion,

    /// <summary>Es JSON con una versión conocida, pero su contenido no corresponde al formato.</summary>
    InvalidContent,
}

/// <summary>El archivo existe y se pudo leer, pero no es un proyecto <c>.fursing</c> válido.</summary>
public sealed class ProjectFormatException(ProjectFormatError error, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public ProjectFormatError Error { get; } = error;
}
