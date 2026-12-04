using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.Core.Model;

namespace FurSing.App.Tests;

/// <summary>Texto, contorno, sombra, posición, transiciones y portada: las propiedades nuevas del estilo.</summary>
public sealed class StyleEffectsTests : ViewModelTestBase
{
    private KaraokeStyle Style => Vm.Document.Project.Style;

    private TitleCard Card => Vm.Document.Project.TitleCard;

    [Fact]
    public void A_new_view_model_shows_the_defaults_of_the_model()
    {
        var style = new KaraokeStyle();
        var card = new TitleCard();

        Assert.Equal(style.Bold, Vm.StyleBold);
        Assert.Equal(style.Italic, Vm.StyleItalic);
        Assert.False(Vm.StyleUpperCase);
        Assert.Equal(style.LetterSpacing, Vm.StyleLetterSpacing);
        Assert.Equal(style.WordSpacing, Vm.StyleWordSpacing);
        Assert.Equal(style.OutlineColor.ToString(), Vm.StyleOutlineColor);
        Assert.Equal(style.OutlineOpacity, Vm.StyleOutlineOpacity);
        Assert.Equal(style.OutlineWidth, Vm.StyleOutlineWidth);
        Assert.Equal(style.ShadowColor.ToString(), Vm.StyleShadowColor);
        Assert.Equal(style.ShadowOpacity, Vm.StyleShadowOpacity);
        Assert.Equal(style.ShadowOffset, Vm.StyleShadowOffset);
        Assert.Equal(style.ShadowBlur, Vm.StyleShadowBlur);
        Assert.Equal(style.VerticalPosition, Vm.StyleVerticalPosition);
        Assert.Equal(style.VerticalMargin, Vm.StyleVerticalMargin);
        Assert.Equal(style.PageIn, Vm.StylePageIn);
        Assert.Equal(style.PageOut, Vm.StylePageOut);
        Assert.Equal(style.TransitionMs, Vm.StyleTransitionMs);
        Assert.Equal(style.WordEffect, Vm.StyleWordEffect);
        Assert.Equal(card.Enabled, Vm.TitleCardEnabled);
        Assert.Equal(card.ShowArtist, Vm.TitleCardShowArtist);
        Assert.Equal(card.ShowAlbum, Vm.TitleCardShowAlbum);
        Assert.Equal(card.DurationMs / 1000.0, Vm.TitleCardSeconds);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public void The_option_lists_hold_every_enum_value_with_a_spanish_name()
    {
        Assert.Equal(Enum.GetValues<VerticalPosition>(), Vm.VerticalPositions.Select(option => option.Value));
        Assert.Equal(Enum.GetValues<PageTransition>(), Vm.PageTransitions.Select(option => option.Value));
        Assert.Equal(Enum.GetValues<WordEffect>(), Vm.WordEffects.Select(option => option.Value));
        Assert.All(Vm.VerticalPositions.Select(option => option.Label)
            .Concat(Vm.PageTransitions.Select(option => option.Label))
            .Concat(Vm.WordEffects.Select(option => option.Label)), label => Assert.False(string.IsNullOrWhiteSpace(label)));
        Assert.Equal(Strings.VerticalTop, Vm.VerticalPositions[0].Label);
        Assert.Equal(Strings.TransitionNone, Vm.PageTransitions[0].Label);
        Assert.Equal(Strings.WordEffectWipe, Vm.WordEffects[0].Label);
    }

    [Fact]
    public void Each_property_writes_through_marks_the_project_dirty_and_bumps_the_version()
    {
        var steps = new (Action Change, Action Check)[]
        {
            (() => Vm.StyleBold = false, () => Assert.False(Style.Bold)),
            (() => Vm.StyleItalic = true, () => Assert.True(Style.Italic)),
            (() => Vm.StyleUpperCase = true, () => Assert.Equal(TextCase.Upper, Style.TextCase)),
            (() => Vm.StyleLetterSpacing = 4, () => Assert.Equal(4, Style.LetterSpacing)),
            (() => Vm.StyleWordSpacing = 150, () => Assert.Equal(150, Style.WordSpacing)),
            (() => Vm.StyleOutlineColor = "#112233", () => Assert.Equal(new RgbColor(0x11, 0x22, 0x33), Style.OutlineColor)),
            (() => Vm.StyleOutlineOpacity = 40, () => Assert.Equal(40, Style.OutlineOpacity)),
            (() => Vm.StyleOutlineWidth = 6, () => Assert.Equal(6, Style.OutlineWidth)),
            (() => Vm.StyleShadowColor = "445566", () => Assert.Equal(new RgbColor(0x44, 0x55, 0x66), Style.ShadowColor)),
            (() => Vm.StyleShadowOpacity = 30, () => Assert.Equal(30, Style.ShadowOpacity)),
            (() => Vm.StyleShadowOffset = 7, () => Assert.Equal(7, Style.ShadowOffset)),
            (() => Vm.StyleShadowBlur = 9, () => Assert.Equal(9, Style.ShadowBlur)),
            (() => Vm.StyleVerticalPosition = VerticalPosition.Top, () => Assert.Equal(VerticalPosition.Top, Style.VerticalPosition)),
            (() => Vm.StyleVerticalMargin = 12, () => Assert.Equal(12, Style.VerticalMargin)),
            (() => Vm.StylePageIn = PageTransition.Zoom, () => Assert.Equal(PageTransition.Zoom, Style.PageIn)),
            (() => Vm.StylePageOut = PageTransition.SlideUp, () => Assert.Equal(PageTransition.SlideUp, Style.PageOut)),
            (() => Vm.StyleTransitionMs = 700, () => Assert.Equal(700, Style.TransitionMs)),
            (() => Vm.StyleWordEffect = WordEffect.Pop, () => Assert.Equal(WordEffect.Pop, Style.WordEffect)),
            (() => Vm.TitleCardEnabled = false, () => Assert.False(Card.Enabled)),
            (() => Vm.TitleCardShowArtist = false, () => Assert.False(Card.ShowArtist)),
            (() => Vm.TitleCardShowAlbum = true, () => Assert.True(Card.ShowAlbum)),
            (() => Vm.TitleCardSeconds = 6.5, () => Assert.Equal(6500, Card.DurationMs)),
        };

        foreach (var (change, check) in steps)
        {
            Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));
            var version = Vm.StyleVersion;

            change();

            check();
            Assert.True(Vm.Document.IsDirty);
            Assert.Equal(version + 1, Vm.StyleVersion);
        }
    }

    [Fact]
    public void Setting_the_same_value_changes_nothing()
    {
        var version = Vm.StyleVersion;

        Vm.StyleBold = Style.Bold;
        Vm.StyleWordEffect = Style.WordEffect;
        Vm.TitleCardEnabled = Card.Enabled;
        Vm.StyleOutlineColor = Style.OutlineColor.ToString();

        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(version, Vm.StyleVersion);
    }

    [Fact]
    public void Numbers_are_clamped_to_the_limits_and_the_clamped_value_is_stored()
    {
        Vm.StyleLetterSpacing = 1000;
        Assert.Equal(StyleLimits.MaxLetterSpacing, Vm.StyleLetterSpacing);
        Assert.Equal(StyleLimits.MaxLetterSpacing, Style.LetterSpacing);

        Vm.StyleWordSpacing = 0;
        Assert.Equal(StyleLimits.MinWordSpacing, Style.WordSpacing);

        Vm.StyleOutlineOpacity = 500;
        Assert.Equal(100, Style.OutlineOpacity);

        Vm.StyleOutlineWidth = -3;
        Assert.Equal(0, Vm.StyleOutlineWidth);

        Vm.StyleShadowOpacity = -1;
        Assert.Equal(0, Style.ShadowOpacity);

        Vm.StyleShadowOffset = 99;
        Assert.Equal(StyleLimits.MaxShadowOffset, Style.ShadowOffset);

        Vm.StyleShadowBlur = 99;
        Assert.Equal(StyleLimits.MaxShadowBlur, Style.ShadowBlur);

        Vm.StyleVerticalMargin = 999;
        Assert.Equal(StyleLimits.MaxVerticalMargin, Style.VerticalMargin);

        Vm.StyleTransitionMs = 99999;
        Assert.Equal(StyleLimits.MaxTransitionMs, Vm.StyleTransitionMs);
        Assert.Equal(StyleLimits.MaxTransitionMs, Style.TransitionMs);

        Vm.StyleTransitionMs = -5;
        Assert.Equal(0, Style.TransitionMs);

        Vm.TitleCardSeconds = 99;
        Assert.Equal(15, Vm.TitleCardSeconds);
        Assert.Equal(15000, Card.DurationMs);

        Vm.TitleCardSeconds = 0.2;
        Assert.Equal(1, Vm.TitleCardSeconds);
        Assert.Equal(1000, Card.DurationMs);
    }

    [Fact]
    public void An_invalid_colour_is_rejected_and_the_previous_one_kept()
    {
        Vm.StyleOutlineColor = "nope";
        Vm.StyleShadowColor = "#12";

        Assert.Equal("#000000", Vm.StyleOutlineColor);
        Assert.Equal("#000000", Vm.StyleShadowColor);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Opening_a_project_shows_its_values_without_marking_it()
    {
        await OpenAsync(project =>
        {
            project.Style.Italic = true;
            project.Style.TextCase = TextCase.Upper;
            project.Style.OutlineColor = new RgbColor(1, 2, 3);
            project.Style.ShadowBlur = 5;
            project.Style.VerticalPosition = VerticalPosition.Bottom;
            project.Style.PageIn = PageTransition.None;
            project.Style.TransitionMs = 450;
            project.Style.WordEffect = WordEffect.Underline;
            project.TitleCard.Enabled = false;
            project.TitleCard.ShowAlbum = true;
            project.TitleCard.DurationMs = 7000;
        });

        Assert.True(Vm.StyleItalic);
        Assert.True(Vm.StyleUpperCase);
        Assert.Equal("#010203", Vm.StyleOutlineColor);
        Assert.Equal(5, Vm.StyleShadowBlur);
        Assert.Equal(VerticalPosition.Bottom, Vm.StyleVerticalPosition);
        Assert.Equal(PageTransition.None, Vm.StylePageIn);
        Assert.Equal(450, Vm.StyleTransitionMs);
        Assert.Equal(WordEffect.Underline, Vm.StyleWordEffect);
        Assert.False(Vm.TitleCardEnabled);
        Assert.True(Vm.TitleCardShowAlbum);
        Assert.Equal(7, Vm.TitleCardSeconds);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task A_new_project_goes_back_to_the_defaults()
    {
        await OpenAsync(project => project.Style.Italic = true);

        Vm.NewProject();

        Assert.False(Vm.StyleItalic);
        Assert.True(Vm.TitleCardEnabled);
    }

    [Fact]
    public void Editing_the_song_data_refreshes_the_preview_because_the_title_card_shows_it()
    {
        var version = Vm.StyleVersion;
        Vm.Title = "Canción";
        Assert.Equal(version + 1, Vm.StyleVersion);

        Vm.Artist = "Artista";
        Assert.Equal(version + 2, Vm.StyleVersion);

        Vm.Album = "Álbum";
        Assert.Equal(version + 3, Vm.StyleVersion);
        Assert.Equal("Álbum", Vm.Document.Project.Metadata.Album);
    }

    [Fact]
    public async Task Opening_a_project_with_song_data_does_not_count_as_an_edit()
    {
        await OpenAsync();

        Assert.False(Vm.Document.IsDirty);
        Assert.Equal("Canción", Vm.Title);
    }
}
