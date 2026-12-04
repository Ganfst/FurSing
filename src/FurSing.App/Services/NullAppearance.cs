namespace FurSing.App.Services;

/// <summary>Apariencia que no hace nada: la que usan los tests, que no deben tocar ninguna ventana.</summary>
public sealed class NullAppearance : IAppearance
{
    public void ApplyTheme(string theme)
    {
    }

    public void ApplyIcon(string iconId)
    {
    }
}
