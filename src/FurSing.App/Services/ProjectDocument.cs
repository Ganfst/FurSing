using FurSing.Core.Model;

namespace FurSing.App.Services;

/// <summary>El proyecto abierto, su archivo y si tiene cambios sin guardar.</summary>
public sealed class ProjectDocument
{
    public KaraokeProject Project { get; private set; } = new();

    /// <summary>Ruta del archivo <c>.fursing</c>, o <c>null</c> mientras el proyecto no se haya guardado.</summary>
    public string? FilePath { get; private set; }

    public bool IsDirty { get; private set; }

    /// <summary>Aumenta cada vez que se sustituye el proyecto. Sirve para detectar operaciones obsoletas.</summary>
    public int Version { get; private set; }

    /// <summary>Cambió la ruta, el estado de cambios pendientes o el proyecto entero.</summary>
    public event EventHandler? Changed;

    public void MarkDirty()
    {
        if (IsDirty)
            return;

        IsDirty = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Replace(KaraokeProject project, string? filePath, bool dirty)
    {
        ArgumentNullException.ThrowIfNull(project);

        Project = project;
        FilePath = filePath;
        IsDirty = dirty;
        Version++;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void MarkSaved(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        FilePath = filePath;
        IsDirty = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
