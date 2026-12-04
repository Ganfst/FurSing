namespace FurSing.App.Services;

/// <summary>Lo que cambia el aspecto de toda la aplicación (tema e icono), sin que los viewmodels conozcan ventanas.</summary>
public interface IAppearance
{
    /// <summary>Aplica el tema: <c>system</c>, <c>light</c> o <c>dark</c>.</summary>
    void ApplyTheme(string theme);

    /// <summary>Pone la variante de icono en todas las ventanas abiertas y en las que se abran después.</summary>
    void ApplyIcon(string iconId);
}
