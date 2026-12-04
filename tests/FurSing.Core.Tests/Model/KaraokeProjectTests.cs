using FurSing.Core.Model;

namespace FurSing.Core.Tests.Model;

public class KaraokeProjectTests
{
    [Fact]
    public void Languages_defaults_to_es()
    {
        Assert.Equal(["es"], new KaraokeProject().Languages);
    }

    [Fact]
    public void Language_returns_the_first_of_Languages()
    {
        var project = new KaraokeProject { Languages = ["ja", "en"] };

        Assert.Equal("ja", project.Language);
    }

    [Fact]
    public void Language_setter_replaces_the_list_with_one_element()
    {
        var project = new KaraokeProject { Languages = ["ja", "en"] };

        project.Language = "FR";

        Assert.Equal(["fr"], project.Languages);
    }
}
