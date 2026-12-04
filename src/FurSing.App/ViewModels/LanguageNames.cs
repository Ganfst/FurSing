using FurSing.App.Resources;
using FurSing.Core.Languages;

namespace FurSing.App.ViewModels;

/// <summary>Nombres en español de los idiomas y su unión en una frase.</summary>
public static class LanguageNames
{
    /// <summary>Nombre del idioma; un código fuera del catálogo se muestra con el propio código.</summary>
    public static string NameOf(string code) =>
        LanguageCatalog.Codes.Contains(code) && Strings.Lookup("Language_" + code) is { } name
            ? name
            : string.Format(Strings.LanguageOther, code.ToUpperInvariant());

    /// <summary>
    /// Une nombres como «A», «A y B» o «A, B y C». La conjunción es «e» ante un nombre que empieza
    /// por I, Í o Hi, que es lo que pide el sonido en español.
    /// </summary>
    public static string Join(IEnumerable<string> names)
    {
        var list = names.ToList();
        if (list.Count <= 1)
            return list.Count == 0 ? "" : list[0];

        var last = list[^1];
        var conjunction = last.StartsWith('I') || last.StartsWith('Í') || last.StartsWith("Hi", StringComparison.Ordinal)
            ? "e"
            : "y";

        return $"{string.Join(", ", list.Take(list.Count - 1))} {conjunction} {last}";
    }
}
