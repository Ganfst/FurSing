using System.Diagnostics;
using FurSing.Core.Settings;

namespace FurSing.App.ViewModels;

/// <summary>La transcripción automática de la letra y el nivel que se recuerda.</summary>
public sealed partial class MainViewModel
{
    /// <summary>La transcripción automática: niveles, idioma, comandos y estado.</summary>
    public TranscriptionViewModel Transcription { get; }

    /// <summary>Guarda el nivel elegido, por la única vía de escritura de los ajustes.</summary>
    internal void ChangeTranscriptionQuality(string id)
    {
        var normalized = TranscriptionQualityIds.Normalize(id);
        if (normalized == _settings.TranscriptionQuality)
            return;

        _settings.TranscriptionQuality = normalized;
        UpdateSettings();
    }

    private static void OpenFolderInExplorer(string folder)
    {
        var info = new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = false };
        try
        {
            using var process = Process.Start(info);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Abrir la carpeta es una comodidad: si falla, no hay nada que deshacer.
        }
    }
}
