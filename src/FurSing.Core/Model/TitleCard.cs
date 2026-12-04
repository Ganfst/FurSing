namespace FurSing.Core.Model;

/// <summary>Tarjeta con el título de la canción que se muestra antes de la primera frase.</summary>
public sealed class TitleCard
{
    private int _durationMs = StyleLimits.DefaultTitleCardDurationMs;

    public bool Enabled { get; set; } = true;

    public bool ShowArtist { get; set; } = true;

    public bool ShowAlbum { get; set; }

    /// <summary>Duración máxima en milisegundos; siempre dentro de sus límites.</summary>
    public int DurationMs
    {
        get => _durationMs;
        set => _durationMs = StyleLimits.ClampTitleCardDurationMs(value);
    }
}
