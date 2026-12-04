namespace FurSing.Media.Export;

/// <summary>
/// Rellena <paramref name="destination"/> (ancho × alto × 4 bytes, BGRA, fila superior primero)
/// con el fotograma de ese índice.
/// </summary>
public delegate void FrameWriter(int frameIndex, Span<byte> destination);
