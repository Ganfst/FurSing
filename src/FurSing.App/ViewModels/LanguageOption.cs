using FurSing.App.Resources;

namespace FurSing.App.ViewModels;

/// <summary>Un idioma de los selectores del editor: su código y su nombre en español.</summary>
public sealed record LanguageOption(string Code, string Name)
{
    /// <summary>Texto de ayuda del botón que quita este idioma de la lista.</summary>
    public string RemoveTooltip => string.Format(Strings.RemoveLanguageTooltip, Name);
}
