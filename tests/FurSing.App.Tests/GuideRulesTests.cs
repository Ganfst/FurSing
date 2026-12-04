using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

public sealed class GuideRulesTests
{
    // Una situación con audio, letra sin marcas y plan sin problemas: la fila 7.
    private static GuideFacts Facts(
        bool isSyncing = false, bool isLoadingAudio = false, bool hasAudio = true, bool isAudioMissing = false,
        int totalWords = 4, int syncedWords = 0, bool isSyncBlocked = false, bool hasExported = false) =>
        new(isSyncing, isLoadingAudio, hasAudio, isAudioMissing, totalWords, syncedWords, isSyncBlocked, hasExported);

    private static GuideSnapshot Evaluate(GuideFacts facts) => GuideRules.Evaluate(facts);

    [Fact]
    public void Row_1_syncing_wins_over_everything()
    {
        var facts = Facts(isSyncing: true, isLoadingAudio: true, hasAudio: false, isAudioMissing: true, totalWords: 0, hasExported: true);

        Assert.Equal(new GuideSnapshot(GuideState.Syncing, GuideStep.Sync, PrimaryAction.StopSync), Evaluate(facts));
    }

    [Fact]
    public void Row_2_loading_audio()
    {
        var facts = Facts(isLoadingAudio: true, hasAudio: false, isAudioMissing: true);

        Assert.Equal(new GuideSnapshot(GuideState.LoadingAudio, GuideStep.Audio, PrimaryAction.None), Evaluate(facts));
    }

    [Fact]
    public void Row_3_audio_missing()
    {
        var facts = Facts(hasAudio: false, isAudioMissing: true, totalWords: 0);

        Assert.Equal(new GuideSnapshot(GuideState.AudioMissing, GuideStep.Audio, PrimaryAction.ChooseAudio), Evaluate(facts));
    }

    [Fact]
    public void Row_4_need_audio()
    {
        var facts = Facts(hasAudio: false, totalWords: 4, syncedWords: 4);

        Assert.Equal(new GuideSnapshot(GuideState.NeedAudio, GuideStep.Audio, PrimaryAction.ChooseAudio), Evaluate(facts));
    }

    [Fact]
    public void Row_4_a_loaded_audio_is_never_reported_missing()
    {
        // IsAudioMissing solo cuenta cuando no hay audio.
        Assert.Equal(GuideState.NeedLyrics, Evaluate(Facts(isAudioMissing: true, totalWords: 0)).State);
    }

    [Fact]
    public void Row_5_need_lyrics()
    {
        var facts = Facts(totalWords: 0, isSyncBlocked: true);

        Assert.Equal(new GuideSnapshot(GuideState.NeedLyrics, GuideStep.Lyrics, PrimaryAction.EditLyrics), Evaluate(facts));
    }

    [Fact]
    public void Row_6_blocked_without_marks_offers_nothing()
    {
        var facts = Facts(syncedWords: 0, isSyncBlocked: true);

        Assert.Equal(new GuideSnapshot(GuideState.SyncBlocked, GuideStep.Sync, PrimaryAction.None), Evaluate(facts));
    }

    [Fact]
    public void Row_6_blocked_with_marks_offers_to_clear_them()
    {
        var facts = Facts(syncedWords: 2, isSyncBlocked: true);

        Assert.Equal(new GuideSnapshot(GuideState.SyncBlocked, GuideStep.Sync, PrimaryAction.ClearSync), Evaluate(facts));
    }

    [Fact]
    public void Row_6_blocked_means_nothing_once_everything_is_marked()
    {
        var facts = Facts(syncedWords: 4, isSyncBlocked: true);

        Assert.Equal(GuideState.Review, Evaluate(facts).State);
    }

    [Fact]
    public void Row_7_ready_to_sync()
    {
        Assert.Equal(new GuideSnapshot(GuideState.ReadyToSync, GuideStep.Sync, PrimaryAction.StartSync), Evaluate(Facts()));
    }

    [Fact]
    public void Row_8_partly_synced()
    {
        var facts = Facts(syncedWords: 3);

        Assert.Equal(new GuideSnapshot(GuideState.SyncPartial, GuideStep.Sync, PrimaryAction.StartSync), Evaluate(facts));
    }

    [Fact]
    public void Row_9_review()
    {
        var facts = Facts(syncedWords: 4);

        Assert.Equal(new GuideSnapshot(GuideState.Review, GuideStep.Adjust, PrimaryAction.Export), Evaluate(facts));
    }

    [Fact]
    public void Row_10_exported()
    {
        var facts = Facts(syncedWords: 4, hasExported: true);

        Assert.Equal(new GuideSnapshot(GuideState.Exported, GuideStep.Export, PrimaryAction.None), Evaluate(facts));
    }

    [Fact]
    public void Having_exported_does_not_matter_before_everything_is_marked()
    {
        Assert.Equal(GuideState.SyncPartial, Evaluate(Facts(syncedWords: 1, hasExported: true)).State);
        Assert.Equal(GuideState.ReadyToSync, Evaluate(Facts(hasExported: true)).State);
    }

    [Fact]
    public void Evaluate_rejects_null_facts()
    {
        Assert.Throws<ArgumentNullException>(() => GuideRules.Evaluate(null!));
    }

    // ---- Chips (2.3) ----

    private static GuideStepState[] Chips(GuideFacts facts)
    {
        var snapshot = Evaluate(facts);
        return [.. Enum.GetValues<GuideStep>().Select(step => GuideRules.StepState(step, facts, snapshot))];
    }

    private const GuideStepState D = GuideStepState.Done;
    private const GuideStepState C = GuideStepState.Current;
    private const GuideStepState P = GuideStepState.Pending;

    public static TheoryData<string, GuideFacts, GuideStepState[]> ChipCases => new()
    {
        { "NeedAudio", Facts(hasAudio: false, totalWords: 0), [C, P, P, P, P] },
        { "LoadingAudio", Facts(isLoadingAudio: true, hasAudio: false, totalWords: 0), [C, P, P, P, P] },
        { "AudioMissing con letra", Facts(hasAudio: false, isAudioMissing: true), [C, D, P, P, P] },
        { "NeedLyrics", Facts(totalWords: 0), [D, C, P, P, P] },
        { "ReadyToSync", Facts(), [D, D, C, P, P] },
        { "SyncPartial", Facts(syncedWords: 2), [D, D, C, P, P] },
        { "Syncing", Facts(isSyncing: true, syncedWords: 2), [D, D, C, P, P] },
        { "SyncBlocked", Facts(syncedWords: 2, isSyncBlocked: true), [D, D, C, P, P] },
        { "Review", Facts(syncedWords: 4), [D, D, D, C, P] },
        { "Exported", Facts(syncedWords: 4, hasExported: true), [D, D, D, D, D] },
        { "Exported sin audio cargado", Facts(hasAudio: false, totalWords: 4, syncedWords: 4, hasExported: true), [C, D, D, D, D] },
    };

    [Theory]
    [MemberData(nameof(ChipCases))]
    public void Chips_follow_the_rule_of_each_state(string name, GuideFacts facts, GuideStepState[] expected)
    {
        Assert.NotEmpty(name);
        Assert.Equal(expected, Chips(facts));
    }

    [Fact]
    public void Adjust_and_Export_are_done_only_when_exported_and_the_current_step_is_never_done()
    {
        // Con HasExported, pero sin audio, el estado no es Exported: Adjust y Export valen Done por su regla.
        var facts = Facts(hasAudio: false, totalWords: 4, syncedWords: 4, hasExported: true);
        var chips = Chips(facts);

        Assert.Equal(GuideStepState.Current, chips[(int)GuideStep.Audio]);
        Assert.Equal(GuideStepState.Done, chips[(int)GuideStep.Adjust]);
        Assert.Equal(GuideStepState.Done, chips[(int)GuideStep.Export]);
    }

    [Fact]
    public void Exactly_one_chip_is_current_unless_everything_is_done()
    {
        foreach (var facts in new[] { Facts(), Facts(syncedWords: 4), Facts(totalWords: 0), Facts(hasAudio: false, totalWords: 0) })
            Assert.Equal(1, Chips(facts).Count(state => state == GuideStepState.Current));
    }
}
