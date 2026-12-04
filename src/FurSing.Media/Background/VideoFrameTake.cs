namespace FurSing.Media.Background;

/// <summary>Resultado de pedir un fotograma a un proceso de decodificación.</summary>
internal enum VideoFrameTake
{
    /// <summary>El fotograma pedido llegó.</summary>
    Frame,

    /// <summary>Todavía no ha llegado.</summary>
    NotReady,

    /// <summary>El proceso terminó (o se detuvo) sin llegar a él.</summary>
    Ended,
}
