using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Tests.Timing;
using static FurSing.Core.Tests.Timing.TimingTestKit;

namespace FurSing.Core.Tests.Lyrics;

public sealed class WordEffectMergeTests
{
    [Fact]
    public void A_word_keeps_its_effect_when_the_merge_keeps_its_timing()
    {
        var current = LyricsParser.Parse("Hola mundo cruel");
        MarkAll(current, Options(), 1000, 2000);
        current[0].Words[1].Effect = WordEffect.Pop;

        var result = LyricsMerge.Merge(current, LyricsParser.Parse("Hola mnudo cruel\nOtra linea"), Options());

        Assert.Equal("mnudo", result.Lines[0].Words[1].Text);
        Assert.Equal(WordEffect.Pop, result.Lines[0].Words[1].Effect);
        Assert.Null(result.Lines[0].Words[0].Effect);
        Assert.Null(result.Lines[1].Words[0].Effect);
    }

    [Fact]
    public void A_word_that_loses_its_timing_loses_its_effect_too()
    {
        var current = LyricsParser.Parse("Hola mundo");
        MarkAll(current, Options(), 1000, 2000);
        current[0].Words[0].Effect = WordEffect.Fade;

        var result = LyricsMerge.Merge(current, LyricsParser.Parse("Nada que ver aqui"), Options());

        Assert.All(result.Lines.SelectMany(l => l.Words), w => Assert.Null(w.Effect));
    }
}
