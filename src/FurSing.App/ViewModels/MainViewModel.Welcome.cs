using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel
{
    /// <summary>La pantalla de bienvenida está a la vista. Una vez oculta no vuelve sola.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveAsCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectModuleCommand))]
    private bool _isWelcomeVisible = true;

    private bool _skippingWelcome;
    private bool _persistGuideSeenOnHide;

    [RelayCommand]
    private void DismissWelcome()
    {
        IsWelcomeVisible = false;
        PersistGuideSeen();
    }

    /// <summary>Hace lo mismo que elegir el audio; si se cancela el selector, la bienvenida sigue a la vista.</summary>
    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private async Task WelcomeStartAsync()
    {
        _persistGuideSeenOnHide = true;
        try
        {
            await ChooseAudioAsync();
        }
        finally
        {
            _persistGuideSeenOnHide = false;
        }
    }

    /// <summary>Oculta la bienvenida sin dar la guía por vista (la app arranca con archivos en la línea de comandos).</summary>
    public void SkipWelcome()
    {
        _skippingWelcome = true;
        try
        {
            IsWelcomeVisible = false;
        }
        finally
        {
            _skippingWelcome = false;
        }
    }

    partial void OnIsWelcomeVisibleChanged(bool value)
    {
        // Detrás de la bienvenida no se elige módulo: al salir se abre el del paso actual de la guía.
        if (!value)
            ShowModule(ModuleOf(GuideStep));

        if (value || _skippingWelcome)
            return;

        MarkGuideSeen();
        if (_persistGuideSeenOnHide)
            PersistGuideSeen();
    }

    partial void OnIsLoadingAudioChanged(bool value)
    {
        ImportSubtitlesCommand.NotifyCanExecuteChanged();
        RefreshSyncState();
        if (value)
            IsWelcomeVisible = false;
    }
}
