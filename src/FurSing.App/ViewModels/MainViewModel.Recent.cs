using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.Core.Settings;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly IShellIntegration _shell;
    private List<string> _shownRecent = [];
    private bool _settingsWriteFailed;
    private bool _hintsChangedSinceWrite;
    private bool _adoptingHints;
    private bool _adoptingSettings;

    // Los ajustes tal como estaban en disco en la última lectura o escritura: lo que difiera de ellos en
    // memoria lo cambió esta ventana y es lo único que una escritura debe imponer al disco.
    private AppSettings _persisted;

    /// <summary>Proyectos recientes, el más reciente primero.</summary>
    public ObservableCollection<RecentProjectItem> RecentProjects { get; } = [];

    public bool HasRecentProjects => RecentProjects.Count > 0;

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private async Task OpenRecentAsync(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return;

        if (!File.Exists(path))
        {
            _dialogs.ShowError(string.Format(Strings.RecentMissing, path));
            UpdateSettings(removePath: path);
            return;
        }

        await OpenProjectAsync(path);
    }

    private void RegisterRecent(string path) => UpdateSettings(addPath: Path.GetFullPath(path));

    /// <summary>
    /// Única vía de escritura del archivo de ajustes. Parte de lo que haya en disco, porque otra ventana
    /// de FurSing pudo cambiarlo desde que se leyó: la lista de recientes, la guía vista (nunca vuelve a
    /// falso) y cada ajuste (salvo los que esta ventana haya cambiado desde su última escritura, que se
    /// imponen). Lo que cambió otra ventana se adopta también aquí.
    /// </summary>
    private void UpdateSettings(string? addPath = null, string? removePath = null)
    {
        // Adoptar un valor de otra ventana dispara los mismos manejadores que un cambio propio.
        if (_adoptingSettings)
            return;

        // Tras un guardado fallido la lista en memoria tiene entradas que el disco no tiene: manda ella.
        var diskSettings = _settingsWriteFailed ? null : AppSettingsStore.TryLoad(_settingsFilePath);
        var onDisk = diskSettings?.RecentProjects;
        var recentOnly = addPath is not null || removePath is not null;
        if (diskSettings is not null)
        {
            _settings.RecentProjects = [.. diskSettings.RecentProjects];
            AdoptGuideAndHints(diskSettings);
            AdoptOtherSettings(diskSettings);
        }

        var list = _settings.RecentProjects;
        if (addPath is not null)
            RecentProjectList.Add(list, addPath);
        if (removePath is not null)
            RecentProjectList.Remove(list, removePath);

        if (!recentOnly || onDisk is null || !list.SequenceEqual(onDisk, StringComparer.Ordinal))
        {
            try
            {
                AppSettingsStore.Save(_settings, _settingsFilePath);
                _settingsWriteFailed = false;
                _guideSeenPersisted = _settings.GuideSeen;
                _persisted = CloneSettings(_settings);
                _hintsChangedSinceWrite = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                           or NotSupportedException or InvalidOperationException)
            {
                // Además de los fallos de disco, el escritor de JSON rechaza textos con caracteres sueltos no válidos.
                _settingsWriteFailed = true;
                // El valor sigue valiendo durante esta sesión.
                StatusText = Strings.StatusSettingsSaveFailed;
            }
        }

        ShowRecent(list);
    }

    private void AdoptOtherSettings(AppSettings disk)
    {
        _adoptingSettings = true;
        try
        {
            if (disk.Theme != _settings.Theme && _settings.Theme == _persisted.Theme)
            {
                _settings.Theme = disk.Theme;
                _appearance.ApplyTheme(disk.Theme);
                OnPropertyChanged(nameof(AppTheme));
            }

            if (disk.AppIcon != _settings.AppIcon && _settings.AppIcon == _persisted.AppIcon)
            {
                _settings.AppIcon = disk.AppIcon;
                _appearance.ApplyIcon(disk.AppIcon);
                OnPropertyChanged(nameof(AppIcon));
            }

            if (disk.LatencyCompensationMs != _settings.LatencyCompensationMs
                && _settings.LatencyCompensationMs == _persisted.LatencyCompensationMs)
                LatencyCompensationMs = disk.LatencyCompensationMs;

            if (disk.PhraseEndCapMs != _settings.PhraseEndCapMs && _settings.PhraseEndCapMs == _persisted.PhraseEndCapMs)
                PhraseEndCapMs = disk.PhraseEndCapMs;

            if (disk.PreviewQuality != _settings.PreviewQuality && _settings.PreviewQuality == _persisted.PreviewQuality)
                PreviewQuality = FromId(disk.PreviewQuality);

            if (disk.PreviewFps != _settings.PreviewFps && _settings.PreviewFps == _persisted.PreviewFps)
                PreviewFps = disk.PreviewFps;

            if (disk.TranscriptionQuality != _settings.TranscriptionQuality
                && _settings.TranscriptionQuality == _persisted.TranscriptionQuality)
            {
                _settings.TranscriptionQuality = disk.TranscriptionQuality;
                Transcription.AdoptQuality(TranscriptionQualityIds.FromId(disk.TranscriptionQuality));
            }
        }
        finally
        {
            _adoptingSettings = false;
        }

        _persisted = CloneSettings(_settings);
    }

    private static AppSettings CloneSettings(AppSettings source) => new()
    {
        LatencyCompensationMs = source.LatencyCompensationMs,
        PhraseEndCapMs = source.PhraseEndCapMs,
        RecentProjects = [.. source.RecentProjects],
        GuideSeen = source.GuideSeen,
        HintsEnabled = source.HintsEnabled,
        Theme = source.Theme,
        AppIcon = source.AppIcon,
        PreviewQuality = source.PreviewQuality,
        PreviewFps = source.PreviewFps,
        TranscriptionQuality = source.TranscriptionQuality,
    };

    private void AdoptGuideAndHints(AppSettings disk)
    {
        if (disk.GuideSeen && !_settings.GuideSeen)
        {
            _settings.GuideSeen = true;
            OnPropertyChanged(nameof(GuideSeen));
        }

        if (_hintsChangedSinceWrite || disk.HintsEnabled == _settings.HintsEnabled)
            return;

        // Adoptar lo de otra ventana no cuenta como un cambio propio ni vuelve a escribir.
        _adoptingHints = true;
        try
        {
            HintsEnabled = disk.HintsEnabled;
        }
        finally
        {
            _adoptingHints = false;
        }
    }

    private void ShowRecent(List<string> list, bool force = false)
    {
        if (!force && list.SequenceEqual(_shownRecent, StringComparer.Ordinal))
            return;

        var hadAny = HasRecentProjects;
        _shownRecent = [.. list];
        RecentProjects.Clear();
        foreach (var path in _shownRecent)
            RecentProjects.Add(RecentProjectItem.FromPath(path));

        if (hadAny != HasRecentProjects)
            OnPropertyChanged(nameof(HasRecentProjects));

        _shell.SetRecentProjects([.. _shownRecent]);
    }
}
