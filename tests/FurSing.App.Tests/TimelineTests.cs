using FurSing.App.Timeline;
using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.Tests;

/// <summary>
/// Las piezas de la línea de tiempo que no dependen de WPF: la vista, qué se toca y el arrastre.
/// Letra: «Hola mundo cruel» (10000, 10400, 10900) / «Adiós luna» (12000, 12500), duración 60 s.
/// </summary>
public class TimelineTests
{
    private const int Duration = 60_000;
    private static readonly TimelineLayout Layout = new(142);
    private static readonly double WordY = Layout.WordTop + 10;
    private static readonly double LineY = Layout.LineTop + 5;

    private static List<LyricLine> Song()
    {
        var lines = LyricsParser.Parse("Hola mundo cruel\nAdiós luna");
        var options = new TimingOptions(Duration);
        foreach (var time in new[] { 10000, 10400, 10900, 12000, 12500 })
            Assert.True(LyricsTiming.Mark(lines, time, options).IsAccepted);

        return lines;
    }

    // 100 px por segundo y la vista empezando en el segundo 9: el ms 10000 queda en x = 100.
    private static TimelineViewport Viewport()
    {
        var viewport = new TimelineViewport { Width = 800, DurationMs = Duration };
        viewport.Zoom(100 / TimelineViewport.DefaultPixelsPerSecond, 0);
        viewport.ScrollTo(9000);
        return viewport;
    }

    // ---- Vista ----

    [Fact]
    public void The_viewport_converts_between_time_and_pixels()
    {
        var viewport = Viewport();

        Assert.Equal(100, viewport.PixelsPerSecond, 6);
        Assert.Equal(100, viewport.TimeToX(10000), 6);
        Assert.Equal(10000, viewport.XToTime(100), 6);
        Assert.Equal(8000, viewport.VisibleMs, 6);
        Assert.Equal(250, viewport.PixelsToMs(25), 6);
    }

    [Fact]
    public void Zooming_keeps_the_time_under_the_mouse_in_place()
    {
        var viewport = Viewport();
        var before = viewport.XToTime(300);

        viewport.Zoom(2, 300);

        Assert.Equal(200, viewport.PixelsPerSecond, 6);
        Assert.Equal(before, viewport.XToTime(300), 3);
    }

    [Fact]
    public void Zoom_and_scroll_stay_inside_their_limits()
    {
        var viewport = Viewport();

        viewport.Zoom(1000, 0);
        Assert.Equal(TimelineViewport.MaxPixelsPerSecond, viewport.PixelsPerSecond);
        viewport.Zoom(0.00001, 0);
        Assert.Equal(TimelineViewport.MinPixelsPerSecond, viewport.PixelsPerSecond);

        viewport.ScrollTo(-5000);
        Assert.Equal(0, viewport.OffsetMs);
        viewport.ScrollTo(10_000_000);
        Assert.Equal(viewport.MaxOffsetMs, viewport.OffsetMs);
        Assert.True(viewport.TimeToX(Duration) < viewport.Width);   // el final del audio queda a la vista
    }

    [Fact]
    public void A_short_audio_cannot_be_scrolled()
    {
        var viewport = new TimelineViewport { Width = 800, DurationMs = 3000 };

        viewport.ScrollBy(2000);

        Assert.Equal(0, viewport.MaxOffsetMs);
        Assert.Equal(0, viewport.OffsetMs);
    }

    [Fact]
    public void Following_scrolls_only_when_the_playhead_leaves_the_comfortable_band()
    {
        var viewport = Viewport();

        Assert.False(viewport.Follow(12000));            // x = 300: dentro
        Assert.True(viewport.Follow(16900));             // x = 790: pasado el 85 %
        Assert.Equal(16900 - 8000 * 0.15, viewport.OffsetMs, 3);

        // En pausa solo importa que el cursor se vea.
        viewport.ScrollTo(9000);
        Assert.False(viewport.Follow(16900, onlyIfHidden: true));
        Assert.True(viewport.Follow(30000, onlyIfHidden: true));
    }

    // ---- Qué se toca ----

    [Fact]
    public void The_middle_of_a_bar_is_its_body()
    {
        var hit = TimelineHitTest.At(Song(), Viewport(), Layout, x: 120, WordY);   // Hola: 100..140

        Assert.Equal(new TimelineHit(TimelineHitKind.WordBody, new WordRef(0, 0), 0), hit);
    }

    [Fact]
    public void The_left_edge_of_a_bar_is_its_start()
    {
        var hit = TimelineHitTest.At(Song(), Viewport(), Layout, x: 102, WordY);

        Assert.Equal(TimelineHitKind.WordStart, hit.Kind);
        Assert.Equal(new WordRef(0, 0), hit.Word);
    }

    [Fact]
    public void Both_sides_of_a_boundary_shared_by_two_words_are_the_start_of_the_right_one()
    {
        var lines = Song();   // Hola termina en 10400, donde empieza mundo: x = 140

        var fromTheLeft = TimelineHitTest.At(lines, Viewport(), Layout, x: 138, WordY);
        var fromTheRight = TimelineHitTest.At(lines, Viewport(), Layout, x: 142, WordY);

        Assert.Equal(new TimelineHit(TimelineHitKind.WordStart, new WordRef(0, 1), 0), fromTheLeft);
        Assert.Equal(new TimelineHit(TimelineHitKind.WordStart, new WordRef(0, 1), 0), fromTheRight);
    }

    [Fact]
    public void With_separate_edges_the_left_side_of_a_shared_boundary_is_the_end_of_the_left_word()
    {
        var hit = TimelineHitTest.At(Song(), Viewport(), Layout, x: 138, WordY, separateEdges: true);

        Assert.Equal(new TimelineHit(TimelineHitKind.WordEnd, new WordRef(0, 0), 0), hit);
    }

    [Fact]
    public void The_right_edge_of_a_word_that_touches_nothing_is_its_end()
    {
        // luna: 12500..14000, x = 350..500, y después no hay nada.
        var inside = TimelineHitTest.At(Song(), Viewport(), Layout, x: 497, WordY);
        var justOutside = TimelineHitTest.At(Song(), Viewport(), Layout, x: 502, WordY);

        Assert.Equal(new TimelineHit(TimelineHitKind.WordEnd, new WordRef(1, 1), 1), inside);
        Assert.Equal(new TimelineHit(TimelineHitKind.WordEnd, new WordRef(1, 1), 1), justOutside);
    }

    [Fact]
    public void The_phrase_strip_selects_the_whole_phrase()
    {
        var lines = Song();

        Assert.Equal(new TimelineHit(TimelineHitKind.Line, default, 0), TimelineHitTest.At(lines, Viewport(), Layout, x: 200, LineY));
        Assert.Equal(new TimelineHit(TimelineHitKind.Line, default, 1), TimelineHitTest.At(lines, Viewport(), Layout, x: 400, LineY));
        Assert.Equal(TimelineHit.Seek, TimelineHitTest.At(lines, Viewport(), Layout, x: 600, LineY));
    }

    [Fact]
    public void Everything_else_is_a_seek()
    {
        var lines = Song();

        Assert.Equal(TimelineHit.Seek, TimelineHitTest.At(lines, Viewport(), Layout, x: 120, y: 5));                       // regla
        Assert.Equal(TimelineHit.Seek, TimelineHitTest.At(lines, Viewport(), Layout, x: 120, y: Layout.WaveformTop + 5));  // forma de onda
        Assert.Equal(TimelineHit.Seek, TimelineHitTest.At(lines, Viewport(), Layout, x: 600, WordY));                      // hueco sin palabras
        Assert.Equal(TimelineHit.Seek, TimelineHitTest.At(LyricsParser.Parse("sin marcar"), Viewport(), Layout, 120, WordY));
    }

    [Fact]
    public void A_narrow_bar_still_has_a_body()
    {
        var lines = LyricsParser.Parse("a b");
        var options = new TimingOptions(Duration);
        LyricsTiming.Mark(lines, 10000, options);
        LyricsTiming.Mark(lines, 10060, options);   // «a» dura 60 ms: 6 px

        var hit = TimelineHitTest.At(lines, Viewport(), Layout, x: 103, WordY);

        Assert.Equal(new TimelineHit(TimelineHitKind.WordBody, new WordRef(0, 0), 0), hit);
    }

    // ---- Arrastre ----

    [Fact]
    public void Dragging_a_start_moves_it_and_cancel_puts_everything_back()
    {
        var lines = Song();
        var drag = new TimelineDrag(lines, new TimelineHit(TimelineHitKind.WordStart, new WordRef(0, 1), 0), Duration);

        drag.Update(-200);
        Assert.True(drag.HasChanged);
        Assert.Equal(10200, lines[0].Words[1].StartMs);
        Assert.Equal(10200, lines[0].Words[0].EndMs);   // el borde compartido la acompaña

        drag.Cancel();
        Assert.False(drag.HasChanged);
        Assert.Equal(10400, lines[0].Words[1].StartMs);
        Assert.Equal(10400, lines[0].Words[0].EndMs);
    }

    [Fact]
    public void Every_movement_of_a_drag_starts_from_the_original_timings()
    {
        var lines = Song();
        var drag = new TimelineDrag(lines, new TimelineHit(TimelineHitKind.WordStart, new WordRef(0, 1), 0), Duration);

        // Ir hasta el tope y volver no deja a la palabra anterior encogida.
        drag.Update(-5000);
        Assert.Equal(10050, lines[0].Words[1].StartMs);
        drag.Update(100);

        Assert.Equal(10500, lines[0].Words[1].StartMs);
        Assert.Equal(10500, lines[0].Words[0].EndMs);
        Assert.Equal(10000, lines[0].Words[0].StartMs);
    }

    [Fact]
    public void Returning_to_the_starting_point_counts_as_no_change()
    {
        var lines = Song();
        var drag = new TimelineDrag(lines, new TimelineHit(TimelineHitKind.WordBody, new WordRef(1, 1), 1), Duration);

        drag.Update(700);
        Assert.True(drag.HasChanged);
        drag.Update(0);

        Assert.False(drag.HasChanged);
    }

    [Fact]
    public void Dragging_an_end_a_word_and_a_phrase_use_the_matching_edit()
    {
        var end = Song();
        new TimelineDrag(end, new TimelineHit(TimelineHitKind.WordEnd, new WordRef(1, 1), 1), Duration).Update(1000);
        Assert.Equal((12500, 15000), (end[1].Words[1].StartMs, end[1].Words[1].EndMs));

        var body = Song();
        new TimelineDrag(body, new TimelineHit(TimelineHitKind.WordBody, new WordRef(1, 1), 1), Duration).Update(1000);
        Assert.Equal((13500, 15000), (body[1].Words[1].StartMs, body[1].Words[1].EndMs));

        var phrase = Song();
        new TimelineDrag(phrase, new TimelineHit(TimelineHitKind.Line, default, 1), Duration).Update(1000);
        Assert.Equal((13000, 13500), (phrase[1].Words[0].StartMs, phrase[1].Words[0].EndMs));
        Assert.Equal((13500, 15000), (phrase[1].Words[1].StartMs, phrase[1].Words[1].EndMs));
        Assert.Equal((10900, 12000), (phrase[0].Words[2].StartMs, phrase[0].Words[2].EndMs));   // la frase anterior, intacta
    }

    [Theory]
    [InlineData(-200, 10200)]
    [InlineData(200, 10600)]
    public void Dragging_a_word_that_touches_the_next_one_changes_when_it_enters(int deltaMs, int expectedStart)
    {
        // mundo (10400-10900) está pegada a cruel: al moverla no se despega ni la empuja.
        var lines = Song();
        var drag = new TimelineDrag(lines, new TimelineHit(TimelineHitKind.WordBody, new WordRef(0, 1), 0), Duration);

        drag.Update(deltaMs);

        Assert.True(drag.HasChanged);
        Assert.Equal((expectedStart, 10900), (lines[0].Words[1].StartMs, lines[0].Words[1].EndMs));
        Assert.Equal((10000, expectedStart), (lines[0].Words[0].StartMs, lines[0].Words[0].EndMs));   // la anterior la acompaña
        Assert.Equal((10900, 12000), (lines[0].Words[2].StartMs, lines[0].Words[2].EndMs));           // la siguiente, intacta
    }

    [Fact]
    public void A_seek_cannot_be_dragged()
    {
        Assert.Throws<ArgumentException>(() => new TimelineDrag(Song(), TimelineHit.Seek, Duration));
    }

    // ---- Regla ----

    [Theory]
    [InlineData(20, 5000)]
    [InlineData(120, 1000)]
    [InlineData(400, 200)]
    [InlineData(1200, 100)]
    public void The_ruler_picks_the_smallest_step_that_leaves_room_for_its_label(double pixelsPerSecond, int expectedStepMs)
    {
        Assert.Equal(expectedStepMs, TimelineControl.RulerStepMs(pixelsPerSecond));
    }

    [Fact]
    public void Ruler_labels_show_tenths_only_below_one_second()
    {
        Assert.Equal("1:05", TimelineControl.FormatRulerTime(65_000, 1000));
        Assert.Equal("0:07.5", TimelineControl.FormatRulerTime(7_500, 500));
        Assert.Equal("12:00", TimelineControl.FormatRulerTime(720_000, 60_000));
    }
}
