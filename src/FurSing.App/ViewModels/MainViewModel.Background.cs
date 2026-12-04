using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Preview;
using FurSing.App.Resources;
using FurSing.App.Services;
using FurSing.Core.Audio;
using FurSing.Core.Model;
using FurSing.Rendering;

namespace FurSing.App.ViewModels;

/// <summary>El fondo de la escena (degradado, imagen, varias imágenes o video) y la fuente que la vista previa dibuja.</summary>
public sealed partial class MainViewModel
{
    private readonly IBackgroundSourceFactory _backgroundSources;

    private IBackgroundSource? _previewSource;
    private Func<int, float>? _audioLevel;
    private IReadOnlyList<string> _missingBackgroundNames = [];
    private bool _backgroundRebuildSuspended;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBackgroundImageMode))]
    [NotifyPropertyChangedFor(nameof(IsBackgroundSlideshowMode))]
    [NotifyPropertyChangedFor(nameof(IsBackgroundVideoMode))]
    private BackgroundMode _styleBackgroundMode;

    [ObservableProperty]
    private double _styleSlideSeconds;

    [ObservableProperty]
    private int _styleSlideTransitionMs;

    [ObservableProperty]
    private double _styleBackgroundDim;

    [ObservableProperty]
    private bool _styleBackgroundReactive;

    [ObservableProperty]
    private double _styleReactiveStrength;

    /// <summary>Lo que hay que decirle a quien edita el fondo: archivos que faltan, FFmpeg que no está. Vacío si no hay nada.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBackgroundNotice))]
    private string _backgroundNotice = "";

    public IReadOnlyList<ChoiceOption<BackgroundMode>> BackgroundModes { get; } =
    [
        new(BackgroundMode.Default, Strings.BackgroundModeDefault),
        new(BackgroundMode.Image, Strings.BackgroundModeImage),
        new(BackgroundMode.Slideshow, Strings.BackgroundModeSlideshow),
        new(BackgroundMode.Video, Strings.BackgroundModeVideo),
    ];

    public bool IsBackgroundImageMode => StyleBackgroundMode == BackgroundMode.Image;

    public bool IsBackgroundSlideshowMode => StyleBackgroundMode == BackgroundMode.Slideshow;

    public bool IsBackgroundVideoMode => StyleBackgroundMode == BackgroundMode.Video;

    public bool HasBackgroundNotice => BackgroundNotice.Length > 0;

    /// <summary>Las imágenes del pase de fondos, en orden.</summary>
    public ObservableCollection<BackgroundImageItem> BackgroundImageItems { get; } = [];

    public string BackgroundImagesSummary => BackgroundImageItems.Count switch
    {
        0 => Strings.BackgroundImagesNone,
        1 => Strings.BackgroundImagesOne,
        var count => string.Format(Strings.BackgroundImagesMany, count),
    };

    /// <summary>Nombre del video de fondo, o «Sin video».</summary>
    public string BackgroundVideoName => _document.Project.Style.BackgroundVideo is { Length: > 0 } path
        ? Path.GetFileName(path)
        : Strings.BackgroundVideoNone;

    /// <summary>El proyecto tiene un video de fondo elegido (aunque el archivo falte).</summary>
    public bool HasBackgroundVideo => !string.IsNullOrEmpty(_document.Project.Style.BackgroundVideo);

    /// <summary>La fuente del fondo de la vista previa; <c>null</c> dibuja el degradado. Es del viewmodel, que la libera.</summary>
    public IBackgroundSource? PreviewBackgroundSource => _previewSource;

    /// <summary>Volumen de la canción en cada instante para el fondo reactivo; <c>null</c> mientras no hay forma de onda.</summary>
    public Func<int, float>? PreviewAudioLevel => _audioLevel;

    partial void OnStyleBackgroundModeChanged(BackgroundMode value)
    {
        WriteStyle(style => style.BackgroundMode == value, style => style.BackgroundMode = value);
        RebuildBackgroundSource();
    }

    partial void OnStyleSlideSecondsChanged(double value)
    {
        var clamped = StyleLimits.ClampSlideSeconds(value);
        if (clamped != value)
        {
            StyleSlideSeconds = clamped;
            return;
        }

        WriteStyle(style => style.SlideSeconds == value, style => style.SlideSeconds = value);
        RebuildBackgroundSource();
    }

    partial void OnStyleSlideTransitionMsChanged(int value)
    {
        var clamped = StyleLimits.ClampSlideTransitionMs(value);
        if (clamped != value)
        {
            StyleSlideTransitionMs = clamped;
            return;
        }

        WriteStyle(style => style.SlideTransitionMs == value, style => style.SlideTransitionMs = value);
        RebuildBackgroundSource();
    }

    partial void OnStyleBackgroundDimChanged(double value)
    {
        var clamped = StyleLimits.ClampBackgroundDim(value);
        if (clamped != value)
        {
            StyleBackgroundDim = clamped;
            return;
        }

        WriteStyle(style => style.BackgroundDim == value, style => style.BackgroundDim = value);
    }

    partial void OnStyleBackgroundReactiveChanged(bool value) =>
        WriteStyle(style => style.BackgroundReactive == value, style => style.BackgroundReactive = value);

    partial void OnStyleReactiveStrengthChanged(double value)
    {
        var clamped = StyleLimits.ClampReactiveStrength(value);
        if (clamped != value)
        {
            StyleReactiveStrength = clamped;
            return;
        }

        WriteStyle(style => style.ReactiveStrength == value, style => style.ReactiveStrength = value);
    }

    /// <summary>Prepara las listas y la fuente del fondo del proyecto recién puesto, sin marcarlo como modificado.</summary>
    private void ApplyBackground(KaraokeStyle style)
    {
        BackgroundImageItems.Clear();
        foreach (var path in style.BackgroundImages)
            BackgroundImageItems.Add(new BackgroundImageItem(path));

        RebuildBackgroundSource();
        if (BackgroundStatusWhenMissing() is { } text)
            StatusText = text;
    }

    /// <summary>
    /// Crea la fuente del fondo del estilo actual y la publica; la anterior se libera después, cuando la vista previa
    /// ya no la usa. Sin efecto mientras se carga un proyecto o se ajustan varias cosas a la vez: quien lo hace
    /// llama al final.
    /// </summary>
    private void RebuildBackgroundSource()
    {
        if (_isApplyingProject || _backgroundRebuildSuspended)
            return;

        var style = _document.Project.Style;
        string? ffmpeg = null;
        var (width, height) = PreviewVideoSize.For(PreviewQuality);
        if (style.BackgroundMode == BackgroundMode.Video && HasBackgroundVideo)
            ffmpeg = _ffmpegLocator();

        var source = _backgroundSources.Create(style, ffmpeg, width, height, PreviewVideoSize.FramesPerSecond(PreviewFps), exportMode: false);
        var previous = _previewSource;
        _previewSource = source;

        _missingBackgroundNames = FindMissingBackgroundFiles(style, source);
        BackgroundNotice = BuildNotice(style, ffmpeg);

        OnPropertyChanged(nameof(PreviewBackgroundSource));
        OnPropertyChanged(nameof(BackgroundName));
        OnPropertyChanged(nameof(HasBackground));
        OnPropertyChanged(nameof(BackgroundVideoName));
        OnPropertyChanged(nameof(HasBackgroundVideo));
        OnPropertyChanged(nameof(BackgroundImagesSummary));
        NotifyBackgroundCommands();

        previous?.Dispose();
    }

    /// <summary>Los archivos del fondo que se usa y no están (o, una imagen, no se pueden leer).</summary>
    private IReadOnlyList<string> FindMissingBackgroundFiles(KaraokeStyle style, IBackgroundSource? source)
    {
        switch (style.BackgroundMode)
        {
            case BackgroundMode.Image when !string.IsNullOrEmpty(style.Background):
                return source is null || !File.Exists(style.Background) ? [Path.GetFileName(style.Background)] : [];
            case BackgroundMode.Slideshow:
                return [.. style.BackgroundImages.Where(path => !File.Exists(path)).Select(path => Path.GetFileName(path) ?? path)];
            case BackgroundMode.Video when !string.IsNullOrEmpty(style.BackgroundVideo):
                return File.Exists(style.BackgroundVideo) ? [] : [Path.GetFileName(style.BackgroundVideo)];
            default:
                return [];
        }
    }

    private string BuildNotice(KaraokeStyle style, string? ffmpeg)
    {
        var lines = new List<string>();
        if (_missingBackgroundNames.Count > 0)
            lines.Add(string.Format(Strings.BackgroundNoticeMissing, string.Join(", ", _missingBackgroundNames)));

        if (style.BackgroundMode == BackgroundMode.Video && HasBackgroundVideo && ffmpeg is null)
            lines.Add(Strings.BackgroundNoticeFfmpeg);

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>El aviso de la barra de estado cuando faltan archivos del fondo, o <c>null</c>.</summary>
    private string? BackgroundStatusWhenMissing()
    {
        if (_missingBackgroundNames.Count == 0)
            return null;

        return _missingBackgroundNames.Count == 1 && StyleBackgroundMode == BackgroundMode.Image
            ? string.Format(Strings.StatusBackgroundMissing, _missingBackgroundNames[0])
            : string.Format(Strings.StatusBackgroundFilesMissing, string.Join(", ", _missingBackgroundNames));
    }

    /// <summary>
    /// Los nombres de los archivos del fondo que faltan ahora mismo, mirando el disco otra vez: la exportación lo
    /// pregunta justo antes de empezar.
    /// </summary>
    private IReadOnlyList<string> CurrentMissingBackgroundFiles() =>
        FindMissingBackgroundFiles(_document.Project.Style, _previewSource);

    private void NotifyBackgroundCommands()
    {
        ClearBackgroundCommand.NotifyCanExecuteChanged();
        ClearBackgroundImagesCommand.NotifyCanExecuteChanged();
        ClearBackgroundVideoCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Cambia el modo sin reconstruir la fuente: quien lo llama acaba de cambiar también lo que la define y la reconstruye él.</summary>
    private void SetBackgroundMode(BackgroundMode mode)
    {
        // Con el estilo ya al día, el cambio de la propiedad no vuelve a marcar el documento.
        _document.Project.Style.BackgroundMode = mode;
        _backgroundRebuildSuspended = true;
        try
        {
            StyleBackgroundMode = mode;
        }
        finally
        {
            _backgroundRebuildSuspended = false;
        }
    }

    /// <summary>Cierra un cambio de la definición del fondo: fuente nueva, documento modificado y vista previa repintada.</summary>
    private void CommitBackgroundChange()
    {
        RebuildBackgroundSource();
        _document.MarkDirty();
        StyleVersion++;
    }

    // ---- Una imagen ----

    /// <summary>Pone una imagen como fondo. Si no se puede abrir, avisa y no cambia nada.</summary>
    private void SetBackground(string path)
    {
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            _dialogs.ShowError(string.Format(Strings.BackgroundLoadFailed, path));
            return;
        }

        // Elegir el fondo que ya está puesto no cambia nada.
        if (_previewSource is not null && StyleBackgroundMode == BackgroundMode.Image
            && string.Equals(_document.Project.Style.Background, fullPath, StringComparison.OrdinalIgnoreCase))
            return;

        using (var image = BackgroundImage.TryLoad(fullPath))
        {
            if (image is null)
            {
                _dialogs.ShowError(string.Format(Strings.BackgroundLoadFailed, Path.GetFileName(fullPath)));
                return;
            }
        }

        _document.Project.Style.Background = fullPath;
        SetBackgroundMode(BackgroundMode.Image);
        CommitBackgroundChange();
        StatusText = string.Format(Strings.StatusBackgroundSet, Path.GetFileName(fullPath));
    }

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void ChooseBackground()
    {
        var current = _document.Project.Style.Background;
        var directory = string.IsNullOrEmpty(current) ? null : Path.GetDirectoryName(current);

        if (_dialogs.PickImageFile(directory) is { } path)
            SetBackground(path);
    }

    [RelayCommand(CanExecute = nameof(CanClearBackground))]
    private void ClearBackground()
    {
        _document.Project.Style.Background = null;
        if (StyleBackgroundMode == BackgroundMode.Image)
            SetBackgroundMode(BackgroundMode.Default);

        CommitBackgroundChange();
        StatusText = Strings.StatusBackgroundCleared;
    }

    private bool CanClearBackground => CanEditProject && HasBackground;

    // ---- Varias imágenes ----

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void AddBackgroundImages()
    {
        var last = BackgroundImageItems.Count > 0 ? BackgroundImageItems[^1].Path : null;
        var picked = _dialogs.PickImageFiles(last is null ? null : Path.GetDirectoryName(last));

        var known = new HashSet<string>(BackgroundImageItems.Select(item => item.Path), StringComparer.OrdinalIgnoreCase);
        var added = new List<string>();
        var leftOut = 0;
        foreach (var path in picked)
        {
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
            {
                continue;
            }

            if (!known.Add(fullPath))
                continue;

            if (BackgroundImageItems.Count + added.Count >= StyleLimits.MaxBackgroundImages)
                leftOut++;
            else
                added.Add(fullPath);
        }

        if (added.Count == 0 && leftOut == 0)
        {
            if (picked.Count > 0)
                StatusText = Strings.StatusBackgroundImagesNothingNew;
            return;
        }

        foreach (var fullPath in added)
        {
            _document.Project.Style.BackgroundImages.Add(fullPath);
            BackgroundImageItems.Add(new BackgroundImageItem(fullPath));
        }

        if (added.Count > 0)
            CommitBackgroundChange();

        StatusText = leftOut > 0
            ? string.Format(Strings.StatusBackgroundImagesLeftOut, added.Count, leftOut, StyleLimits.MaxBackgroundImages)
            : string.Format(Strings.StatusBackgroundImagesAdded, added.Count);
    }

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void RemoveBackgroundImage(BackgroundImageItem? item)
    {
        var index = item is null ? -1 : BackgroundImageItems.IndexOf(item);
        if (index < 0)
            return;

        BackgroundImageItems.RemoveAt(index);
        _document.Project.Style.BackgroundImages.RemoveAt(index);
        CommitBackgroundChange();
    }

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void MoveBackgroundImageUp(BackgroundImageItem? item) => MoveBackgroundImage(item, -1);

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void MoveBackgroundImageDown(BackgroundImageItem? item) => MoveBackgroundImage(item, 1);

    private void MoveBackgroundImage(BackgroundImageItem? item, int step)
    {
        var index = item is null ? -1 : BackgroundImageItems.IndexOf(item);
        var target = index + step;
        if (index < 0 || target < 0 || target >= BackgroundImageItems.Count)
            return;

        BackgroundImageItems.Move(index, target);
        var list = _document.Project.Style.BackgroundImages;
        (list[index], list[target]) = (list[target], list[index]);
        CommitBackgroundChange();
    }

    [RelayCommand(CanExecute = nameof(CanClearBackgroundImages))]
    private void ClearBackgroundImages()
    {
        BackgroundImageItems.Clear();
        _document.Project.Style.BackgroundImages.Clear();
        CommitBackgroundChange();
        StatusText = Strings.StatusBackgroundImagesCleared;
    }

    private bool CanClearBackgroundImages => CanEditProject && BackgroundImageItems.Count > 0;

    // ---- Video ----

    [RelayCommand(CanExecute = nameof(CanEditProject))]
    private void ChooseBackgroundVideo()
    {
        var current = _document.Project.Style.BackgroundVideo;
        var directory = string.IsNullOrEmpty(current) ? null : Path.GetDirectoryName(current);
        if (_dialogs.PickVideoFile(directory) is not { } path)
            return;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
        {
            _dialogs.ShowError(string.Format(Strings.BackgroundLoadFailed, path));
            return;
        }

        if (StyleBackgroundMode == BackgroundMode.Video
            && string.Equals(current, fullPath, StringComparison.OrdinalIgnoreCase))
            return;

        _document.Project.Style.BackgroundVideo = fullPath;
        SetBackgroundMode(BackgroundMode.Video);
        CommitBackgroundChange();
        StatusText = string.Format(Strings.StatusBackgroundVideoSet, Path.GetFileName(fullPath));
    }

    [RelayCommand(CanExecute = nameof(CanClearBackgroundVideo))]
    private void ClearBackgroundVideo()
    {
        _document.Project.Style.BackgroundVideo = null;
        if (StyleBackgroundMode == BackgroundMode.Video)
            SetBackgroundMode(BackgroundMode.Default);

        CommitBackgroundChange();
        StatusText = Strings.StatusBackgroundVideoCleared;
    }

    private bool CanClearBackgroundVideo => CanEditProject && HasBackgroundVideo;

    // ---- Lo que depende de la canción y de la vista previa ----

    /// <summary>El volumen que se usa para el fondo reactivo se rehace con la forma de onda de cada audio.</summary>
    private void RefreshAudioLevel()
    {
        _audioLevel = Waveform is { } waveform ? AudioLevels.Create(waveform) : null;
        OnPropertyChanged(nameof(PreviewAudioLevel));
    }

    /// <summary>La calidad o la tasa de la vista previa cambiaron: solo el video depende de ellas.</summary>
    private void RebuildVideoSourceIfNeeded()
    {
        if (StyleBackgroundMode == BackgroundMode.Video)
            RebuildBackgroundSource();
    }
}
