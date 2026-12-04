namespace FurSing.App.ViewModels;

/// <summary>Reglas de la guía de inicio. Son puras: no tocan WPF ni el disco.</summary>
public static class GuideRules
{
    /// <summary>Decide el estado de la guía. Gana la primera fila de la tabla que se cumple.</summary>
    public static GuideSnapshot Evaluate(GuideFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);

        if (facts.IsSyncing)
            return new GuideSnapshot(GuideState.Syncing, GuideStep.Sync, PrimaryAction.StopSync);

        if (facts.IsLoadingAudio)
            return new GuideSnapshot(GuideState.LoadingAudio, GuideStep.Audio, PrimaryAction.None);

        if (!facts.HasAudio)
        {
            return new GuideSnapshot(
                facts.IsAudioMissing ? GuideState.AudioMissing : GuideState.NeedAudio,
                GuideStep.Audio,
                PrimaryAction.ChooseAudio);
        }

        if (facts.TotalWords == 0)
            return new GuideSnapshot(GuideState.NeedLyrics, GuideStep.Lyrics, PrimaryAction.EditLyrics);

        if (facts.SyncedWords < facts.TotalWords && facts.IsSyncBlocked)
        {
            // Sin marcas no hay nada que borrar: el usuario tiene que cambiar el audio o la letra.
            return new GuideSnapshot(
                GuideState.SyncBlocked, GuideStep.Sync, facts.SyncedWords > 0 ? PrimaryAction.ClearSync : PrimaryAction.None);
        }

        if (facts.SyncedWords == 0)
            return new GuideSnapshot(GuideState.ReadyToSync, GuideStep.Sync, PrimaryAction.StartSync);

        if (facts.SyncedWords < facts.TotalWords)
            return new GuideSnapshot(GuideState.SyncPartial, GuideStep.Sync, PrimaryAction.StartSync);

        if (!facts.HasExported)
            return new GuideSnapshot(GuideState.Review, GuideStep.Adjust, PrimaryAction.Export);

        return new GuideSnapshot(GuideState.Exported, GuideStep.Export, PrimaryAction.None);
    }

    /// <summary>Cómo se ve un paso: hecho, el actual o pendiente.</summary>
    public static GuideStepState StepState(GuideStep step, GuideFacts facts, GuideSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.State == GuideState.Exported)
            return GuideStepState.Done;

        if (step == snapshot.CurrentStep)
            return GuideStepState.Current;

        var done = step switch
        {
            GuideStep.Audio => facts.HasAudio,
            GuideStep.Lyrics => facts.TotalWords > 0,
            GuideStep.Sync => facts.TotalWords > 0 && facts.SyncedWords == facts.TotalWords,
            _ => facts.HasExported,
        };
        return done ? GuideStepState.Done : GuideStepState.Pending;
    }
}
