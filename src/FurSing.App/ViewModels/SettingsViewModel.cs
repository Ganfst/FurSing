using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using FurSing.App.Resources;
using FurSing.Core.Settings;

namespace FurSing.App.ViewModels;

/// <summary>
/// La ventana de Ajustes. Cada cambio se aplica y se guarda en el acto, a través del viewmodel principal;
/// la ventana solo se cierra.
/// </summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private ChoiceOption<string> _selectedTheme;
    private AppIconOption _selectedIcon;

    internal SettingsViewModel(MainViewModel main)
    {
        _main = main;
        Transcription = new TranscriptionSettingsViewModel(main.Transcription);

        Themes =
        [
            new(AppThemes.System, Strings.ThemeSystem),
            new(AppThemes.Light, Strings.ThemeLight),
            new(AppThemes.Dark, Strings.ThemeDark),
        ];
        _selectedTheme = Themes.First(theme => theme.Value == main.AppTheme);

        var current = main.AppIcon;
        Icons = [.. AppIconIds.All.Select(id => new AppIconOption(this, id, IconName(id), id == current))];
        _selectedIcon = Icons.First(icon => icon.Id == current);

        // Las sugerencias y la sincronización viven en el viewmodel principal: aquí solo se reflejan.
        _main.PropertyChanged += OnMainPropertyChanged;
    }

    /// <summary>La sección «Transcripción»: modelos, carpeta y runtime.</summary>
    public TranscriptionSettingsViewModel Transcription { get; }

    public IReadOnlyList<ChoiceOption<string>> Themes { get; }

    public ChoiceOption<string> SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            // Un cuadro combinado sin selección entrega null: se conserva el tema vigente.
            if (value is null || ReferenceEquals(value, _selectedTheme))
            {
                OnPropertyChanged();
                return;
            }

            _selectedTheme = value;
            OnPropertyChanged();
            _main.ChangeTheme(value.Value);
        }
    }

    /// <summary>Las seis variantes del icono, siempre en el mismo orden.</summary>
    public IReadOnlyList<AppIconOption> Icons { get; }

    public AppIconOption SelectedIcon
    {
        get => _selectedIcon;
        set
        {
            if (value is null || ReferenceEquals(value, _selectedIcon))
            {
                OnPropertyChanged();
                return;
            }

            _selectedIcon.SetSelected(false);
            _selectedIcon = value;
            value.SetSelected(true);
            OnPropertyChanged();
            _main.ChangeIcon(value.Id);
        }
    }

    /// <summary>Compensación de latencia al marcar, en milisegundos. El viewmodel principal la limita y la guarda.</summary>
    public int LatencyCompensationMs
    {
        get => _main.LatencyCompensationMs;
        set => _main.LatencyCompensationMs = value;
    }

    /// <summary>Tope del fin de la última palabra de una frase, en milisegundos.</summary>
    public int PhraseEndCapMs
    {
        get => _main.PhraseEndCapMs;
        set => _main.PhraseEndCapMs = value;
    }

    public bool HintsEnabled
    {
        get => _main.HintsEnabled;
        set => _main.HintsEnabled = value;
    }

    /// <summary>Vuelve a mostrar la guía superpuesta (el mismo comando de Ayuda).</summary>
    public ICommand ShowGuideCommand => _main.ShowGuideCommand;

    private void OnMainPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.LatencyCompensationMs)
            or nameof(MainViewModel.PhraseEndCapMs)
            or nameof(MainViewModel.HintsEnabled))
        {
            OnPropertyChanged(e.PropertyName);
        }
    }

    private static string IconName(string id) => id switch
    {
        AppIconIds.Midnight => Strings.IconMidnight,
        AppIconIds.Ember => Strings.IconEmber,
        AppIconIds.Graphite => Strings.IconGraphite,
        AppIconIds.Aurora => Strings.IconAurora,
        AppIconIds.Light => Strings.IconLight,
        _ => Strings.IconViolet,
    };
}
