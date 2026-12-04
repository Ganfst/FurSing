namespace FurSing.App.ViewModels;

/// <summary>Lo que sabe la aplicación del proyecto y de lo que de él depende la guía.</summary>
/// <param name="IsSyncBlocked">El plan para iniciar o reanudar la sincronización no tiene hueco o cae pasado el final del audio.</param>
public sealed record GuideFacts(
    bool IsSyncing,
    bool IsLoadingAudio,
    bool HasAudio,
    bool IsAudioMissing,
    int TotalWords,
    int SyncedWords,
    bool IsSyncBlocked,
    bool HasExported);
