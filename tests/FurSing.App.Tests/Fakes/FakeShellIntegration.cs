using FurSing.App.Services;

namespace FurSing.App.Tests.Fakes;

/// <summary>Integración con Windows falsa: guarda cada lista tal como la recibe, sin copiarla, para comprobar que es una instantánea.</summary>
public sealed class FakeShellIntegration : IShellIntegration
{
    public List<IReadOnlyList<string>> Calls { get; } = [];

    public void SetRecentProjects(IReadOnlyList<string> paths) => Calls.Add(paths);
}
