namespace FurSing.App.ViewModels;

/// <summary>En qué punto está el diálogo de exportación.</summary>
public enum ExportState
{
    /// <summary>Esperando que el usuario elija opciones y pulse Exportar.</summary>
    Ready,

    /// <summary>Generando el video.</summary>
    Running,

    /// <summary>El video se exportó.</summary>
    Completed,

    /// <summary>La exportación falló.</summary>
    Failed,
}
