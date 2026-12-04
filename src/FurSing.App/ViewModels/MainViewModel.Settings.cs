using CommunityToolkit.Mvvm.Input;
using FurSing.App.Services;
using FurSing.Core.Settings;

namespace FurSing.App.ViewModels;

/// <summary>El tema y el icono de la aplicación, y la ventana de Ajustes que los cambia.</summary>
public sealed partial class MainViewModel
{
    private readonly IAppearance _appearance;

    // Una sola instancia: escucha a este viewmodel y reabrir Ajustes no debe acumular oyentes.
    private SettingsViewModel? _settingsViewModel;

    /// <summary>El tema vigente: <c>system</c>, <c>light</c> o <c>dark</c>.</summary>
    public string AppTheme => _settings.Theme;

    /// <summary>La variante del icono vigente.</summary>
    public string AppIcon => _settings.AppIcon;

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void OpenSettings()
    {
        _settingsViewModel ??= new SettingsViewModel(this);

        // Lo instalado puede haber cambiado desde fuera (el usuario instaló el runtime) desde la última vez.
        _settingsViewModel.Transcription.Refresh();
        _dialogs.ShowSettings(_settingsViewModel);
    }

    /// <summary>Aplica el tema y lo guarda. Un id desconocido se trata como «system».</summary>
    internal void ChangeTheme(string theme)
    {
        var id = AppThemes.Normalize(theme);
        if (id == _settings.Theme)
            return;

        _settings.Theme = id;
        _appearance.ApplyTheme(id);
        OnPropertyChanged(nameof(AppTheme));
        UpdateSettings();
    }

    /// <summary>Aplica la variante del icono y la guarda. Un id desconocido se trata como «violet».</summary>
    internal void ChangeIcon(string iconId)
    {
        var id = AppIconIds.Normalize(iconId);
        if (id == _settings.AppIcon)
            return;

        _settings.AppIcon = id;
        _appearance.ApplyIcon(id);
        OnPropertyChanged(nameof(AppIcon));
        UpdateSettings();
    }
}
