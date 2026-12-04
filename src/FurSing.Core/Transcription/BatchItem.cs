namespace FurSing.Core.Transcription;

/// <summary>Una canción del plan de un lote y el proyecto que quedará junto a ella.</summary>
public sealed record BatchItem(string AudioPath, string ProjectPath, BatchItemState State, BatchSkipReason SkipReason);
