namespace FurSing.Core.Transcription;

/// <summary>Por qué una canción de un lote no se transcribe.</summary>
public enum BatchSkipReason
{
    /// <summary>La canción se transcribe.</summary>
    None,

    /// <summary>Ya existe su proyecto y nunca se sobrescribe.</summary>
    ProjectExists,

    /// <summary>Otro audio con el mismo nombre y otra extensión va antes y se queda con el proyecto.</summary>
    DuplicateName,
}
