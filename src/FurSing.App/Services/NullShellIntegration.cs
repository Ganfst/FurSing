namespace FurSing.App.Services;

/// <summary>Integración que no hace nada: la que usan los tests y las ventanas sin shell.</summary>
public sealed class NullShellIntegration : IShellIntegration
{
    public void SetRecentProjects(IReadOnlyList<string> paths)
    {
    }
}
