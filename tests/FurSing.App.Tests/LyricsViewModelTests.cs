using FurSing.App.ViewModels;
using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.Tests;

public sealed class LyricsViewModelTests
{
    // "Hola mundo" / (estrofa nueva) "adiós luna": Hola sincronizada, el resto pendiente.
    private static List<LyricLine> CreateLines()
    {
        var lines = LyricsParser.Parse("Hola mundo\n\nadiós luna");
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1500;
        return lines;
    }

    private static LyricWordState State(LyricsViewModel lyrics, int line, int word) =>
        lyrics.Lines[line].Words[word].State;

    [Fact]
    public void Rebuild_creates_one_item_per_line_and_word()
    {
        var lyrics = new LyricsViewModel();

        lyrics.Rebuild(CreateLines());

        Assert.Equal(2, lyrics.Lines.Count);
        Assert.Equal(["Hola", "mundo"], lyrics.Lines[0].Words.Select(word => word.Text));
        Assert.Equal(["adiós", "luna"], lyrics.Lines[1].Words.Select(word => word.Text));
    }

    [Fact]
    public void Rebuild_marks_the_gap_before_a_stanza_except_for_the_first_line()
    {
        var lyrics = new LyricsViewModel();

        lyrics.Rebuild(CreateLines());

        Assert.False(lyrics.Lines[0].HasGapBefore);
        Assert.True(lyrics.Lines[1].HasGapBefore);
    }

    [Fact]
    public void Rebuild_sets_synced_next_and_pending_states()
    {
        var lyrics = new LyricsViewModel();

        lyrics.Rebuild(CreateLines());

        Assert.Equal(LyricWordState.Synced, State(lyrics, 0, 0));
        Assert.Equal(LyricWordState.Next, State(lyrics, 0, 1));
        Assert.Equal(LyricWordState.Pending, State(lyrics, 1, 0));
        Assert.Equal(LyricWordState.Pending, State(lyrics, 1, 1));
    }

    [Fact]
    public void Rebuild_replaces_the_previous_items()
    {
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(CreateLines());

        lyrics.Rebuild([]);

        Assert.Empty(lyrics.Lines);
        Assert.Equal(-1, lyrics.FocusLineIndex);
    }

    [Fact]
    public void RefreshStates_moves_the_next_word_when_a_word_gets_synced()
    {
        var lines = CreateLines();
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(lines);

        lines[0].Words[1].StartMs = 1500;
        lines[0].Words[1].EndMs = 2000;
        lyrics.RefreshStates(lines);

        Assert.Equal(LyricWordState.Synced, State(lyrics, 0, 1));
        Assert.Equal(LyricWordState.Next, State(lyrics, 1, 0));
    }

    [Fact]
    public void RefreshStates_turns_a_cleared_word_back_to_pending()
    {
        var lines = CreateLines();
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(lines);

        LyricsTiming.ClearAll(lines);
        lyrics.RefreshStates(lines);

        Assert.Equal(LyricWordState.Next, State(lyrics, 0, 0));
        Assert.Equal(LyricWordState.Pending, State(lyrics, 0, 1));
    }

    [Fact]
    public void RefreshStates_has_no_next_word_when_everything_is_synced()
    {
        var lines = CreateLines();
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(lines);

        var time = 2000;
        foreach (var word in lines.SelectMany(line => line.Words).Where(word => word.StartMs is null))
        {
            word.StartMs = time;
            word.EndMs = time + 500;
            time += 500;
        }

        lyrics.RefreshStates(lines);

        Assert.All(lyrics.Lines.SelectMany(line => line.Words), word => Assert.Equal(LyricWordState.Synced, word.State));
    }

    [Fact]
    public void SetSinging_marks_the_new_word_and_restores_the_previous_one()
    {
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(CreateLines());

        lyrics.SetSinging(new WordRef(0, 0));
        Assert.Equal(LyricWordState.Singing, State(lyrics, 0, 0));

        lyrics.SetSinging(new WordRef(1, 1));
        Assert.Equal(LyricWordState.Synced, State(lyrics, 0, 0));
        Assert.Equal(LyricWordState.Singing, State(lyrics, 1, 1));
    }

    [Fact]
    public void SetSinging_null_clears_the_singing_word()
    {
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(CreateLines());
        lyrics.SetSinging(new WordRef(0, 0));

        lyrics.SetSinging(null);

        Assert.Equal(LyricWordState.Synced, State(lyrics, 0, 0));
        Assert.Equal(-1, lyrics.FocusLineIndex);
    }

    [Fact]
    public void SetSinging_only_touches_the_previous_and_the_new_word()
    {
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(CreateLines());
        var changed = new List<string>();
        foreach (var word in lyrics.Lines.SelectMany(line => line.Words))
            word.PropertyChanged += (_, _) => changed.Add(word.Text);

        lyrics.SetSinging(new WordRef(0, 0));
        lyrics.SetSinging(new WordRef(0, 0));
        lyrics.SetSinging(new WordRef(1, 1));

        Assert.Equal(["Hola", "Hola", "luna"], changed);
    }

    [Fact]
    public void SetSinging_ignores_a_reference_outside_the_lines()
    {
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(CreateLines());

        lyrics.SetSinging(new WordRef(5, 0));

        Assert.All(lyrics.Lines.SelectMany(line => line.Words), word => Assert.NotEqual(LyricWordState.Singing, word.State));
    }

    [Fact]
    public void FocusLineIndex_follows_the_singing_word_when_not_syncing()
    {
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(CreateLines());
        Assert.Equal(-1, lyrics.FocusLineIndex);

        lyrics.SetSinging(new WordRef(1, 0));

        Assert.Equal(1, lyrics.FocusLineIndex);
    }

    [Fact]
    public void FocusLineIndex_follows_the_next_word_while_syncing()
    {
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(CreateLines());
        lyrics.SetSinging(new WordRef(0, 0));

        lyrics.IsSyncing = true;

        // La siguiente palabra por marcar es "mundo", en la primera frase.
        Assert.Equal(0, lyrics.FocusLineIndex);

        var lines = CreateLines();
        lines[0].Words[1].StartMs = 1500;
        lines[0].Words[1].EndMs = 2000;
        lyrics.RefreshStates(lines);
        Assert.Equal(1, lyrics.FocusLineIndex);
    }

    [Fact]
    public void FocusLineIndex_is_minus_one_when_nothing_is_left_to_mark_while_syncing()
    {
        var lines = LyricsParser.Parse("Hola");
        lines[0].Words[0].StartMs = 1000;
        lines[0].Words[0].EndMs = 1500;
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(lines);

        lyrics.IsSyncing = true;

        Assert.Equal(-1, lyrics.FocusLineIndex);
    }

    [Fact]
    public void FocusLineIndex_notifies_when_it_changes()
    {
        var lyrics = new LyricsViewModel();
        lyrics.Rebuild(CreateLines());
        var notified = 0;
        lyrics.PropertyChanged += (_, e) => notified += e.PropertyName == nameof(LyricsViewModel.FocusLineIndex) ? 1 : 0;

        lyrics.SetSinging(new WordRef(0, 0));
        lyrics.SetSinging(new WordRef(0, 0));

        Assert.Equal(1, notified);
    }
}
