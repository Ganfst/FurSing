namespace FurSing.Core.Model;

/// <summary>Una frase de la letra: una línea del texto original.</summary>
public sealed class LyricLine
{
    /// <summary><c>true</c> en la primera frase de cada estrofa, incluida la primera de la canción.</summary>
    public bool StartsStanza { get; set; }

    public List<LyricWord> Words { get; set; } = [];
}
