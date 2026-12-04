using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FurSing.App.Tests;

/// <summary>Reglas que se comprueban leyendo el XAML como texto: ningún test crea una ventana.</summary>
public sealed partial class XamlRulesTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string AppFolder([CallerFilePath] string testFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(testFile)!, "..", "..", "src", "FurSing.App"));

    private static List<string> XamlFiles() =>
        [.. Directory.EnumerateFiles(AppFolder(), "*.xaml", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                           && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))];

    [GeneratedRegex(@"\{StaticResource\s+(?<key>[^\s}]+)\s*\}")]
    private static partial Regex StaticResourceReference();

    [Fact]
    public void No_brand_brush_is_referenced_with_StaticResource()
    {
        // Las llaves de los diccionarios de la marca se cambian al cambiar de tema: solo DynamicResource las sigue.
        var brandFiles = XamlFiles()
            .Where(path => Path.GetFileName(path).StartsWith("Brand", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var brandKeys = brandFiles
            .SelectMany(path => XDocument.Load(path).Descendants().Select(element => (string?)element.Attribute(Xaml + "Key")))
            .Where(key => key is not null && key.EndsWith("Brush", StringComparison.Ordinal))
            .Select(key => key!)
            .ToHashSet(StringComparer.Ordinal);

        var offenders = new List<string>();
        foreach (var path in XamlFiles())
        {
            foreach (Match match in StaticResourceReference().Matches(File.ReadAllText(path)))
            {
                if (brandKeys.Contains(match.Groups["key"].Value))
                    offenders.Add($"{Path.GetFileName(path)}: {match.Value}");
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void The_window_does_not_repeat_a_keyboard_gesture()
    {
        var window = XDocument.Load(Path.Combine(AppFolder(), "MainWindow.xaml"));

        var gestures = window.Descendants(Presentation + "KeyBinding")
            .Select(binding => $"{(string?)binding.Attribute("Modifiers") ?? "None"}+{(string?)binding.Attribute("Key")}")
            .ToList();

        Assert.NotEmpty(gestures);
        Assert.Equal(gestures.Count, gestures.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void The_window_does_not_repeat_a_menu_shortcut_text()
    {
        var window = XDocument.Load(Path.Combine(AppFolder(), "MainWindow.xaml"));

        var gestures = window.Descendants(Presentation + "MenuItem")
            .Select(item => (string?)item.Attribute("InputGestureText"))
            .Where(text => !string.IsNullOrEmpty(text))
            .ToList();

        Assert.Equal(gestures.Count, gestures.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }
}
