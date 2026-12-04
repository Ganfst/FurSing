using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Persistence;
using FurSing.Core.Settings;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>"Cada método público lanza ArgumentNullException ante una referencia nula" (sección 4).</summary>
public class ArgumentValidationTests
{
    [Fact]
    public void LyricsTiming_methods_throw_for_null_lines()
    {
        var w = new WordRef(0, 0);
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.Count(null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.FindNextToMark(null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.GetSyncedNeighbours(null!, w));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.Mark(null!, 0, Opt()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.DeriveEnd(null!, w, Opt()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearAll(null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearFrom(null!, w, Opt()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearWord(null!, w, Opt()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.FindWordAt(null!, 0));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.FindFirstEndingAfter(null!, 0));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.PlanStart(null!, 0, false, Opt()));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.HasPassedMarkWindow(null!, 0));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.Normalize(null!));
    }

    [Fact]
    public void LyricsTiming_methods_throw_for_null_options()
    {
        var lines = Song(E1Final);
        var w = new WordRef(0, 0);
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.Mark(lines, 0, null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.DeriveEnd(lines, w, null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearFrom(lines, w, null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.ClearWord(lines, w, null!));
        Assert.Throws<ArgumentNullException>(() => LyricsTiming.PlanStart(lines, 0, false, null!));
        AssertTimes(lines, E1Final);
    }

    [Fact]
    public void LyricsMerge_methods_throw_for_null()
    {
        var lines = Song(E1Final);
        Assert.Throws<ArgumentNullException>(() => LyricsMerge.Merge(null!, lines, Opt()));
        Assert.Throws<ArgumentNullException>(() => LyricsMerge.Merge(lines, null!, Opt()));
        Assert.Throws<ArgumentNullException>(() => LyricsMerge.Merge(lines, lines, null!));
        Assert.Throws<ArgumentNullException>(() => LyricsMerge.GetWordKey(null!));
    }

    [Fact]
    public void Settings_and_file_names_throw_for_null()
    {
        Assert.Throws<ArgumentNullException>(() => AppSettingsStore.Load(null!));
        Assert.Throws<ArgumentNullException>(() => AppSettingsStore.Save(null!, "x.json"));
        Assert.Throws<ArgumentNullException>(() => AppSettingsStore.Save(new AppSettings(), null!));
        Assert.Throws<ArgumentNullException>(() => FileNames.Sanitize(null!));
        Assert.Throws<ArgumentNullException>(() => FileNames.Sanitize("a", null!));
    }

    [Fact]
    public void Word_ref_ordering_is_document_order()
    {
        Assert.True(new WordRef(0, 5).CompareTo(new WordRef(1, 0)) < 0);
        Assert.True(new WordRef(1, 0).CompareTo(new WordRef(0, 5)) > 0);
        Assert.True(new WordRef(1, 2).CompareTo(new WordRef(1, 3)) < 0);
        Assert.Equal(0, new WordRef(2, 2).CompareTo(new WordRef(2, 2)));
    }
}
