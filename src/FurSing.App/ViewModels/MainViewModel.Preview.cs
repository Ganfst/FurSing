using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using FurSing.App.Preview;
using FurSing.App.Resources;
using FurSing.Core.Settings;

namespace FurSing.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly SmoothClock _previewSmoothClock = new();
    private readonly Stopwatch _previewWatch = Stopwatch.StartNew();

    [ObservableProperty]
    private PreviewQuality _previewQuality;

    [ObservableProperty]
    private int _previewFps;

    public IReadOnlyList<ChoiceOption<PreviewQuality>> PreviewQualities { get; } =
    [
        new(PreviewQuality.Original, Strings.PreviewQualityOriginal),
        new(PreviewQuality.Half, Strings.PreviewQualityHalf),
        new(PreviewQuality.Quarter, Strings.PreviewQualityQuarter),
    ];

    public IReadOnlyList<ChoiceOption<int>> PreviewFpsOptions { get; } =
    [
        new(15, Strings.PreviewFps15),
        new(24, Strings.PreviewFps24),
        new(30, Strings.PreviewFps30),
        new(60, Strings.PreviewFps60),
    ];

    /// <summary>
    /// Posición que se oye ahora, la misma que publica el temporizador (con la misma compensación de latencia)
    /// pero suavizada entre los saltos del reproductor. La lee la vista previa en cada cuadro.
    /// </summary>
    public Func<int> PreviewClock { get; private set; } = null!;

    private void InitializePreview()
    {
        PreviewClock = () => _previewSmoothClock.Read(HeardPositionMs(), _previewWatch.Elapsed.TotalMilliseconds, _player.IsPlaying);
    }

    partial void OnPreviewQualityChanged(PreviewQuality value)
    {
        _settings.PreviewQuality = ToId(value);
        UpdateSettings();
        RebuildVideoSourceIfNeeded();
    }

    partial void OnPreviewFpsChanged(int value)
    {
        _settings.PreviewFps = value;
        _settings.Clamp();
        if (_settings.PreviewFps != value)
        {
            // Una tasa que no se ofrece se repara a la de por defecto, que es lo que se guarda.
            PreviewFps = _settings.PreviewFps;
            return;
        }

        UpdateSettings();
        RebuildVideoSourceIfNeeded();
    }

    private static string ToId(PreviewQuality quality) => quality switch
    {
        PreviewQuality.Half => PreviewQualityIds.Half,
        PreviewQuality.Quarter => PreviewQualityIds.Quarter,
        _ => PreviewQualityIds.Original,
    };

    internal static PreviewQuality FromId(string id) => id switch
    {
        PreviewQualityIds.Half => PreviewQuality.Half,
        PreviewQualityIds.Quarter => PreviewQuality.Quarter,
        _ => PreviewQuality.Original,
    };
}
