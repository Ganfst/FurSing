namespace FurSing.Core.Tests.Languages.Detection;

/// <summary>Lee los corpus de prueba del detector, copiados junto a las pruebas.</summary>
internal static class CorpusLoader
{
    /// <summary>Una frase con el idioma que debe detectarse.</summary>
    public sealed record CorpusLine(string Code, string Text);

    /// <summary>Una canción con el conjunto de idiomas esperado.</summary>
    public sealed record CorpusSong(string Id, string[] Expected, List<string> Lines);

    /// <summary>Una frase del corpus de casos difíciles con lo que debería ocurrir.</summary>
    public sealed record HardLine(string Category, string[] Expected, string Text);

    public static readonly string[] LatinCodes = ["es", "en", "pt", "fr", "it", "de"];

    private static string PathOf(string file) =>
        Path.Combine(AppContext.BaseDirectory, "Languages", "Detection", "Corpus", file);

    public static List<CorpusLine> Lines(string file) =>
        File.ReadAllLines(PathOf(file))
            .Where(l => l.Contains('|'))
            .Select(l => new CorpusLine(l[..l.IndexOf('|')], l[(l.IndexOf('|') + 1)..]))
            .ToList();

    /// <summary>Canciones del archivo más las de un solo idioma que salen de las frases del mismo corpus.</summary>
    public static List<CorpusSong> Songs(string linesFile, string songsFile)
    {
        var songs = new List<CorpusSong>();
        foreach (var g in Lines(linesFile).GroupBy(l => l.Code))
        {
            var texts = g.Select(x => x.Text).ToList();
            if (texts.Count >= 30)
            {
                for (int i = 0; i < 3; i++)
                    songs.Add(new CorpusSong($"single-{g.Key}-{i + 1}", [g.Key], texts.Skip(i * 10).Take(10).ToList()));
            }
            else songs.Add(new CorpusSong($"single-{g.Key}", [g.Key], texts));
        }

        List<string>? current = null;
        foreach (var l in File.ReadAllLines(PathOf(songsFile)))
        {
            if (l.StartsWith("### "))
            {
                var parts = l[4..].Split('|');
                current = [];
                songs.Add(new CorpusSong(parts[0].Trim(), parts[1].Trim().Split('+'), current));
            }
            else if (l.Trim().Length > 0) current!.Add(l);
        }
        return songs;
    }

    public static List<HardLine> HardLines() =>
        File.ReadAllLines(PathOf("d-lines.txt"))
            .Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l.Split('|', 3))
            .Select(p => new HardLine(p[0], p[1] == "none" ? [] : p[1].Split('+'), p[2]))
            .ToList();
}
