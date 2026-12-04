using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace FurSing.App.Tests;

/// <summary>
/// Un glifo ausente se dibuja como un cuadrado vacío y no falla en ningún otro sitio: esta prueba lee los
/// códigos de icono de todos los XAML y comprueba que existen en las dos fuentes de iconos de Windows.
/// </summary>
public sealed partial class GlyphTests
{
    private static string AppSourceFolder([CallerFilePath] string testFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(testFile)!, "..", "..", "src", "FurSing.App"));

    [GeneratedRegex("&#x([0-9A-Fa-f]{4});")]
    private static partial Regex GlyphCode();

    private static SortedSet<int> UsedGlyphs()
    {
        var codes = new SortedSet<int>();
        foreach (var file in Directory.EnumerateFiles(AppSourceFolder(), "*.xaml", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                continue;

            foreach (Match match in GlyphCode().Matches(File.ReadAllText(file)))
                codes.Add(Convert.ToInt32(match.Groups[1].Value, 16));
        }

        return codes;
    }

    private static GlyphTypeface Load(string fileName) => new(new Uri(InstalledFontFactAttribute.Find(fileName)!));

    [Fact]
    public void The_window_uses_icon_glyphs()
    {
        Assert.NotEmpty(UsedGlyphs());
    }

    [InstalledFontFact("segmdl2.ttf")]
    public void Every_glyph_exists_in_Segoe_MDL2_Assets()
    {
        var font = Load("segmdl2.ttf");

        var missing = UsedGlyphs().Where(code => !font.CharacterToGlyphMap.ContainsKey(code)).ToList();

        Assert.True(missing.Count == 0, "Faltan en Segoe MDL2 Assets: " + string.Join(", ", missing.Select(c => $"E{c & 0xFFF:X3}")));
    }

    [InstalledFontFact("SegoeIcons.ttf")]
    public void Every_glyph_exists_in_Segoe_Fluent_Icons()
    {
        var font = Load("SegoeIcons.ttf");

        var missing = UsedGlyphs().Where(code => !font.CharacterToGlyphMap.ContainsKey(code)).ToList();

        Assert.True(missing.Count == 0, "Faltan en Segoe Fluent Icons: " + string.Join(", ", missing.Select(c => $"E{c & 0xFFF:X3}")));
    }
}
