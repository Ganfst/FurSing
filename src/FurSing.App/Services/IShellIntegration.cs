namespace FurSing.App.Services;

/// <summary>Publica en Windows (Jump List) los proyectos recientes, el más reciente primero.</summary>
public interface IShellIntegration
{
    /// <summary>Publica la lista. Quien llama entrega una copia que no volverá a modificar.</summary>
    void SetRecentProjects(IReadOnlyList<string> paths);
}
