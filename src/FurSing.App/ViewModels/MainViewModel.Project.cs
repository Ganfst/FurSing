using System.IO;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.Core.Model;
using FurSing.Core.Persistence;
using FurSing.Core.Timing;
using FurSing.Media;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel
{
    // Diferencia de duración a partir de la cual se avisa de que el audio quizá no es el mismo.
    private const int DurationMismatchToleranceMs = 500;

    private bool _isApplyingProject;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TitleDisplay))]
    private string _title = "";

    /// <summary>El título para mostrar: el nombre de una canción sin título si no se escribió ninguno.</summary>
    public string TitleDisplay => string.IsNullOrWhiteSpace(Title) ? Strings.UntitledProject : Title.Trim();

    [ObservableProperty]
    private string _artist = "";

    [ObservableProperty]
    private string _album = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAudioMissing))]
    private string _audioMissingText = "";

    /// <summary>El proyecto hace referencia a un audio que no se pudo cargar.</summary>
    public bool IsAudioMissing => AudioMissingText.Length > 0;

    /// <summary>
    /// Abre archivos soltados en la ventana o recibidos como argumentos. El primer <c>.fursing</c> gana
    /// sobre todo lo demás; si no hay ninguno, el primer audio se carga y el primer <c>.txt</c> se
    /// lleva al editor de letra.
    /// </summary>
    public async Task OpenFilesAsync(IReadOnlyList<string> paths)
    {
        if (IsSyncing)
            return;

        if (paths.Count > 0)
            IsWelcomeVisible = false;

        var project = paths.FirstOrDefault(IsProjectFile);
        if (project is not null)
        {
            await OpenProjectAsync(project);
            return;
        }

        var audio = paths.FirstOrDefault(AudioFormats.IsSupported);
        var lyrics = paths.FirstOrDefault(LyricsFiles.IsLyricsFile);
        var subtitles = paths.FirstOrDefault(LyricsFiles.IsSubtitleFile);
        var image = paths.FirstOrDefault(IsImageFile);

        if (audio is null && lyrics is null && subtitles is null)
        {
            if (image is not null)
                SetBackground(image);
            else if (paths.Count > 0)
                _dialogs.ShowError(string.Format(Strings.UnsupportedFile, Path.GetFileName(paths[0])));
            return;
        }

        if (audio is not null)
        {
            var version = _document.Version;
            await LoadAudioAsync(audio);

            // Si mientras se decodificaba se abrió otro proyecto o se cerró la app, la letra que
            // venía con ese audio ya no va con lo que hay ahora.
            if (_disposed || _document.Version != version)
                return;
        }

        if (subtitles is not null)
            ImportSubtitleFile(subtitles);
        else if (lyrics is not null)
            OpenLyricsFile(lyrics);

        if (image is not null)
            SetBackground(image);
    }

    /// <summary>Al cerrar la ventana: devuelve <c>false</c> si el usuario cancela y hay que seguir abierto.</summary>
    internal bool ConfirmClose()
    {
        // Antes de tocar nada: si el usuario decide quedarse, la sincronización y los cambios siguen como estaban.
        if (!Transcription.ConfirmLeave())
            return false;

        StopSync(SyncStopReason.Closing);
        if (!ConfirmDiscardChanges())
            return false;

        // Un cierre normal no deja copia de seguridad; solo un cierre sin pasar por aquí parece una caída.
        DeleteOwnAutosaveFiles();
        return true;
    }

    /// <summary>
    /// Si hay cambios sin guardar pregunta qué hacer con ellos. Devuelve <c>true</c> si se puede
    /// continuar (no había cambios, se guardaron o se descartan).
    /// </summary>
    internal bool ConfirmDiscardChanges()
    {
        if (!_document.IsDirty)
            return true;

        return _dialogs.AskSaveChanges(ProjectName) switch
        {
            SaveChangesChoice.Save => TrySave(),
            SaveChangesChoice.DontSave => true,
            _ => false,
        };
    }

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void New() => NewProject();

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private async Task OpenAsync()
    {
        if (_dialogs.PickProjectToOpen(GetOpenDirectory()) is { } path)
            await OpenProjectAsync(path);
    }

    // Con la bienvenida a la vista el editor está oculto: guardar actuaría sobre algo que el usuario no ve.
    private bool CanSaveProject => CanEditProject && !IsWelcomeVisible;

    [RelayCommand(CanExecute = nameof(CanSaveProject))]
    private void Save() => TrySave();

    [RelayCommand(CanExecute = nameof(CanSaveProject))]
    private void SaveAs() => TrySaveAs();

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private async Task ChooseAudioAsync()
    {
        if (_dialogs.PickAudioFile() is { } path)
            await LoadAudioAsync(path);
    }

    internal void NewProject()
    {
        if (IsSyncing || !ConfirmDiscardChanges())
            return;

        ResetSession();
        _document.Replace(new KaraokeProject(), null, dirty: false);
        ResetGuideForDocument(_document.Project.Metadata);
        DeleteOwnAutosaveFiles();
        ApplyStyle(_document.Project.Style);
        RebuildLyricItems();
        SelectCurrentModule();
        StatusText = Strings.StatusNewProject;
    }

    /// <summary>Guarda en el archivo actual; sin archivo, pide uno. Devuelve <c>false</c> si no se guardó.</summary>
    internal bool TrySave() => _document.FilePath is { } path ? WriteProject(path) : TrySaveAs();

    internal bool TrySaveAs()
    {
        var picked = _dialogs.PickProjectToSave(GetSaveDirectory(), GetSuggestedName());
        return picked is not null && WriteProject(Path.GetFullPath(picked));
    }

    private bool WriteProject(string path)
    {
        try
        {
            ProjectFile.Save(_document.Project, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException or InvalidOperationException)
        {
            // Además de los fallos de disco, el escritor de JSON rechaza textos con caracteres
            // sueltos no válidos. Un guardado fallido nunca debe cerrar la app con el trabajo dentro.
            _dialogs.ShowError(string.Format(Strings.ProjectSaveFailed, path));
            return false;
        }

        _document.MarkSaved(path);
        DeleteOwnAutosaveFiles();
        RegisterRecent(path);
        StatusText = Strings.StatusSaved;
        return true;
    }

    /// <summary>Abre un proyecto. No cambia nada si el archivo no se puede leer o el usuario cancela.</summary>
    internal async Task OpenProjectAsync(string path)
    {
        if (IsSyncing)
            return;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            // Una ruta mal formada recibida como argumento.
            _dialogs.ShowError(string.Format(Strings.ProjectReadFailed, path));
            return;
        }

        var project = ReadProject(fullPath);
        if (project is null)
            return;

        var wasDirty = _document.IsDirty;
        if (!ConfirmDiscardChanges())
            return;

        // El usuario pudo guardar justo encima de este mismo archivo: se vuelve a leer.
        if (wasDirty && (project = ReadProject(fullPath)) is null)
            return;

        await LoadProjectAsync(project, fullPath, fullPath, recovered: false);
    }

    /// <summary>
    /// Pone un proyecto ya leído como el documento actual. Una copia de seguridad recuperada se
    /// diferencia en que siempre queda con cambios pendientes, no entra en los recientes y su estado
    /// final es el de «recuperado». Devuelve <c>false</c> si otro proyecto ocupó su lugar a mitad de la carga.
    /// </summary>
    /// <param name="locatePath">Archivo junto al que se busca el audio si falta.</param>
    /// <param name="documentPath">Archivo del documento, o <c>null</c> si el proyecto no tiene.</param>
    private async Task<bool> LoadProjectAsync(KaraokeProject project, string locatePath, string? documentPath, bool recovered)
    {
        ResetSession();
        var repairs = LyricsTiming.Normalize(project.Lines, _settings.PhraseEndCapMs);
        _document.Replace(project, documentPath, dirty: recovered || repairs > 0);
        ResetGuideForDocument(project.Metadata);

        // Los archivos de autoguardado describían el proyecto anterior.
        DeleteOwnAutosaveFiles();
        if (!recovered)
            RegisterRecent(documentPath!);
        var version = _document.Version;

        RebuildLyricItems();
        ApplyMetadata(project.Metadata);
        ApplyStyle(project.Style);

        if (project.Audio is { } reference
            && !await RelinkAudioAsync(reference.Path, locatePath, version)
            && (_disposed || _document.Version != version))
        {
            // Otro proyecto ocupó el lugar de este (o se cerró la app): no se toca nada más. Si lo
            // único que pasó es que otra carga de audio se adelantó, el proyecto sigue siendo este.
            return false;
        }

        SelectCurrentModule();
        if (recovered)
        {
            StatusText = Strings.StatusRecovered;
            return true;
        }

        var name = Path.GetFileNameWithoutExtension(documentPath!);
        StatusText = repairs > 0
            ? string.Format(Strings.StatusOpenedRepaired, name, repairs)
            : string.Format(Strings.StatusOpened, name);

        // El aviso de que faltan archivos del fondo no debe quedar tapado por el de «proyecto abierto».
        if (BackgroundStatusWhenMissing() is { } backgroundMissing)
            StatusText = backgroundMissing;
        return true;
    }

    private KaraokeProject? ReadProject(string fullPath)
    {
        var fileName = Path.GetFileName(fullPath);
        try
        {
            return ProjectFile.Load(fullPath);
        }
        catch (ProjectFormatException ex)
        {
            var format = ex.Error switch
            {
                ProjectFormatError.InvalidJson => Strings.ProjectInvalidJson,
                ProjectFormatError.InvalidFormatVersion => Strings.ProjectInvalidVersion,
                ProjectFormatError.UnsupportedVersion => Strings.ProjectUnsupportedVersion,
                _ => Strings.ProjectInvalidContent,
            };
            _dialogs.ShowError(string.Format(format, fileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError(string.Format(Strings.ProjectReadFailed, fileName));
        }

        return null;
    }

    /// <summary>
    /// Carga el audio de un proyecto recién abierto. Si falta o no se puede decodificar, ofrece
    /// elegir otro archivo mientras el usuario quiera. Devuelve <c>false</c> si la operación quedó
    /// obsoleta (otro proyecto ocupó su lugar).
    /// </summary>
    private async Task<bool> RelinkAudioAsync(string storedPath, string projectPath, int version)
    {
        var originalName = Path.GetFileName(storedPath);
        var audioPath = storedPath;

        while (true)
        {
            var missing = !File.Exists(audioPath);
            if (!missing)
            {
                var result = await LoadIntoPlayerAsync(audioPath, version);
                if (result == AudioLoadResult.Cancelled)
                    return false;

                if (result == AudioLoadResult.Loaded)
                {
                    ApplyLoadedAudio(audioPath, warnOnMismatch: true);
                    return true;
                }
            }

            var prompt = missing ? Strings.AudioMissingPrompt : Strings.AudioUndecodablePrompt;
            if (!_dialogs.Confirm(string.Format(prompt, Path.GetFileName(audioPath)))
                || _dialogs.PickAudioFile(Path.GetDirectoryName(projectPath),
                    string.Format(Strings.LocateAudioDialogTitle, originalName)) is not { } picked)
            {
                // El proyecto se queda abierto sin audio y conserva su referencia.
                AudioMissingText = string.Format(Strings.AudioMissingHint, originalName);
                return true;
            }

            audioPath = Path.GetFullPath(picked);
        }
    }

    /// <summary>Carga un audio elegido por el usuario (botón o arrastre) y lo asocia al proyecto.</summary>
    private async Task LoadAudioAsync(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var project = _document.Project;

        // Cambiar el audio de una letra ya sincronizada puede dejar los tiempos sin sentido.
        var replacesSyncedAudio = project.Audio is { } current
                                  && !SamePath(current.Path, fullPath)
                                  && LyricsTiming.Count(project.Lines).SyncedWords > 0;
        if (replacesSyncedAudio
            && !_dialogs.Confirm(string.Format(Strings.ConfirmReplaceAudio, Path.GetFileName(project.Audio!.Path))))
        {
            return;
        }

        switch (await LoadIntoPlayerAsync(fullPath, _document.Version))
        {
            case AudioLoadResult.Loaded:
                // Quien acaba de confirmar el cambio de audio ya sabe que puede durar distinto.
                ApplyLoadedAudio(fullPath, warnOnMismatch: !replacesSyncedAudio);
                break;
            case AudioLoadResult.Failed:
                _dialogs.ShowError(string.Format(Strings.AudioLoadFailed, Path.GetFileName(fullPath)));

                // Si esta carga se adelantó a la del audio propio del proyecto recién abierto, este se
                // quedó sin cargar: se avisa en la tarjeta, igual que cuando el archivo falta.
                if (!_player.HasAudio && _document.Project.Audio is { } reference)
                    AudioMissingText = string.Format(Strings.AudioMissingHint, Path.GetFileName(reference.Path));
                break;
        }
    }

    /// <summary>
    /// Decodifica el audio en el reproductor sin tocar el proyecto. Una carga cancelada, o que
    /// terminó cuando el proyecto ya era otro, devuelve <see cref="AudioLoadResult.Cancelled"/>.
    /// </summary>
    private async Task<AudioLoadResult> LoadIntoPlayerAsync(string path, int version)
    {
        // Una carga nueva sustituye a la que estuviera en curso.
        _audioLoad?.Cancel();
        var load = _audioLoad = new CancellationTokenSource();
        IsLoadingAudio = true;

        var result = AudioLoadResult.Loaded;
        try
        {
            await _player.LoadAsync(path, load.Token);
        }
        catch (OperationCanceledException)
        {
            result = AudioLoadResult.Cancelled;
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException
                                       or InvalidDataException or OutOfMemoryException or OverflowException
                                       or InvalidOperationException or NotSupportedException
                                       or ArgumentException or InvalidCastException)
        {
            // Archivo dañado o con un formato distinto al de su extensión (COMException de Media
            // Foundation), ilegible, vacío o demasiado grande para decodificarlo en memoria
            // (OutOfMemoryException, u OverflowException por encima de 2 GB). Los cuatro últimos
            // tipos son los que deja escapar la interoperabilidad con Media Foundation ante
            // formatos raros. El reproductor conserva el audio anterior.
            result = AudioLoadResult.Failed;
        }
        finally
        {
            // Pase lo que pase, el indicador de carga no puede quedarse encendido.
            if (ReferenceEquals(_audioLoad, load))
                IsLoadingAudio = false;
        }

        // Si mientras tanto se abrió otro proyecto, esta carga ya no importa: no se toca nada.
        if (_disposed || load.IsCancellationRequested || _document.Version != version)
            return AudioLoadResult.Cancelled;

        return result;
    }

    private void ApplyLoadedAudio(string fullPath, bool warnOnMismatch)
    {
        var project = _document.Project;
        var durationMs = LyricsTiming.ToMilliseconds(_player.Duration);
        var previous = project.Audio;

        var isMismatch = warnOnMismatch
                         && previous is { DurationMs: > 0 }
                         && Math.Abs(durationMs - previous.DurationMs) > DurationMismatchToleranceMs
                         && LyricsTiming.Count(project.Lines).SyncedWords > 0;
        var storedDurationMs = previous?.DurationMs ?? 0;

        if (previous is null || !SamePath(previous.Path, fullPath) || previous.DurationMs != durationMs)
            _document.MarkDirty();

        project.Audio = new AudioReference { Path = fullPath, DurationMs = durationMs };
        Transcription.OnAudioLoaded(fullPath, durationMs);

        // La posición vuelve a cero antes de cambiar la duración: si la duración nueva fuera menor
        // que la posición anterior, la barra recortaría el valor y eso se tomaría por un salto.
        SetPlaying(false);
        AudioFileName = Path.GetFileName(fullPath);
        DurationSeconds = _player.Duration.TotalSeconds;
        HasAudio = true;
        AudioMissingText = "";

        // Al sustituir un audio por otro HasAudio no cambia, y la forma de onda sí.
        NotifyAudioChanged();
        _cursorPlacedWhilePaused = false;
        UpdateHighlight();
        RefreshSyncState();

        if (isMismatch)
        {
            _dialogs.ShowError(string.Format(
                Strings.AudioDurationMismatch,
                FormatTime(durationMs / 1000.0),
                FormatTime(storedDurationMs / 1000.0)));
        }
    }

    /// <summary>
    /// Deja la sesión en blanco. El orden importa: primero se descarga el audio y solo después se
    /// reinician la posición y la duración; al revés, la barra movería el audio antiguo.
    /// </summary>
    private void ResetSession()
    {
        Transcription.OnProjectReset();
        StopSync(SyncStopReason.Silent);
        _audioLoad?.Cancel();
        _audioLoad = null;
        _player.Unload();

        _isScrubbing = false;
        SetPlaying(false);
        DurationSeconds = 0;
        HasAudio = false;
        AudioFileName = "";
        IsLoadingAudio = false;
        AudioMissingText = "";

        _cursorPlacedWhilePaused = false;
        Lyrics.Rebuild([]);
        HasLyrics = false;
        ClearSelectedWord();
        ApplyMetadata(new SongMetadata());
        RefreshSyncState();
    }

    private void ApplyMetadata(SongMetadata metadata)
    {
        _isApplyingProject = true;
        try
        {
            Title = metadata.Title;
            Artist = metadata.Artist;
            Album = metadata.Album;
        }
        finally
        {
            _isApplyingProject = false;
        }
    }

    partial void OnTitleChanged(string value) => WriteMetadata(metadata => metadata.Title = value);

    partial void OnArtistChanged(string value) => WriteMetadata(metadata => metadata.Artist = value);

    partial void OnAlbumChanged(string value) => WriteMetadata(metadata => metadata.Album = value);

    private void WriteMetadata(Action<SongMetadata> write)
    {
        if (_isApplyingProject)
            return;

        write(_document.Project.Metadata);
        _document.MarkDirty();

        // La portada muestra el título, el artista y el álbum.
        StyleVersion++;
    }

    private string? GetSaveDirectory()
    {
        if (GetCurrentFileDirectory() is { } directory)
            return directory;

        if (string.IsNullOrEmpty(DefaultProjectsFolder))
            return null;

        try
        {
            Directory.CreateDirectory(DefaultProjectsFolder);
            return DefaultProjectsFolder;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException)
        {
            return null;
        }
    }

    private string? GetOpenDirectory() =>
        GetCurrentFileDirectory()
        ?? (!string.IsNullOrEmpty(DefaultProjectsFolder) && Directory.Exists(DefaultProjectsFolder)
            ? DefaultProjectsFolder
            : null);

    private string? GetCurrentFileDirectory() =>
        _document.FilePath is { } path && Path.GetDirectoryName(path) is { Length: > 0 } directory
            ? directory
            : null;

    private string GetSuggestedName()
    {
        var project = _document.Project;
        var title = project.Metadata.Title.Trim();
        var artist = project.Metadata.Artist.Trim();

        var name = title.Length > 0 && artist.Length > 0 ? $"{artist} - {title}"
            : title.Length > 0 ? title
            : project.Audio is { } audio ? Path.GetFileNameWithoutExtension(audio.Path)
            : Strings.UntitledProject;

        return FileNames.Sanitize(name, Strings.UntitledProject);
    }

    private static bool IsProjectFile(string path) =>
        string.Equals(Path.GetExtension(path), ProjectFile.Extension, StringComparison.OrdinalIgnoreCase);

    private static bool SamePath(string first, string second) =>
        string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}
