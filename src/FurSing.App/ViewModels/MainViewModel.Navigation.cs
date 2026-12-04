using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;

namespace FurSing.App.ViewModels;

/// <summary>El carril de módulos y cómo la guía se presenta en él: selección, avance y acción principal.</summary>
public sealed partial class MainViewModel
{
    private AppModule _selectedModule = AppModule.Song;
    private StylePage _selectedStylePage = StylePage.Text;
    private ScenePage _selectedScenePage = ScenePage.Cover;
    private RelayCommand? _guidePrimaryCommand;

    /// <summary>Los seis módulos, siempre las mismas instancias: solo cambia su estado.</summary>
    public IReadOnlyList<ModuleNavItem> Modules { get; } =
    [
        new(AppModule.Song, Strings.NavSong, ""),
        new(AppModule.Lyrics, Strings.NavLyrics, ""),
        new(AppModule.Sync, Strings.NavSync, ""),
        new(AppModule.Style, Strings.NavStyle, ""),
        new(AppModule.Scene, Strings.NavScene, ""),
        new(AppModule.Export, Strings.NavExport, ""),
    ];

    /// <summary>
    /// El módulo a la vista. Mientras se sincroniza no se cambia desde la ventana: la pasada ocupa
    /// la pantalla de sincronía.
    /// </summary>
    public AppModule SelectedModule
    {
        get => _selectedModule;
        set
        {
            if ((IsSyncing || IsWelcomeVisible) && value != _selectedModule)
            {
                // El carril vuelve a mostrar el módulo vigente.
                OnPropertyChanged();
                return;
            }

            ShowModule(value);
        }
    }

    /// <summary>El nombre del módulo a la vista: el título del panel.</summary>
    public string SelectedModuleTitle => Modules.First(item => item.Module == _selectedModule).Title;

    public StylePage SelectedStylePage
    {
        get => _selectedStylePage;
        set => SetProperty(ref _selectedStylePage, value);
    }

    public ScenePage SelectedScenePage
    {
        get => _selectedScenePage;
        set => SetProperty(ref _selectedScenePage, value);
    }

    /// <summary>Pasos hechos entre los cinco, de 0 a 1.</summary>
    public double GuideProgress => GuideSteps.Count(step => step.State == GuideStepState.Done) / (double)GuideSteps.Count;

    /// <summary><c>PASO n DE 5</c> con el paso actual; con el video exportado, <c>LISTO</c>.</summary>
    public string GuideCaption => GuideState == GuideState.Exported
        ? Strings.GuideCaptionDone
        : string.Format(Strings.GuideCaptionFormat, (int)GuideStep + 1);

    public bool HasGuidePrimary => PrimaryAction != PrimaryAction.None;

    /// <summary>El texto del botón de la acción que la guía destaca; vacío si no hay ninguna.</summary>
    public string GuidePrimaryLabel => PrimaryAction switch
    {
        PrimaryAction.ChooseAudio => ChooseAudioLabel,
        PrimaryAction.EditLyrics => EditLyricsLabel,
        PrimaryAction.StartSync => StartSyncLabel,
        PrimaryAction.StopSync => Strings.StopSync,
        PrimaryAction.ClearSync => Strings.ClearSync,
        PrimaryAction.Export => Strings.ExportVideoButton,
        _ => "",
    };

    /// <summary>
    /// La acción principal de la guía: elige antes el módulo al que pertenece y después hace lo mismo
    /// que el botón de siempre.
    /// </summary>
    public ICommand GuidePrimaryCommand => _guidePrimaryCommand ??= CreateGuidePrimaryCommand();

    /// <summary>El módulo en que se hace un paso de la guía. «Revisa» y «Sincroniza» comparten módulo.</summary>
    public static AppModule ModuleOf(GuideStep step) => step switch
    {
        GuideStep.Audio => AppModule.Song,
        GuideStep.Lyrics => AppModule.Lyrics,
        GuideStep.Sync or GuideStep.Adjust => AppModule.Sync,
        _ => AppModule.Export,
    };

    [RelayCommand(CanExecute = nameof(CanSelectModule))]
    private void SelectModule(AppModule module) => ShowModule(module);

    private bool CanSelectModule => CanEditProject && !IsWelcomeVisible;

    /// <summary>Cambia de módulo sin la guarda de la sincronización: la usan las acciones del propio viewmodel.</summary>
    private void ShowModule(AppModule module)
    {
        SetProperty(ref _selectedModule, module, nameof(SelectedModule));
        OnPropertyChanged(nameof(SelectedModuleTitle));

        // También cuando el módulo ya era el vigente: así el primer llamado deja marcado el inicial.
        foreach (var item in Modules)
            item.IsSelected = item.Module == module;
    }

    /// <summary>Abre en el módulo del paso actual y en la primera página de Estilo y de Escena.</summary>
    private void SelectCurrentModule()
    {
        SelectedStylePage = StylePage.Text;
        SelectedScenePage = ScenePage.Cover;
        ShowModule(ModuleOf(GuideStep));
    }

    private void RefreshGuidePresentation()
    {
        var current = ModuleOf(GuideStep);
        foreach (var item in Modules)
        {
            item.IsCurrent = item.Module == current && item.Module is not (AppModule.Style or AppModule.Scene);
            item.IsDone = item.Module switch
            {
                AppModule.Song => StateOf(GuideStep.Audio) == GuideStepState.Done,
                AppModule.Lyrics => StateOf(GuideStep.Lyrics) == GuideStepState.Done,
                AppModule.Sync => StateOf(GuideStep.Sync) == GuideStepState.Done && StateOf(GuideStep.Adjust) == GuideStepState.Done,
                AppModule.Export => StateOf(GuideStep.Export) == GuideStepState.Done,
                _ => false,
            };
        }

        OnPropertyChanged(nameof(GuideProgress));
        OnPropertyChanged(nameof(GuideCaption));
        OnPropertyChanged(nameof(HasGuidePrimary));
        OnPropertyChanged(nameof(GuidePrimaryLabel));
        _guidePrimaryCommand?.NotifyCanExecuteChanged();
    }

    private GuideStepState StateOf(GuideStep step) => GuideSteps[(int)step].State;

    private RelayCommand CreateGuidePrimaryCommand()
    {
        // Cualquier cambio en lo que las acciones pueden hacer cambia también si el botón de la guía puede.
        foreach (var command in new IRelayCommand[] { ChooseAudioCommand, EditLyricsCommand, StartSyncCommand, ClearSyncCommand, ExportCommand })
            command.CanExecuteChanged += (_, _) => _guidePrimaryCommand?.NotifyCanExecuteChanged();

        return new RelayCommand(ExecuteGuidePrimary, CanExecuteGuidePrimary);
    }

    private bool CanExecuteGuidePrimary() => PrimaryAction switch
    {
        PrimaryAction.ChooseAudio => ChooseAudioCommand.CanExecute(null),
        PrimaryAction.EditLyrics => EditLyricsCommand.CanExecute(null),
        PrimaryAction.StartSync => StartSyncCommand.CanExecute(null),
        PrimaryAction.StopSync => IsSyncing,
        PrimaryAction.ClearSync => ClearSyncCommand.CanExecute(null),
        PrimaryAction.Export => ExportCommand.CanExecute(null),
        _ => false,
    };

    private void ExecuteGuidePrimary()
    {
        var action = PrimaryAction;
        if (!CanExecuteGuidePrimary())
            return;

        ShowModule(action switch
        {
            PrimaryAction.ChooseAudio => AppModule.Song,
            PrimaryAction.EditLyrics => AppModule.Lyrics,
            PrimaryAction.StartSync or PrimaryAction.StopSync or PrimaryAction.ClearSync => AppModule.Sync,
            _ => AppModule.Export,
        });

        switch (action)
        {
            case PrimaryAction.ChooseAudio:
                ChooseAudioCommand.Execute(null);
                break;
            case PrimaryAction.EditLyrics:
                EditLyricsCommand.Execute(null);
                break;
            case PrimaryAction.StartSync:
                StartSyncCommand.Execute(null);
                break;
            case PrimaryAction.StopSync:
                StopSync(SyncStopReason.UserStopped);
                break;
            case PrimaryAction.ClearSync:
                ClearSyncCommand.Execute(null);
                break;
            case PrimaryAction.Export:
                ExportCommand.Execute(null);
                break;
        }
    }
}
