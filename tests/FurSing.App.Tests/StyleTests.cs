using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.Core.Model;
using FurSing.Core.Persistence;
using SkiaSharp;

namespace FurSing.App.Tests;

public sealed class StyleTests : ViewModelTestBase
{
    private string CreateImage(string name, int width = 8, int height = 4)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Red);
        using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
        var path = Path.Combine(Fixture.Folder, name);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private async Task<KaraokeProject> SaveAndReopenAsync()
    {
        var path = Path.Combine(Fixture.Folder, "estilo.fursing");
        Vm.Document.MarkDirty();
        Dialogs.ProjectSavePicks.Enqueue(path);
        Assert.True(Vm.TrySave());
        await Vm.OpenProjectAsync(path);
        return Vm.Document.Project;
    }

    // ---- Valores iniciales ----

    [Fact]
    public void A_new_view_model_shows_the_default_style()
    {
        Assert.Equal("Segoe UI", Vm.StyleFontFamily);
        Assert.Equal(64, Vm.StyleFontSize);
        Assert.Equal(1.2, Vm.StyleLineSpacing);
        Assert.Equal("#FFFFFF", Vm.StyleTextColor);
        Assert.Equal("#FF3B30", Vm.StyleHighlightColor);
        Assert.Equal(LyricsAlignment.Center, Vm.StyleAlignment);
        Assert.Equal(2, Vm.StyleLinesToDisplay);
        Assert.False(Vm.HasBackground);
        Assert.Equal(Strings.BackgroundDefault, Vm.BackgroundName);
        Assert.Null(Vm.PreviewBackgroundSource);
        Assert.Same(Vm.Document.Project.Style, Vm.PreviewStyle);
        Assert.Same(Vm.Document.Project, Vm.PreviewProject);
        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(3, Vm.Alignments.Count);
        Assert.Equal([1, 2, 3, 4], Vm.LinesToDisplayOptions);
    }

    // ---- Escritura en el proyecto ----

    [Fact]
    public void Each_style_property_writes_through_to_the_project_marks_it_dirty_and_bumps_the_version()
    {
        var style = Vm.Document.Project.Style;
        var steps = new (Action Change, Action Check)[]
        {
            (() => Vm.StyleFontFamily = "Arial", () => Assert.Equal("Arial", style.FontFamily)),
            (() => Vm.StyleFontSize = 90, () => Assert.Equal(90, style.FontSize)),
            (() => Vm.StyleLineSpacing = 1.5, () => Assert.Equal(1.5, style.LineSpacing)),
            (() => Vm.StyleAlignment = LyricsAlignment.Right, () => Assert.Equal(LyricsAlignment.Right, style.Alignment)),
            (() => Vm.StyleLinesToDisplay = 3, () => Assert.Equal(3, style.LinesToDisplay)),
            (() => Vm.StyleTextColor = "#112233", () => Assert.Equal(new RgbColor(0x11, 0x22, 0x33), style.TextColor)),
            (() => Vm.StyleHighlightColor = "#445566", () => Assert.Equal(new RgbColor(0x44, 0x55, 0x66), style.HighlightColor)),
        };

        foreach (var (change, check) in steps)
        {
            var before = Vm.StyleVersion;

            change();

            check();
            Assert.Equal(before + 1, Vm.StyleVersion);
            Assert.True(Vm.Document.IsDirty);
            Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));
        }
    }

    [Fact]
    public void Numbers_are_clamped_with_the_style_limits()
    {
        Vm.StyleFontSize = 5000;
        Assert.Equal(StyleLimits.MaxFontSize, Vm.StyleFontSize);
        Assert.Equal(StyleLimits.MaxFontSize, Vm.Document.Project.Style.FontSize);

        Vm.StyleFontSize = 1;
        Assert.Equal(StyleLimits.MinFontSize, Vm.StyleFontSize);

        Vm.StyleLineSpacing = 99;
        Assert.Equal(StyleLimits.MaxLineSpacing, Vm.Document.Project.Style.LineSpacing);

        Vm.StyleLineSpacing = 0;
        Assert.Equal(StyleLimits.MinLineSpacing, Vm.StyleLineSpacing);

        Vm.StyleLinesToDisplay = 9;
        Assert.Equal(StyleLimits.MaxLinesToDisplay, Vm.Document.Project.Style.LinesToDisplay);

        Vm.StyleLinesToDisplay = -3;
        Assert.Equal(StyleLimits.MinLinesToDisplay, Vm.StyleLinesToDisplay);

        Vm.StyleFontSize = double.NaN;
        Assert.Equal(StyleLimits.DefaultFontSize, Vm.StyleFontSize);
    }

    [Theory]
    [InlineData("zzz")]
    [InlineData("#12345")]
    [InlineData("#GG0000")]
    [InlineData("")]
    public void An_invalid_colour_is_rejected_and_the_box_is_told_to_show_the_old_one(string text)
    {
        var raised = new List<string?>();
        Vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        var version = Vm.StyleVersion;

        Vm.StyleTextColor = text;

        Assert.Equal("#FFFFFF", Vm.StyleTextColor);
        Assert.Equal(new RgbColor(255, 255, 255), Vm.Document.Project.Style.TextColor);
        Assert.Contains(nameof(Vm.StyleTextColor), raised);
        Assert.Equal(version, Vm.StyleVersion);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public void A_colour_without_hash_or_in_lowercase_is_accepted_and_normalised()
    {
        Vm.StyleHighlightColor = "00ff7f";

        Assert.Equal("#00FF7F", Vm.StyleHighlightColor);
        Assert.Equal(new RgbColor(0, 0xFF, 0x7F), Vm.Document.Project.Style.HighlightColor);
    }

    // ---- Abrir, nuevo, guardar ----

    [Fact]
    public async Task Opening_a_project_shows_its_style_without_marking_it_dirty()
    {
        await OpenAsync(project =>
        {
            project.Style.FontFamily = "Arial";
            project.Style.FontSize = 80;
            project.Style.LineSpacing = 2;
            project.Style.TextColor = new RgbColor(1, 2, 3);
            project.Style.HighlightColor = new RgbColor(4, 5, 6);
            project.Style.Alignment = LyricsAlignment.Left;
            project.Style.LinesToDisplay = 4;
        });

        Assert.Equal("Arial", Vm.StyleFontFamily);
        Assert.Equal(80, Vm.StyleFontSize);
        Assert.Equal(2, Vm.StyleLineSpacing);
        Assert.Equal("#010203", Vm.StyleTextColor);
        Assert.Equal("#040506", Vm.StyleHighlightColor);
        Assert.Equal(LyricsAlignment.Left, Vm.StyleAlignment);
        Assert.Equal(4, Vm.StyleLinesToDisplay);
        Assert.False(Vm.Document.IsDirty);
        Assert.Same(Vm.Document.Project.Style, Vm.PreviewStyle);
    }

    [Fact]
    public async Task Opening_clamps_out_of_range_values_in_the_file()
    {
        await OpenAsync(project =>
        {
            project.Style.FontSize = 9999;
            project.Style.LinesToDisplay = 0;
        });

        Assert.Equal(StyleLimits.MaxFontSize, Vm.StyleFontSize);
        Assert.Equal(StyleLimits.MinLinesToDisplay, Vm.StyleLinesToDisplay);
        Assert.Equal(StyleLimits.MaxFontSize, Vm.Document.Project.Style.FontSize);
    }

    [Fact]
    public async Task A_new_project_restores_the_default_style()
    {
        await OpenAsync(project => project.Style.FontSize = 120);
        Assert.Equal(120, Vm.StyleFontSize);

        Vm.NewProject();

        Assert.Equal(64, Vm.StyleFontSize);
        Assert.Equal("#FFFFFF", Vm.StyleTextColor);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task Saving_and_reopening_keeps_every_style_value()
    {
        Vm.StyleFontFamily = "Arial";
        Vm.StyleFontSize = 77;
        Vm.StyleLineSpacing = 1.7;
        Vm.StyleTextColor = "#0A0B0C";
        Vm.StyleHighlightColor = "#C0B0A0";
        Vm.StyleAlignment = LyricsAlignment.Right;
        Vm.StyleLinesToDisplay = 3;

        var project = await SaveAndReopenAsync();

        Assert.Equal("Arial", project.Style.FontFamily);
        Assert.Equal(77, project.Style.FontSize);
        Assert.Equal(1.7, project.Style.LineSpacing);
        Assert.Equal(new RgbColor(0x0A, 0x0B, 0x0C), project.Style.TextColor);
        Assert.Equal(new RgbColor(0xC0, 0xB0, 0xA0), project.Style.HighlightColor);
        Assert.Equal(LyricsAlignment.Right, project.Style.Alignment);
        Assert.Equal(3, project.Style.LinesToDisplay);
        Assert.Equal(77, Vm.StyleFontSize);
        Assert.Equal("#0A0B0C", Vm.StyleTextColor);
    }

    // ---- Fondo ----

    [Fact]
    public void Choosing_a_background_loads_it_and_stores_the_full_path()
    {
        var image = CreateImage("fondo.png");
        Dialogs.ImagePicks.Enqueue(image);

        Vm.ChooseBackgroundCommand.Execute(null);

        Assert.True(Vm.HasBackground);
        Assert.NotNull(Vm.PreviewBackgroundSource);
        Assert.Equal(image, Vm.Document.Project.Style.Background);
        Assert.Equal("fondo.png", Vm.BackgroundName);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(string.Format(Strings.StatusBackgroundSet, "fondo.png"), Vm.StatusText);
        Assert.True(Vm.ClearBackgroundCommand.CanExecute(null));
    }

    [Fact]
    public void Cancelling_the_background_dialog_changes_nothing()
    {
        Dialogs.ImagePicks.Enqueue(null);

        Vm.ChooseBackgroundCommand.Execute(null);

        Assert.False(Vm.HasBackground);
        Assert.False(Vm.Document.IsDirty);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public void An_image_that_cannot_be_loaded_shows_an_error_and_changes_nothing()
    {
        var good = CreateImage("bueno.png");
        Dialogs.ImagePicks.Enqueue(good);
        Vm.ChooseBackgroundCommand.Execute(null);
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));
        var bad = Fixture.CreateFile("roto.png", "esto no es una imagen");
        Dialogs.ImagePicks.Enqueue(bad);

        Vm.ChooseBackgroundCommand.Execute(null);

        Assert.Equal([string.Format(Strings.BackgroundLoadFailed, "roto.png")], Dialogs.Errors);
        Assert.Equal(good, Vm.Document.Project.Style.Background);
        Assert.NotNull(Vm.PreviewBackgroundSource);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public void Clearing_the_background_restores_the_default()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("fondo.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));
        var version = Vm.StyleVersion;

        Vm.ClearBackgroundCommand.Execute(null);

        Assert.False(Vm.HasBackground);
        Assert.Null(Vm.PreviewBackgroundSource);
        Assert.Null(Vm.Document.Project.Style.Background);
        Assert.Equal(Strings.BackgroundDefault, Vm.BackgroundName);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(version + 1, Vm.StyleVersion);
        Assert.Equal(Strings.StatusBackgroundCleared, Vm.StatusText);
        Assert.False(Vm.ClearBackgroundCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_background_survives_saving_and_reopening()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("fondo.png"));
        Vm.ChooseBackgroundCommand.Execute(null);

        await SaveAndReopenAsync();

        Assert.NotNull(Vm.PreviewBackgroundSource);
        Assert.Equal("fondo.png", Vm.BackgroundName);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public async Task A_missing_background_on_open_keeps_the_reference_and_warns_in_the_status_bar()
    {
        var missing = Path.Combine(Fixture.Folder, "desaparecida.png");

        await OpenAsync(project => (project.Style.BackgroundMode, project.Style.Background) = (BackgroundMode.Image, missing));

        Assert.Null(Vm.PreviewBackgroundSource);
        Assert.True(Vm.HasBackground);
        Assert.Equal(missing, Vm.Document.Project.Style.Background);
        Assert.Equal("desaparecida.png", Vm.BackgroundName);
        Assert.Equal(string.Format(Strings.StatusBackgroundMissing, "desaparecida.png"), Vm.StatusText);
        Assert.False(Vm.Document.IsDirty);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task Opening_a_project_with_an_unreadable_background_does_the_same()
    {
        var broken = Fixture.CreateFile("rota.png", "no es una imagen");

        await OpenAsync(project => (project.Style.BackgroundMode, project.Style.Background) = (BackgroundMode.Image, broken));

        Assert.Null(Vm.PreviewBackgroundSource);
        Assert.Equal(broken, Vm.Document.Project.Style.Background);
        Assert.Equal(string.Format(Strings.StatusBackgroundMissing, "rota.png"), Vm.StatusText);
    }

    [Fact]
    public async Task Opening_another_project_drops_the_previous_background()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("fondo.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));

        await OpenAsync();

        Assert.Null(Vm.PreviewBackgroundSource);
        Assert.False(Vm.HasBackground);
    }

    // ---- Arrastrar imágenes ----

    [Theory]
    [InlineData("fondo.png")]
    [InlineData("fondo.JPG")]
    public async Task Dropping_an_image_sets_it_as_the_background(string name)
    {
        var path = CreateImage(name);

        await Vm.OpenFilesAsync([path]);

        Assert.Equal(path, Vm.Document.Project.Style.Background);
        Assert.NotNull(Vm.PreviewBackgroundSource);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task Dropping_a_project_together_with_an_image_opens_the_project_first()
    {
        var image = CreateImage("fondo.png");
        var project = Fixture.SaveProject(ViewModelFixture.CreateProject(null));

        await Vm.OpenFilesAsync([image, project]);

        Assert.Equal(project, Vm.Document.FilePath);
        Assert.False(Vm.HasBackground);
    }

    [Fact]
    public async Task Dropping_audio_with_an_image_loads_both()
    {
        var image = CreateImage("fondo.png");
        var audio = Fixture.CreateFile("a.mp3");

        await Vm.OpenFilesAsync([image, audio]);

        Assert.True(Vm.HasAudio);
        Assert.Equal(image, Vm.Document.Project.Style.Background);
    }

    [Fact]
    public async Task Dropping_an_unreadable_image_shows_an_error()
    {
        var bad = Fixture.CreateFile("rota.jpg", "no es una imagen");

        await Vm.OpenFilesAsync([bad]);

        Assert.Equal([string.Format(Strings.BackgroundLoadFailed, "rota.jpg")], Dialogs.Errors);
        Assert.False(Vm.HasBackground);
    }

    [Fact]
    public async Task Dropping_an_image_while_syncing_does_nothing()
    {
        var path = CreateImage("fondo.png");
        Vm.IsSyncing = true;

        await Vm.OpenFilesAsync([path]);

        Assert.False(Vm.HasBackground);
    }

    // ---- Bloqueo durante la sincronización ----

    [Fact]
    public void The_background_commands_are_disabled_while_syncing()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("fondo.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        Assert.True(Vm.ChooseBackgroundCommand.CanExecute(null));
        Assert.True(Vm.ClearBackgroundCommand.CanExecute(null));

        Vm.IsSyncing = true;

        Assert.False(Vm.ChooseBackgroundCommand.CanExecute(null));
        Assert.False(Vm.ClearBackgroundCommand.CanExecute(null));

        Vm.IsSyncing = false;

        Assert.True(Vm.ChooseBackgroundCommand.CanExecute(null));
        Assert.True(Vm.ClearBackgroundCommand.CanExecute(null));
    }

    [Fact]
    public void Font_families_are_loaded_once()
    {
        var first = Vm.FontFamilies;

        Assert.Same(first, Vm.FontFamilies);
        Assert.NotEmpty(first);
    }

    [Fact]
    public async Task FontFamilies_always_contains_the_project_font_in_sorted_position()
    {
        var changes = new List<string?>();
        Vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        _ = Vm.FontFamilies;

        await OpenAsync(project => project.Style.FontFamily = "Zzz Fuente Inexistente");

        Assert.Contains("Zzz Fuente Inexistente", Vm.FontFamilies);
        Assert.Contains(nameof(Vm.FontFamilies), changes);
        Assert.Equal("Zzz Fuente Inexistente", Vm.StyleFontFamily);
        var sorted = Vm.FontFamilies.ToList();
        Assert.Equal(sorted.Count - 1, sorted.IndexOf("Zzz Fuente Inexistente"));
    }

    [Fact]
    public void A_value_clamped_back_to_the_current_one_does_not_dirty_the_project_or_bump_the_version()
    {
        Vm.StyleFontSize = StyleLimits.MaxFontSize;
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));
        var version = Vm.StyleVersion;

        Vm.StyleFontSize = StyleLimits.MaxFontSize + 500;

        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(version, Vm.StyleVersion);
        Assert.Equal(StyleLimits.MaxFontSize, Vm.StyleFontSize);
    }

    [Fact]
    public void Choosing_the_current_background_again_does_nothing()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("fondo.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));
        var version = Vm.StyleVersion;
        var image = Vm.PreviewBackgroundSource;
        Dialogs.ImagePicks.Enqueue(Path.Combine(Fixture.Folder, "fondo.png"));

        Vm.ChooseBackgroundCommand.Execute(null);

        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(version, Vm.StyleVersion);
        Assert.Same(image, Vm.PreviewBackgroundSource);
    }
}
