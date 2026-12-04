using FurSing.App.Services;

namespace FurSing.App.Tests.Fakes;

/// <summary>Apariencia falsa: guarda cada tema e icono que se aplicó, sin tocar ninguna ventana.</summary>
public sealed class FakeAppearance : IAppearance
{
    public List<string> Themes { get; } = [];

    public List<string> Icons { get; } = [];

    public void ApplyTheme(string theme) => Themes.Add(theme);

    public void ApplyIcon(string iconId) => Icons.Add(iconId);
}
