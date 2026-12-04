namespace FurSing.Core.Transcription;

/// <summary>Un tramo de texto reconocido; sus tiempos son los de su primera y su última palabra.</summary>
public sealed record TranscribedSegment(int StartMs, int EndMs, IReadOnlyList<TranscribedWord> Words);
