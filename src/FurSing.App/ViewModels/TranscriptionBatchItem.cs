using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using FurSing.App.Resources;
using FurSing.Core.Transcription;

namespace FurSing.App.ViewModels;

/// <summary>Una canción de la lista del modo carpeta, con su estado para mostrar.</summary>
public sealed partial class TranscriptionBatchItem : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorking))]
    private TranscriptionItemState _state;

    [ObservableProperty]
    private string _stateText;

    internal TranscriptionBatchItem(
        string audioPath, string projectPath, TranscriptionQuality quality, string language, TranscriptionItemState state, string stateText)
    {
        AudioPath = audioPath;
        ProjectPath = projectPath;
        Quality = quality;
        Language = language;
        Name = Path.GetFileName(audioPath);
        _state = state;
        _stateText = stateText;
    }

    /// <summary>Nombre del archivo de audio, con su extensión.</summary>
    public string Name { get; }

    public bool IsWorking => State == TranscriptionItemState.Working;

    internal string AudioPath { get; }

    internal string ProjectPath { get; }

    internal TranscriptionQuality Quality { get; }

    internal string Language { get; }

    internal void Set(TranscriptionItemState state, string text)
    {
        State = state;
        StateText = text;
    }

    internal static string PendingText => Strings.TranscribeItemPending;
}
