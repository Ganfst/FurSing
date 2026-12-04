namespace FurSing.Core.Lyrics.Subtitles;

/// <summary>Formato de un archivo de subtítulos o de letra.</summary>
public enum SubtitleFormat
{
    PlainText,
    SubRip,
    WebVtt,
    SubStation,
    Lrc,

    /// <summary>Letra reconocida automáticamente del audio, con los tiempos que dio el reconocedor.</summary>
    Transcription,
}
