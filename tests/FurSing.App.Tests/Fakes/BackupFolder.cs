using System.Globalization;
using System.Text.Json;
using FurSing.Core.Model;
using FurSing.Core.Persistence;

namespace FurSing.App.Tests.Fakes;

/// <summary>Una carpeta de autoguardado de prueba, con utilidades para dejar en ella copias de otros procesos.</summary>
public sealed class BackupFolder(string path)
{
    public string Path { get; } = path;

    public string ProjectOf(string id) => System.IO.Path.Combine(Path, $"autosave-{id}.fursing");

    public string SidecarOf(string id) => System.IO.Path.Combine(Path, $"autosave-{id}.json");

    /// <summary>Escribe una copia completa: proyecto y sidecar.</summary>
    public void WriteBackup(string id, KaraokeProject project, string? originalPath, int processId, DateTime savedAtUtc)
    {
        Directory.CreateDirectory(Path);
        ProjectFile.Save(project, ProjectOf(id));
        WriteSidecar(id, originalPath, processId, savedAtUtc);
    }

    public void WriteSidecar(string id, string? originalPath, int processId, DateTime savedAtUtc)
    {
        Directory.CreateDirectory(Path);
        File.WriteAllText(SidecarOf(id), JsonSerializer.Serialize(new
        {
            processId,
            originalPath,
            savedAt = savedAtUtc.ToString("O", CultureInfo.InvariantCulture),
        }));
    }

    /// <summary>Los archivos de proyecto de la carpeta, ordenados.</summary>
    public string[] ProjectFiles() => Directory.Exists(Path)
        ? Directory.GetFiles(Path, "autosave-*.fursing").Order().ToArray()
        : [];

    public string[] SidecarFiles() => Directory.Exists(Path)
        ? Directory.GetFiles(Path, "autosave-*.json").Order().ToArray()
        : [];
}
