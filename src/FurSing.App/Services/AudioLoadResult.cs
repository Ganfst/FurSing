namespace FurSing.App.Services;

/// <summary>Resultado de intentar cargar un audio. Una carga cancelada nunca se trata como fallo.</summary>
public enum AudioLoadResult
{
    Loaded,
    Failed,
    Cancelled,
}
