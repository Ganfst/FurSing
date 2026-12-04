using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.App.Tests.Fakes;
using FurSing.App.ViewModels;

namespace FurSing.App.Tests;

/// <summary>La guía de inicio a través del viewmodel, llegando a cada estado como lo hace el usuario.</summary>
public sealed class GuideViewModelTests : ViewModelTestBase
{
    private void Mark(int milliseconds)
    {
        SetPosition(milliseconds);
        Vm.MarkWord(0);
    }

    private GuideStepState[] Chips() => [.. Vm.GuideSteps.Select(step => step.State)];

    private async Task ChooseAudioAsync()
    {
        Dialogs.AudioPicks.Enqueue(Fixture.CreateFile("a.mp3"));
        await Vm.ChooseAudioCommand.ExecuteAsync(null);
    }

    private bool PrimaryCommandCanExecute() => Vm.PrimaryAction switch
    {
        PrimaryAction.ChooseAudio => Vm.ChooseAudioCommand.CanExecute(null),
        PrimaryAction.EditLyrics => Vm.EditLyricsCommand.CanExecute(null),
        PrimaryAction.StartSync => Vm.StartSyncCommand.CanExecute(null),
        PrimaryAction.ClearSync => Vm.ClearSyncCommand.CanExecute(null),
        PrimaryAction.Export => Vm.ExportCommand.CanExecute(null),
        _ => true,
    };

    private void AssertOnlyPrimary(PrimaryAction action)
    {
        Assert.Equal(action, Vm.PrimaryAction);
        Assert.Equal(action == PrimaryAction.ChooseAudio, Vm.IsPrimaryChooseAudio);
        Assert.Equal(action == PrimaryAction.EditLyrics, Vm.IsPrimaryEditLyrics);
        Assert.Equal(action == PrimaryAction.StartSync, Vm.IsPrimaryStartSync);
        Assert.Equal(action == PrimaryAction.StopSync, Vm.IsPrimaryStopSync);
        Assert.Equal(action == PrimaryAction.ClearSync, Vm.IsPrimaryClearSync);
        Assert.Equal(action == PrimaryAction.Export, Vm.IsPrimaryExport);
    }

    // ---- Los estados ----

    [Fact]
    public void A_new_session_needs_audio()
    {
        Assert.Equal(GuideState.NeedAudio, Vm.GuideState);
        Assert.Equal(GuideStep.Audio, Vm.GuideStep);
        Assert.Equal(Strings.GuideHintNeedAudio, Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.ChooseAudio);
        Assert.Equal([GuideStepState.Current, GuideStepState.Pending, GuideStepState.Pending, GuideStepState.Pending, GuideStepState.Pending], Chips());
        Assert.True(PrimaryCommandCanExecute());
    }

    [Fact]
    public async Task Loading_the_audio_has_no_primary_action()
    {
        Player.Hold();
        Dialogs.AudioPicks.Enqueue(Fixture.CreateFile("a.mp3"));
        var load = Vm.ChooseAudioCommand.ExecuteAsync(null);

        Assert.Equal(GuideState.LoadingAudio, Vm.GuideState);
        Assert.Equal(GuideStep.Audio, Vm.GuideStep);
        Assert.Equal(Strings.GuideHintLoadingAudio, Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.None);

        Player.CompleteLoad();
        await load;
        Assert.Equal(GuideState.NeedLyrics, Vm.GuideState);
    }

    [Fact]
    public async Task A_project_whose_audio_is_missing_asks_for_the_file_again()
    {
        var path = Fixture.SaveProject(ViewModelFixture.CreateProject(Path.Combine(Fixture.Folder, "falta.mp3")));
        Dialogs.Confirmations.Enqueue(true);
        Dialogs.AudioPicks.Enqueue(null);

        await Vm.OpenProjectAsync(path);

        Assert.Equal(GuideState.AudioMissing, Vm.GuideState);
        Assert.Equal(GuideStep.Audio, Vm.GuideStep);
        Assert.Equal(Strings.GuideHintAudioMissing, Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.ChooseAudio);
        Assert.Equal([GuideStepState.Current, GuideStepState.Done, GuideStepState.Done, GuideStepState.Pending, GuideStepState.Pending], Chips());
        Assert.True(PrimaryCommandCanExecute());
    }

    [Fact]
    public async Task Audio_without_lyrics_needs_lyrics()
    {
        await ChooseAudioAsync();

        Assert.Equal(GuideState.NeedLyrics, Vm.GuideState);
        Assert.Equal(GuideStep.Lyrics, Vm.GuideStep);
        Assert.Equal(Strings.GuideHintNeedLyrics, Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.EditLyrics);
        Assert.Equal([GuideStepState.Done, GuideStepState.Current, GuideStepState.Pending, GuideStepState.Pending, GuideStepState.Pending], Chips());
        Assert.True(PrimaryCommandCanExecute());
    }

    [Fact]
    public async Task Lyrics_without_marks_are_ready_to_sync()
    {
        await OpenAsync();

        Assert.Equal(GuideState.ReadyToSync, Vm.GuideState);
        Assert.Equal(GuideStep.Sync, Vm.GuideStep);
        Assert.Equal(Strings.GuideHintReadyToSync, Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.StartSync);
        Assert.Equal([GuideStepState.Done, GuideStepState.Done, GuideStepState.Current, GuideStepState.Pending, GuideStepState.Pending], Chips());
        Assert.True(PrimaryCommandCanExecute());
    }

    [Fact]
    public async Task Some_marks_missing_says_how_many_words_are_left()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 1000, 1500));

        Assert.Equal(GuideState.SyncPartial, Vm.GuideState);
        Assert.Equal(string.Format(Strings.GuideHintSyncPartialMany, 3), Vm.GuideHint);
        Assert.StartsWith("Faltan 3 palabras por marcar.", Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.StartSync);
        Assert.True(PrimaryCommandCanExecute());
    }

    [Fact]
    public async Task One_mark_missing_uses_the_singular()
    {
        await OpenAsync(project =>
        {
            SetTimes(project, 0, 0, 1000, 1500);
            SetTimes(project, 0, 1, 1500, 2000);
            SetTimes(project, 1, 0, 2000, 2500);
        });

        Assert.Equal(Strings.GuideHintSyncPartialOne, Vm.GuideHint);
        Assert.StartsWith("Falta 1 palabra por marcar.", Vm.GuideHint);
    }

    [Fact]
    public async Task A_plan_without_room_blocks_the_sync_and_offers_to_clear_the_marks()
    {
        await OpenAsync(project =>
        {
            SetTimes(project, 0, 0, 1000, 1060);
            SetTimes(project, 1, 0, 1060, 2000);
            SetTimes(project, 1, 1, 2000, 2500);
        });

        Assert.Equal(GuideState.SyncBlocked, Vm.GuideState);
        Assert.Equal(GuideStep.Sync, Vm.GuideStep);
        Assert.Equal(Vm.SyncHint, Vm.GuideHint);
        Assert.Equal(string.Format(Strings.SyncHintNoRoom, "mundo"), Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.ClearSync);
        Assert.True(PrimaryCommandCanExecute());
    }

    [Fact]
    public async Task A_last_word_past_the_end_of_the_audio_blocks_the_sync_too()
    {
        await OpenAsync(project => SetTimes(project, 0, 0, 59960, 60010));

        Assert.Equal(GuideState.SyncBlocked, Vm.GuideState);
        Assert.Equal(Strings.SyncHintPastAudioEnd, Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.ClearSync);
    }

    [Fact]
    public async Task Everything_marked_is_ready_to_review()
    {
        await OpenAsync(synced: true);

        Assert.Equal(GuideState.Review, Vm.GuideState);
        Assert.Equal(GuideStep.Adjust, Vm.GuideStep);
        Assert.Equal(Strings.GuideHintReview, Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.Export);
        Assert.Equal([GuideStepState.Done, GuideStepState.Done, GuideStepState.Done, GuideStepState.Current, GuideStepState.Pending], Chips());
        Assert.True(PrimaryCommandCanExecute());
    }

    [Fact]
    public async Task During_a_pass_the_sentence_is_the_status_line_at_every_moment()
    {
        await OpenAsync();

        Vm.StartSyncCommand.Execute(null);

        Assert.Equal(GuideState.Syncing, Vm.GuideState);
        Assert.Equal(GuideStep.Sync, Vm.GuideStep);
        AssertOnlyPrimary(PrimaryAction.StopSync);
        Assert.Equal(Vm.StatusText, Vm.GuideHint);
        Assert.Equal(string.Format(Strings.StatusSyncing, "Hola"), Vm.GuideHint);

        Mark(1000);
        Assert.Equal(string.Format(Strings.StatusSyncing, "mundo"), Vm.StatusText);
        Assert.Equal(Vm.StatusText, Vm.GuideHint);

        // Una marca rechazada también cambia la línea de estado.
        Mark(1010);
        Assert.Equal(Vm.StatusText, Vm.GuideHint);
        Assert.Equal(GuideStepState.Current, Vm.GuideSteps[(int)GuideStep.Sync].State);
    }

    [Fact]
    public async Task Stopping_a_pass_recomputes_the_sentence()
    {
        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Mark(1000);

        Vm.StopSync(SyncStopReason.UserStopped);

        Assert.Equal(GuideState.SyncPartial, Vm.GuideState);
        Assert.Equal(string.Format(Strings.GuideHintSyncPartialMany, 3), Vm.GuideHint);
        AssertOnlyPrimary(PrimaryAction.StartSync);
    }

    [Fact]
    public async Task A_whole_journey_goes_through_the_states_in_order()
    {
        var states = new List<GuideState> { Vm.GuideState };
        Vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.GuideState))
                states.Add(Vm.GuideState);
        };

        await ChooseAudioAsync();
        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo\nadiós luna", "es"));
        Vm.EditLyricsCommand.Execute(null);
        Vm.StartSyncCommand.Execute(null);
        Mark(1000);
        Mark(1500);
        Mark(2000);
        Mark(2500);

        Assert.False(Vm.IsSyncing);
        Assert.Equal(GuideState.Review, Vm.GuideState);
        Assert.Equal(
            [GuideState.NeedAudio, GuideState.LoadingAudio, GuideState.NeedLyrics, GuideState.ReadyToSync, GuideState.Syncing, GuideState.Review],
            states.Distinct().ToList());
    }

    // ---- Datos derivados ----

    [Fact]
    public async Task The_primary_command_can_execute_in_every_state_that_has_one()
    {
        Assert.True(PrimaryCommandCanExecute());
        await ChooseAudioAsync();
        Assert.True(PrimaryCommandCanExecute());
        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);
        await OpenAsync();
        Assert.True(PrimaryCommandCanExecute());
        await OpenAsync(project => SetTimes(project, 0, 0, 1000, 1500));
        Assert.True(PrimaryCommandCanExecute());
        await OpenAsync(synced: true);
        Assert.True(PrimaryCommandCanExecute());
    }

    [Fact]
    public async Task Labels_change_with_the_audio_and_the_lyrics()
    {
        Assert.Equal(Strings.ChooseAudio, Vm.ChooseAudioLabel);
        Assert.Equal(Strings.EditLyricsWrite, Vm.EditLyricsLabel);

        await ChooseAudioAsync();
        Assert.Equal(Strings.ChooseAudioChange, Vm.ChooseAudioLabel);
        Assert.Equal(Strings.EditLyricsWrite, Vm.EditLyricsLabel);

        Dialogs.LyricsResults.Enqueue(new LyricsEditorResult("Hola mundo", "es"));
        Vm.EditLyricsCommand.Execute(null);
        Assert.Equal(Strings.EditLyrics, Vm.EditLyricsLabel);

        Dialogs.SaveChoices.Enqueue(SaveChangesChoice.DontSave);
        Vm.NewProject();
        Assert.Equal(Strings.ChooseAudio, Vm.ChooseAudioLabel);
        Assert.Equal(Strings.EditLyricsWrite, Vm.EditLyricsLabel);
    }

    [Fact]
    public async Task The_timeline_text_depends_on_audio_and_marks()
    {
        Assert.Equal(Strings.TimelineEmptyHint, Vm.TimelineEmptyText);
        Assert.True(Vm.IsTimelineEmptyTextVisible);

        await OpenAsync();
        Assert.Equal(Strings.TimelineEmptyNotSynced, Vm.TimelineEmptyText);
        Assert.True(Vm.IsTimelineEmptyTextVisible);

        await OpenAsync(synced: true);
        Assert.Equal("", Vm.TimelineEmptyText);
        Assert.False(Vm.IsTimelineEmptyTextVisible);
    }

    [Fact]
    public async Task HasSyncMarks_follows_the_marks()
    {
        Assert.False(Vm.HasSyncMarks);

        await OpenAsync();
        Assert.False(Vm.HasSyncMarks);

        Vm.StartSyncCommand.Execute(null);
        Mark(1000);
        Assert.True(Vm.HasSyncMarks);

        Vm.StopSync(SyncStopReason.UserStopped);
        Dialogs.Confirmations.Enqueue(true);
        Vm.ClearSyncCommand.Execute(null);
        Assert.False(Vm.HasSyncMarks);
    }

    [Fact]
    public void The_five_steps_are_the_same_instances_in_order_with_their_texts()
    {
        var steps = Vm.GuideSteps;

        Assert.Equal(5, steps.Count);
        Assert.Equal([1, 2, 3, 4, 5], steps.Select(step => step.Number));
        Assert.Equal(Enum.GetValues<GuideStep>(), steps.Select(step => step.Step));
        Assert.Equal(["Audio", "Letra", "Sincronizar", "Ajustar", "Exportar"], steps.Select(step => step.Title));
        Assert.All(steps, step =>
        {
            Assert.NotEmpty(step.LongTitle);
            Assert.NotEmpty(step.Description);
        });
        Assert.Same(steps, Vm.GuideSteps);
    }

    [Fact]
    public async Task The_chips_raise_their_own_change_and_the_same_instances_stay()
    {
        var before = Vm.GuideSteps.ToArray();
        var changes = new List<GuideStep>();
        foreach (var step in Vm.GuideSteps)
            step.PropertyChanged += (_, _) => changes.Add(step.Step);

        await OpenAsync();

        Assert.Equal(before, Vm.GuideSteps);
        Assert.Contains(GuideStep.Lyrics, changes);
    }

    [Fact]
    public async Task Nothing_is_raised_when_a_refresh_changes_no_guide_value()
    {
        await OpenAsync();
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        // Cambiar el tope de frase recalcula la pista sin cambiar nada de la guía.
        Vm.PhraseEndCapMs = 2500;

        var guide = new[]
        {
            nameof(MainViewModel.GuideState), nameof(MainViewModel.GuideStep), nameof(MainViewModel.PrimaryAction),
            nameof(MainViewModel.GuideHint), nameof(MainViewModel.IsPrimaryChooseAudio), nameof(MainViewModel.IsPrimaryEditLyrics),
            nameof(MainViewModel.IsPrimaryStartSync), nameof(MainViewModel.IsPrimaryStopSync), nameof(MainViewModel.IsPrimaryClearSync),
            nameof(MainViewModel.IsPrimaryExport), nameof(MainViewModel.HasSyncMarks), nameof(MainViewModel.ChooseAudioLabel),
            nameof(MainViewModel.EditLyricsLabel), nameof(MainViewModel.TimelineEmptyText), nameof(MainViewModel.IsTimelineEmptyTextVisible),
        };
        Assert.Empty(raised.Intersect(guide));
    }

    [Fact]
    public async Task A_change_of_primary_action_raises_only_the_two_flags_involved()
    {
        await OpenAsync();
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Vm.StartSyncCommand.Execute(null);

        Assert.Contains(nameof(MainViewModel.IsPrimaryStartSync), raised);
        Assert.Contains(nameof(MainViewModel.IsPrimaryStopSync), raised);
        Assert.DoesNotContain(nameof(MainViewModel.IsPrimaryExport), raised);
        Assert.DoesNotContain(nameof(MainViewModel.IsPrimaryChooseAudio), raised);
    }

    [Fact]
    public async Task The_guide_never_writes_the_document_or_the_status()
    {
        await OpenAsync();
        var status = Vm.StatusText;

        Vm.ShowGuideCommand.Execute(null);
        Vm.CloseGuideCommand.Execute(null);

        Assert.Equal(status, Vm.StatusText);
        Assert.False(Vm.Document.IsDirty);
    }

    // ---- Datos de la canción ----

    [Fact]
    public async Task Song_data_is_expanded_after_opening_a_project_with_data()
    {
        await OpenAsync();

        Assert.True(Vm.IsSongDataExpanded);
    }

    [Fact]
    public async Task Song_data_is_collapsed_after_opening_a_project_without_data_and_after_New()
    {
        await OpenAsync();
        Assert.True(Vm.IsSongDataExpanded);

        await OpenAsync(project => project.Metadata = new FurSing.Core.Model.SongMetadata());
        Assert.False(Vm.IsSongDataExpanded);

        await OpenAsync();
        Vm.NewProject();
        Assert.False(Vm.IsSongDataExpanded);
    }

    [Fact]
    public async Task Any_one_of_title_artist_or_album_expands_it()
    {
        await OpenAsync(project => project.Metadata = new FurSing.Core.Model.SongMetadata { Album = "Solo álbum" });

        Assert.True(Vm.IsSongDataExpanded);
    }

    [Fact]
    public void Typing_or_toggling_does_not_change_it()
    {
        Vm.NewProject();
        Assert.False(Vm.IsSongDataExpanded);

        Vm.Title = "Algo";
        Assert.False(Vm.IsSongDataExpanded);

        Vm.IsSongDataExpanded = true;
        Vm.Title = "";
        Assert.True(Vm.IsSongDataExpanded);
    }

    // ---- Mostrar y cerrar la guía ----

    [Fact]
    public async Task ShowGuide_cannot_execute_while_syncing_and_sets_the_flag()
    {
        Assert.True(Vm.ShowGuideCommand.CanExecute(null));
        Vm.ShowGuideCommand.Execute(null);
        Assert.True(Vm.IsGuideVisible);

        Vm.CloseGuideCommand.Execute(null);
        Assert.False(Vm.IsGuideVisible);

        await OpenAsync();
        Vm.StartSyncCommand.Execute(null);
        Assert.False(Vm.ShowGuideCommand.CanExecute(null));

        Vm.StopSync(SyncStopReason.UserStopped);
        Assert.True(Vm.ShowGuideCommand.CanExecute(null));
    }
}
