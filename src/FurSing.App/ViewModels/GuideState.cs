namespace FurSing.App.ViewModels;

/// <summary>Situación del proyecto a efectos de la guía: de ella salen la frase y el botón principal.</summary>
public enum GuideState
{
    NeedAudio,
    LoadingAudio,
    AudioMissing,
    NeedLyrics,
    ReadyToSync,
    SyncPartial,
    Syncing,
    SyncBlocked,
    Review,
    Exported,
}
