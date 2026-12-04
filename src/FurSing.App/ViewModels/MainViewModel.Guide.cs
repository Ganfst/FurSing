using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.ViewModels;

/// <summary>La guía de inicio: un estado, una frase y una acción principal, todo derivado del proyecto.</summary>
public sealed partial class MainViewModel
{
    private GuideState _guideState = GuideState.NeedAudio;
    private GuideStep _guideStep = GuideStep.Audio;
    private PrimaryAction _primaryAction = PrimaryAction.ChooseAudio;
    private string _guideHint = "";
    private string _chooseAudioLabel = Strings.ChooseAudio;
    private string _editLyricsLabel = Strings.EditLyricsWrite;
    private string _timelineEmptyText = Strings.TimelineEmptyHint;
    private bool _hasSyncMarks;
    private bool _guideSeenPersisted;

    /// <summary>Los cinco pasos, siempre las mismas instancias: solo cambia su estado.</summary>
    public IReadOnlyList<GuideStepItem> GuideSteps { get; } =
    [
        new(GuideStep.Audio, 1, Strings.GuideStepAudio, Strings.GuideStepAudioTitle, Strings.GuideStepAudioDescription),
        new(GuideStep.Lyrics, 2, Strings.GuideStepLyrics, Strings.GuideStepLyricsTitle, Strings.GuideStepLyricsDescription),
        new(GuideStep.Sync, 3, Strings.GuideStepSync, Strings.GuideStepSyncTitle, Strings.GuideStepSyncDescription),
        new(GuideStep.Adjust, 4, Strings.GuideStepAdjust, Strings.GuideStepAdjustTitle, Strings.GuideStepAdjustDescription),
        new(GuideStep.Export, 5, Strings.GuideStepExport, Strings.GuideStepExportTitle, Strings.GuideStepExportDescription),
    ];

    public GuideState GuideState
    {
        get => _guideState;
        private set => SetProperty(ref _guideState, value);
    }

    public GuideStep GuideStep
    {
        get => _guideStep;
        private set => SetProperty(ref _guideStep, value);
    }

    public PrimaryAction PrimaryAction
    {
        get => _primaryAction;
        private set
        {
            var previous = _primaryAction;
            if (!SetProperty(ref _primaryAction, value))
                return;

            // Solo avisan las dos banderas que cambian de valor.
            NotifyPrimaryFlag(previous);
            NotifyPrimaryFlag(value);
        }
    }

    /// <summary>La frase que dice qué hacer ahora. Se calcula aunque las sugerencias estén apagadas.</summary>
    public string GuideHint
    {
        get => _guideHint;
        private set => SetProperty(ref _guideHint, value);
    }

    public bool IsPrimaryChooseAudio => PrimaryAction == PrimaryAction.ChooseAudio;

    public bool IsPrimaryEditLyrics => PrimaryAction == PrimaryAction.EditLyrics;

    public bool IsPrimaryStartSync => PrimaryAction == PrimaryAction.StartSync;

    public bool IsPrimaryStopSync => PrimaryAction == PrimaryAction.StopSync;

    public bool IsPrimaryClearSync => PrimaryAction == PrimaryAction.ClearSync;

    public bool IsPrimaryExport => PrimaryAction == PrimaryAction.Export;

    /// <summary>Se exportó el video de este proyecto. Vuelve a ser falso al cambiar de documento.</summary>
    [ObservableProperty]
    private bool _hasExported;

    public bool HasSyncMarks
    {
        get => _hasSyncMarks;
        private set => SetProperty(ref _hasSyncMarks, value);
    }

    public string ChooseAudioLabel
    {
        get => _chooseAudioLabel;
        private set => SetProperty(ref _chooseAudioLabel, value);
    }

    public string EditLyricsLabel
    {
        get => _editLyricsLabel;
        private set => SetProperty(ref _editLyricsLabel, value);
    }

    /// <summary>Texto sobre la línea de tiempo vacía; vacío cuando ya hay palabras que mostrar.</summary>
    public string TimelineEmptyText
    {
        get => _timelineEmptyText;
        private set
        {
            if (SetProperty(ref _timelineEmptyText, value))
                OnPropertyChanged(nameof(IsTimelineEmptyTextVisible));
        }
    }

    public bool IsTimelineEmptyTextVisible => TimelineEmptyText.Length > 0;

    /// <summary>
    /// «Datos de la canción» desplegado. Solo lo fija el viewmodel al cambiar de documento: lo que el
    /// usuario despliegue o escriba después no lo toca.
    /// </summary>
    [ObservableProperty]
    private bool _isSongDataExpanded;

    /// <summary>Las sugerencias (barra de pasos y frase) están activas. Cambiarlo escribe los ajustes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGuideBarVisible))]
    [NotifyPropertyChangedFor(nameof(IsSyncHintVisible))]
    private bool _hintsEnabled;

    public bool IsGuideBarVisible => HintsEnabled;

    /// <summary>Sin sugerencias solo queda la pista de sincronización de siempre.</summary>
    public bool IsSyncHintVisible => !HintsEnabled;

    /// <summary>El usuario ya vio la guía. Nunca vuelve a ser falso.</summary>
    public bool GuideSeen => _settings.GuideSeen;

    /// <summary>La guía superpuesta (Ayuda) está a la vista.</summary>
    [ObservableProperty]
    private bool _isGuideVisible;

    partial void OnHintsEnabledChanged(bool value)
    {
        _settings.HintsEnabled = value;
        if (_adoptingHints)
            return;

        _hintsChangedSinceWrite = true;
        UpdateSettings();
    }

    partial void OnHasExportedChanged(bool value) => RefreshSyncState();

    partial void OnAudioMissingTextChanged(string value) => RefreshSyncState();

    // Durante la pasada la frase es la línea de estado, que cambia con cada marca.
    partial void OnStatusTextChanged(string value)
    {
        if (GuideState == GuideState.Syncing)
            GuideHint = value;
    }

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void ShowGuide() => IsGuideVisible = true;

    [RelayCommand]
    private void CloseGuide()
    {
        IsGuideVisible = false;
        MarkGuideSeen();
        PersistGuideSeen();
    }

    /// <summary>Marca la guía como vista solo en memoria: viaja con la próxima escritura de ajustes.</summary>
    private void MarkGuideSeen()
    {
        if (_settings.GuideSeen)
            return;

        _settings.GuideSeen = true;
        OnPropertyChanged(nameof(GuideSeen));
    }

    private void PersistGuideSeen()
    {
        if (_settings.GuideSeen && !_guideSeenPersisted)
            UpdateSettings();
    }

    /// <summary>Lo que hay que reponer cuando el documento se sustituye entero (Nuevo, Abrir, recuperar).</summary>
    private void ResetGuideForDocument(SongMetadata metadata)
    {
        HasExported = false;
        IsSongDataExpanded = metadata.Title.Length > 0 || metadata.Artist.Length > 0 || metadata.Album.Length > 0;
    }

    private void UpdateGuide(TimingStats stats, SyncStartPlan? plan)
    {
        var facts = new GuideFacts(
            IsSyncing,
            IsLoadingAudio,
            HasAudio,
            IsAudioMissing,
            stats.TotalWords,
            stats.SyncedWords,
            plan is { Outcome: SyncStartOutcome.NoRoom or SyncStartOutcome.PastAudioEnd },
            HasExported);
        var snapshot = GuideRules.Evaluate(facts);

        GuideState = snapshot.State;
        GuideStep = snapshot.CurrentStep;
        PrimaryAction = snapshot.PrimaryAction;
        GuideHint = BuildGuideHint(snapshot.State, stats);

        foreach (var item in GuideSteps)
            item.State = GuideRules.StepState(item.Step, facts, snapshot);

        HasSyncMarks = stats.SyncedWords > 0;
        ChooseAudioLabel = HasAudio ? Strings.ChooseAudioChange : Strings.ChooseAudio;
        EditLyricsLabel = stats.TotalWords > 0 ? Strings.EditLyrics : Strings.EditLyricsWrite;
        TimelineEmptyText = !HasAudio
            ? Strings.TimelineEmptyHint
            : stats.SyncedWords == 0 ? Strings.TimelineEmptyNotSynced : "";

        ShowGuideCommand.NotifyCanExecuteChanged();
        RefreshGuidePresentation();
    }

    private string BuildGuideHint(GuideState state, TimingStats stats) => state switch
    {
        GuideState.NeedAudio => Strings.GuideHintNeedAudio,
        GuideState.LoadingAudio => Strings.GuideHintLoadingAudio,
        GuideState.AudioMissing => Strings.GuideHintAudioMissing,
        GuideState.NeedLyrics => Strings.GuideHintNeedLyrics,
        GuideState.ReadyToSync => Strings.GuideHintReadyToSync,
        GuideState.SyncPartial => stats.UnsyncedWords == 1
            ? Strings.GuideHintSyncPartialOne
            : string.Format(Strings.GuideHintSyncPartialMany, stats.UnsyncedWords),
        GuideState.Syncing => StatusText,
        GuideState.SyncBlocked => SyncHint,
        GuideState.Review => Strings.GuideHintReview,
        _ => Strings.GuideHintExported,
    };

    private void NotifyPrimaryFlag(PrimaryAction action)
    {
        var name = action switch
        {
            PrimaryAction.ChooseAudio => nameof(IsPrimaryChooseAudio),
            PrimaryAction.EditLyrics => nameof(IsPrimaryEditLyrics),
            PrimaryAction.StartSync => nameof(IsPrimaryStartSync),
            PrimaryAction.StopSync => nameof(IsPrimaryStopSync),
            PrimaryAction.ClearSync => nameof(IsPrimaryClearSync),
            PrimaryAction.Export => nameof(IsPrimaryExport),
            _ => null,
        };

        if (name is not null)
            OnPropertyChanged(name);
    }
}
