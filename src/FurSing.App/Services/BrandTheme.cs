using System.IO;
using System.Security;
using System.Windows;
using FurSing.Core.Settings;
using Microsoft.Win32;

namespace FurSing.App.Services;

/// <summary>
/// El tema de la marca: elige el diccionario oscuro o el claro y lo cambia en caliente en los recursos de la
/// aplicación. Los diccionarios de la marca quedan por encima de los de Fluent, así que sus llaves ganan.
/// </summary>
public static class BrandTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Si el tema pedido se dibuja oscuro; «system» sigue lo que Windows tenga para las aplicaciones.</summary>
    public static bool IsDark(string theme, bool systemUsesLight) => AppThemes.Normalize(theme) switch
    {
        AppThemes.Light => false,
        AppThemes.Dark => true,
        _ => !systemUsesLight,
    };

    /// <summary>Lo que Windows prefiere para las aplicaciones; claro si no se puede leer.</summary>
    public static bool SystemUsesLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return true;
        }
    }

    /// <summary>Cambia el diccionario de la marca y el modo de los controles de Fluent.</summary>
    public static void Apply(Application application, string theme)
    {
        var normalized = AppThemes.Normalize(theme);
        var dark = IsDark(normalized, SystemUsesLightTheme());

        var dictionaries = application.Resources.MergedDictionaries;
        // Absoluto: una ruta relativa se buscaría en el ensamblado de entrada, que no siempre es FurSing.
        var uri = new Uri($"pack://application:,,,/FurSing;component/Themes/Brand.{(dark ? "Dark" : "Light")}.xaml", UriKind.Absolute);
        var index = dictionaries.ToList().FindIndex(IsThemeDictionary);
        var replacement = new ResourceDictionary { Source = uri };

        if (index >= 0)
            dictionaries[index] = replacement;
        else
            dictionaries.Add(replacement);

#pragma warning disable WPF0001   // ThemeMode todavía está marcado como experimental
        application.ThemeMode = normalized switch
        {
            AppThemes.Light => ThemeMode.Light,
            AppThemes.Dark => ThemeMode.Dark,
            _ => ThemeMode.System,
        };
#pragma warning restore WPF0001
    }

    private static bool IsThemeDictionary(ResourceDictionary dictionary)
    {
        var source = dictionary.Source?.OriginalString;
        return source is not null
            && (source.Contains("Brand.Dark.xaml", StringComparison.OrdinalIgnoreCase)
                || source.Contains("Brand.Light.xaml", StringComparison.OrdinalIgnoreCase));
    }
}
