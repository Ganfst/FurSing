using FurSing.Core.Model;
using static FurSing.Rendering.Tests.Contract.ContractKit;

namespace FurSing.Rendering.Tests.Contract;

public class PagerContractTests
{
    private static void AssertPage(LyricPage p, int first, int count, int start, int end, int show, int hide)
    {
        Assert.Equal(first, p.FirstLine);
        Assert.Equal(count, p.LineCount);
        Assert.Equal(start, p.StartMs);
        Assert.Equal(end, p.EndMs);
        Assert.Equal(show, p.ShowMs);
        Assert.Equal(hide, p.HideMs);
    }

    [Fact]
    public void Constants_MatchPlan()
    {
        Assert.Equal(2000, LyricPager.LeadInMs);
        Assert.Equal(600, LyricPager.LingerMs);
    }

    [Fact]
    public void WorkedExample_TwoLinesPerPage()
    {
        // Plan: {L0,L1} start 10000 end 14000 show 8000 hide 14600; {L2} 20000-22100 show 18000 hide 22700.
        var pages = LyricPager.BuildPages(ReferenceSong(), 2);
        Assert.Equal(2, pages.Count);
        AssertPage(pages[0], 0, 2, 10000, 14000, 8000, 14600);
        AssertPage(pages[1], 2, 1, 20000, 22100, 18000, 22700);
        Assert.Equal([0, 1], pages[0].Lines);
        Assert.Equal([2], pages[1].Lines);
        Assert.Null(LyricPager.FindVisible(pages, 16000));
    }

    [Fact]
    public void WorkedExample_OneLinePerPage()
    {
        // Plan: {L0} 10000-12000 show 8000 hide 12000; {L1} show 12000 hide 14600; {L2} show 18000 hide 22700.
        var pages = LyricPager.BuildPages(ReferenceSong(), 1);
        Assert.Equal(3, pages.Count);
        AssertPage(pages[0], 0, 1, 10000, 12000, 8000, 12000);
        AssertPage(pages[1], 1, 1, 12000, 14000, 12000, 14600);
        AssertPage(pages[2], 2, 1, 20000, 22100, 18000, 22700);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-7, 1)]
    [InlineData(1, 1)]
    [InlineData(4, 4)]
    [InlineData(5, 4)]
    [InlineData(99, 4)]
    public void P1_LinesPerPageIsClamped(int requested, int effective)
    {
        // Seis líneas sincronizadas: páginas = ceil(6 / efectivo).
        var lines = Enumerable.Range(0, 6).Select(i => L(false, W("x", i * 1000, i * 1000 + 500))).ToList();
        var pages = LyricPager.BuildPages(lines, requested);
        Assert.Equal((6 + effective - 1) / effective, pages.Count);
        Assert.Equal(effective, pages[0].LineCount);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void P3_ConsecutiveLinesFillEachPage(int perPage)
    {
        // Diez líneas sin estrofas: cada página toma perPage líneas seguidas.
        var lines = Enumerable.Range(0, 10).Select(i => L(false, W("x", i * 1000, i * 1000 + 500))).ToList();
        var pages = LyricPager.BuildPages(lines, perPage);
        var expected = (10 + perPage - 1) / perPage;
        Assert.Equal(expected, pages.Count);
        for (var i = 0; i < pages.Count; i++)
        {
            Assert.Equal(i * perPage, pages[i].FirstLine);
            Assert.Equal(Math.Min(perPage, 10 - i * perPage), pages[i].LineCount);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void P3_StanzaBreakAtEveryPosition(int stanzaAt)
    {
        // Cuatro líneas, 4 por página; la estrofa en la línea k parte la página en k y 4-k líneas.
        var lines = Enumerable.Range(0, 4).Select(i => L(i == stanzaAt, W("x", i * 1000, i * 1000 + 500))).ToList();
        var pages = LyricPager.BuildPages(lines, 4);
        if (stanzaAt == 0)
        {
            // Una estrofa en la primera línea no crea una página vacía antes.
            Assert.Single(pages);
            Assert.Equal(4, pages[0].LineCount);
        }
        else
        {
            Assert.Equal(2, pages.Count);
            Assert.Equal(stanzaAt, pages[0].LineCount);
            Assert.Equal(stanzaAt, pages[1].FirstLine);
            Assert.Equal(4 - stanzaAt, pages[1].LineCount);
        }
    }

    [Fact]
    public void P3_StanzaOnFirstLineOfFullPage_NoExtraBreak()
    {
        // 2 por página: L0 L1 | L2(estrofa) L3 -> estrofa coincide con corte natural, sin página vacía.
        var lines = new List<LyricLine>
        {
            L(false, W("a", 0, 100)), L(false, W("b", 200, 300)), L(true, W("c", 400, 500)), L(false, W("d", 600, 700)),
        };
        var pages = LyricPager.BuildPages(lines, 2);
        Assert.Equal(2, pages.Count);
        Assert.Equal(2, pages[1].FirstLine);
        Assert.Equal(2, pages[1].LineCount);
    }

    [Fact]
    public void P2_EmptyLinesAreSkipped()
    {
        // L0 con palabra, L1 vacía, L2 con palabra: con 2 por página, ambas líneas con palabras forman una página.
        var lines = new List<LyricLine>
        {
            L(false, W("a", 1000, 1500)), L(false), L(false, W("b", 2000, 2500)),
        };
        var pages = LyricPager.BuildPages(lines, 2);
        Assert.Single(pages);
        Assert.Equal([0, 2], pages[0].Lines);
        Assert.Equal(0, pages[0].FirstLine);
        Assert.Equal(2, pages[0].LineCount);
    }

    [Fact]
    public void P2_AllLinesEmpty_NoPages()
    {
        var lines = new List<LyricLine> { L(false), L(true), L(false) };
        Assert.Empty(LyricPager.BuildPages(lines, 2));
    }

    [Fact]
    public void EmptySheet_NoPages_AndNothingVisible()
    {
        var pages = LyricPager.BuildPages([], 2);
        Assert.Empty(pages);
        Assert.Null(LyricPager.FindVisible(pages, 0));
        Assert.Null(LyricPager.FindVisible(pages, 12345));
    }

    [Fact]
    public void P4_UnsyncedPageBetweenSyncedOnes_IsDropped_AndDoesNotAffectNeighbours()
    {
        // 1 por página: L0 sincronizada 5000-6000, L1 sin tiempos, L2 sincronizada 9000-10000.
        // Páginas: {L0} show 3000 hide min(6600, 7000)=6600; {L2} show max(7000, 6000)=7000 hide 10600.
        var lines = new List<LyricLine>
        {
            L(false, W("a", 5000, 6000)), L(false, W("b")), L(false, W("c", 9000, 10000)),
        };
        var pages = LyricPager.BuildPages(lines, 1);
        Assert.Equal(2, pages.Count);
        AssertPage(pages[0], 0, 1, 5000, 6000, 3000, 6600);
        AssertPage(pages[1], 2, 1, 9000, 10000, 7000, 10600);
    }

    [Fact]
    public void P4_NoSyncedWords_NoPages()
    {
        var lines = new List<LyricLine> { L(false, W("a"), W("b")), L(true, W("c")) };
        Assert.Empty(LyricPager.BuildPages(lines, 2));
    }

    [Fact]
    public void P5_PartlySyncedPage_UsesFirstAndLastSyncedWord()
    {
        // Palabras: a sin tiempos, b 3000-4000, c sin tiempos, d 4000-5000, e sin tiempos.
        // Start = inicio de b (3000), End = fin de d (5000). Show = max(0, 1000) = 1000; hide = 5600.
        var lines = new List<LyricLine>
        {
            L(false, W("a"), W("b", 3000, 4000), W("c"), W("d", 4000, 5000), W("e")),
        };
        var pages = LyricPager.BuildPages(lines, 2);
        Assert.Single(pages);
        AssertPage(pages[0], 0, 1, 3000, 5000, 1000, 5600);
    }

    [Fact]
    public void P5_FirstLineUnsynced_SecondSynced_StartComesFromSecondLine()
    {
        var lines = new List<LyricLine>
        {
            L(false, W("a")), L(false, W("b", 7000, 8000)),
        };
        var pages = LyricPager.BuildPages(lines, 2);
        Assert.Single(pages);
        AssertPage(pages[0], 0, 2, 7000, 8000, 5000, 8600);
    }

    [Fact]
    public void P6_ShowIsClampedToZero()
    {
        // Inicio 1500: 1500 - 2000 < 0, show = 0.
        var pages = LyricPager.BuildPages([L(false, W("a", 1500, 2000))], 1);
        AssertPage(pages[0], 0, 1, 1500, 2000, 0, 2600);
    }

    [Fact]
    public void P6_StartExactlyLeadIn_ShowIsZero()
    {
        var pages = LyricPager.BuildPages([L(false, W("a", 2000, 3000))], 1);
        Assert.Equal(0, pages[0].ShowMs);
    }

    [Fact]
    public void P6_PagesCloserThanLeadIn_NextShowsWhenPreviousEnds()
    {
        // Página 1 termina en 5000; la 2 empieza en 5500: show2 = max(0, 3500, 5000) = 5000; hide1 = min(5600, 5000) = 5000.
        var lines = new List<LyricLine>
        {
            L(false, W("a", 4000, 5000)), L(false, W("b", 5500, 6500)),
        };
        var pages = LyricPager.BuildPages(lines, 1);
        AssertPage(pages[0], 0, 1, 4000, 5000, 2000, 5000);
        AssertPage(pages[1], 1, 1, 5500, 6500, 5000, 7100);
    }

    [Fact]
    public void P6_GapJustOverLingerAndLeadIn_FullLinger()
    {
        // Fin 5000, siguiente inicio 7700: show2 = max(5700, 5000) = 5700; hide1 = min(5600, 5700) = 5600.
        var lines = new List<LyricLine>
        {
            L(false, W("a", 4000, 5000)), L(false, W("b", 7700, 8000)),
        };
        var pages = LyricPager.BuildPages(lines, 1);
        Assert.Equal(5600, pages[0].HideMs);
        Assert.Equal(5700, pages[1].ShowMs);
    }

    [Fact]
    public void P6_NextShowBetweenEndAndEndPlusLinger_CutsLinger()
    {
        // Fin 5000, siguiente inicio 7300: show2 = 5300; hide1 = min(5600, 5300) = 5300.
        var lines = new List<LyricLine>
        {
            L(false, W("a", 4000, 5000)), L(false, W("b", 7300, 8000)),
        };
        var pages = LyricPager.BuildPages(lines, 1);
        Assert.Equal(5300, pages[0].HideMs);
        Assert.Equal(5300, pages[1].ShowMs);
    }

    [Fact]
    public void P7_FindVisible_ExactBoundaries()
    {
        // Intervalo [8000, 14600) en la primera página: 7999 no, 8000 sí, 14599 sí, 14600 no (la segunda empieza en 18000).
        var pages = LyricPager.BuildPages(ReferenceSong(), 2);
        Assert.Null(LyricPager.FindVisible(pages, 7999));
        Assert.Same(pages[0], LyricPager.FindVisible(pages, 8000));
        Assert.Same(pages[0], LyricPager.FindVisible(pages, 14599));
        Assert.Null(LyricPager.FindVisible(pages, 14600));
        Assert.Null(LyricPager.FindVisible(pages, 17999));
        Assert.Same(pages[1], LyricPager.FindVisible(pages, 18000));
        Assert.Same(pages[1], LyricPager.FindVisible(pages, 22699));
        Assert.Null(LyricPager.FindVisible(pages, 22700));
    }

    [Fact]
    public void P7_BackToBackPages_HideBoundaryBelongsToNext()
    {
        // 1 por página: la primera oculta en 12000 y la segunda se muestra en 12000: en 12000 se ve la segunda.
        var pages = LyricPager.BuildPages(ReferenceSong(), 1);
        Assert.Same(pages[0], LyricPager.FindVisible(pages, 11999));
        Assert.Same(pages[1], LyricPager.FindVisible(pages, 12000));
    }

    [Fact]
    public void P7_NegativeTime_Null()
    {
        var pages = LyricPager.BuildPages(ReferenceSong(), 2);
        Assert.Null(LyricPager.FindVisible(pages, -1));
    }

    [Fact]
    public void P7_PageAtZero_VisibleAtZero()
    {
        var pages = LyricPager.BuildPages([L(false, W("a", 500, 900))], 2);
        Assert.Same(pages[0], LyricPager.FindVisible(pages, 0));
    }

    [Fact]
    public void P8_Progress_Rules()
    {
        // Palabra 1000-3000: 0 antes y en el inicio; 0.5 en 2000; 0.25 en 1500; 1 en el fin y después.
        var w = W("a", 1000, 3000);
        Assert.Equal(0, LyricPager.GetProgress(w, 0));
        Assert.Equal(0, LyricPager.GetProgress(w, 1000));
        Assert.Equal(0.0005, LyricPager.GetProgress(w, 1001), 9);
        Assert.Equal(0.25, LyricPager.GetProgress(w, 1500), 9);
        Assert.Equal(0.5, LyricPager.GetProgress(w, 2000), 9);
        Assert.Equal(0.9995, LyricPager.GetProgress(w, 2999), 9);
        Assert.Equal(1, LyricPager.GetProgress(w, 3000));
        Assert.Equal(1, LyricPager.GetProgress(w, 99999));
    }

    [Fact]
    public void P8_Progress_UnsyncedWordIsZero()
    {
        Assert.Equal(0, LyricPager.GetProgress(W("a"), 5000));
        Assert.Equal(0, LyricPager.GetProgress(W("a", 1000, null), 5000));
        Assert.Equal(0, LyricPager.GetProgress(W("a", null, 1000), 5000));
    }

    [Fact]
    public void P8_Progress_ZeroLengthWord_NoNaN()
    {
        // Inicio = fin = 1000: <= inicio da 0 y >= fin da 1; nunca divide entre cero.
        var w = W("a", 1000, 1000);
        Assert.Equal(0, LyricPager.GetProgress(w, 999));
        Assert.Equal(1, LyricPager.GetProgress(w, 1001));
        Assert.False(double.IsNaN(LyricPager.GetProgress(w, 1000)));
    }

    // ---- Invariantes con hojas aleatorias con semilla ----

    private static List<LyricLine> RandomSheet(Random rng)
    {
        var lines = new List<LyricLine>();
        var t = rng.Next(0, 5000);
        var count = rng.Next(0, 13);
        for (var i = 0; i < count; i++)
        {
            var words = new List<LyricWord>();
            var n = rng.Next(0, 6);
            for (var j = 0; j < n; j++)
            {
                if (rng.NextDouble() < 0.25) { words.Add(W("w")); continue; }
                t += rng.Next(0, 4000);
                var s = t;
                t += rng.Next(0, 1500);
                words.Add(W("w", s, t));
            }
            lines.Add(L(rng.NextDouble() < 0.25, [.. words]));
        }
        return lines;
    }

    [Fact]
    public void Random_PagerInvariants()
    {
        for (var seed = 0; seed < 400; seed++)
        {
            var rng = new Random(seed);
            var lines = RandomSheet(rng);
            var perPage = rng.Next(-1, 7);
            var eff = Math.Clamp(perPage, 1, 4);
            var pages = LyricPager.BuildPages(lines, perPage);
            var ctx = $"semilla {seed}";

            for (var i = 0; i < pages.Count; i++)
            {
                var p = pages[i];
                Assert.True(p.ShowMs >= 0, ctx);
                Assert.True(p.ShowMs <= p.StartMs, ctx);
                Assert.True(p.StartMs <= p.EndMs, ctx);
                Assert.True(p.ShowMs <= p.HideMs, ctx);
                Assert.True(p.HideMs >= p.EndMs, ctx);
                Assert.InRange(p.Lines.Count, 1, eff);
                Assert.Equal(p.Lines.Count, p.LineCount);
                Assert.Equal(p.Lines[0], p.FirstLine);
                foreach (var li in p.Lines)
                    Assert.NotEmpty(lines[li].Words);
                for (var k = 1; k < p.Lines.Count; k++)
                {
                    Assert.True(p.Lines[k] > p.Lines[k - 1], ctx);
                    Assert.False(lines[p.Lines[k]].StartsStanza, ctx + " estrofa dentro de página");
                }
                if (i > 0)
                {
                    var q = pages[i - 1];
                    Assert.True(q.ShowMs <= p.ShowMs, ctx + " orden");
                    Assert.True(q.HideMs <= p.ShowMs, ctx + " intervalos disjuntos");
                    Assert.True(q.Lines[^1] < p.Lines[0], ctx);
                }
            }

            // Cada palabra sincronizada es visible durante toda su duración en alguna página.
            for (var li = 0; li < lines.Count; li++)
                foreach (var w in lines[li].Words)
                {
                    if (w.StartMs is not int s || w.EndMs is not int e) continue;
                    Assert.True(pages.Any(pg => pg.Lines.Contains(li) && pg.ShowMs <= s && pg.HideMs >= e),
                        $"{ctx}: palabra {s}-{e} de la línea {li} no visible");
                }

            // FindVisible coincide con la búsqueda lineal y nunca hay dos candidatas.
            for (var t = -100; t < 60000; t += 137)
            {
                var hits = pages.Where(pg => pg.ShowMs <= t && t < pg.HideMs).ToList();
                Assert.True(hits.Count <= 1, ctx);
                Assert.Same(hits.SingleOrDefault(), LyricPager.FindVisible(pages, t));
            }
        }
    }

    [Fact]
    public void Random_NoSyncedWordMissesAPage_ExceptWhenLineSkipped()
    {
        // Toda línea con alguna palabra sincronizada aparece en exactamente una página.
        for (var seed = 1000; seed < 1200; seed++)
        {
            var rng = new Random(seed);
            var lines = RandomSheet(rng);
            var pages = LyricPager.BuildPages(lines, rng.Next(1, 5));
            for (var li = 0; li < lines.Count; li++)
            {
                var synced = lines[li].Words.Any(w => w.StartMs is not null && w.EndMs is not null);
                var count = pages.Count(p => p.Lines.Contains(li));
                if (synced) Assert.Equal(1, count);
                else Assert.True(count <= 1);
            }
        }
    }
}
