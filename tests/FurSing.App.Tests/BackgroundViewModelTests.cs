using FurSing.App.Preview;
using FurSing.App.Resources;
using FurSing.App.Tests.Fakes;
using FurSing.Core.Model;
using SkiaSharp;

namespace FurSing.App.Tests;

public sealed class BackgroundViewModelTests : ViewModelTestBase
{
    private FakeBackgroundSourceFactory Factory => Fixture.Backgrounds;

    private string CreateImage(string name)
    {
        using var bitmap = new SKBitmap(8, 4);
        bitmap.Erase(SKColors.Red);
        using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
        var path = Path.Combine(Fixture.Folder, name);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private string[] CreateImages(int count) =>
        [.. Enumerable.Range(0, count).Select(i => CreateImage($"f{i:D2}.png"))];

    private void Saved() => Vm.Document.MarkSaved(Path.Combine(Fixture.Folder, "x.fursing"));

    private async Task<KaraokeProject> SaveAndReopenAsync()
    {
        var path = Path.Combine(Fixture.Folder, "fondo.fursing");
        Vm.Document.MarkDirty();
        Dialogs.ProjectSavePicks.Enqueue(path);
        Assert.True(Vm.TrySave());
        await Vm.OpenProjectAsync(path);
        return Vm.Document.Project;
    }

    // ---- Modo y opciones comunes ----

    [Fact]
    public void A_new_project_has_the_default_background_and_options()
    {
        Assert.Equal(BackgroundMode.Default, Vm.StyleBackgroundMode);
        Assert.Equal(
            [Strings.BackgroundModeDefault, Strings.BackgroundModeImage, Strings.BackgroundModeSlideshow, Strings.BackgroundModeVideo],
            Vm.BackgroundModes.Select(mode => mode.Label));
        Assert.Equal(
            [BackgroundMode.Default, BackgroundMode.Image, BackgroundMode.Slideshow, BackgroundMode.Video],
            Vm.BackgroundModes.Select(mode => mode.Value));
        Assert.False(Vm.IsBackgroundImageMode || Vm.IsBackgroundSlideshowMode || Vm.IsBackgroundVideoMode);
        Assert.Equal(0, Vm.StyleBackgroundDim);
        Assert.False(Vm.StyleBackgroundReactive);
        Assert.Equal(StyleLimits.DefaultReactiveStrength, Vm.StyleReactiveStrength);
        Assert.Equal(StyleLimits.DefaultSlideSeconds, Vm.StyleSlideSeconds);
        Assert.Equal(StyleLimits.DefaultSlideTransitionMs, Vm.StyleSlideTransitionMs);
        Assert.Empty(Vm.BackgroundImageItems);
        Assert.Equal(Strings.BackgroundImagesNone, Vm.BackgroundImagesSummary);
        Assert.Equal(Strings.BackgroundVideoNone, Vm.BackgroundVideoName);
        Assert.False(Vm.HasBackgroundVideo);
        Assert.Equal("", Vm.BackgroundNotice);
        Assert.False(Vm.HasBackgroundNotice);
        Assert.Null(Vm.PreviewBackgroundSource);
        Assert.False(Vm.Document.IsDirty);
    }

    [Fact]
    public void Changing_the_mode_writes_the_style_marks_the_document_and_notifies_the_page_flags()
    {
        var changed = new List<string?>();
        Vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        var version = Vm.StyleVersion;

        Vm.StyleBackgroundMode = BackgroundMode.Slideshow;

        Assert.Equal(BackgroundMode.Slideshow, Vm.Document.Project.Style.BackgroundMode);
        Assert.True(Vm.Document.IsDirty);
        Assert.True(Vm.StyleVersion > version);
        Assert.True(Vm.IsBackgroundSlideshowMode);
        Assert.Contains(nameof(Vm.IsBackgroundImageMode), changed);
        Assert.Contains(nameof(Vm.IsBackgroundSlideshowMode), changed);
        Assert.Contains(nameof(Vm.IsBackgroundVideoMode), changed);
    }

    [Fact]
    public void The_numeric_options_are_clamped_to_the_style_limits()
    {
        Vm.StyleBackgroundDim = 500;
        Vm.StyleReactiveStrength = 500;
        Vm.StyleSlideSeconds = 0.5;
        Vm.StyleSlideTransitionMs = 99999;

        Assert.Equal(StyleLimits.MaxBackgroundDim, Vm.StyleBackgroundDim);
        Assert.Equal(StyleLimits.MaxReactiveStrength, Vm.StyleReactiveStrength);
        Assert.Equal(StyleLimits.MinSlideSeconds, Vm.StyleSlideSeconds);
        Assert.Equal(StyleLimits.MaxSlideTransitionMs, Vm.StyleSlideTransitionMs);
        var style = Vm.Document.Project.Style;
        Assert.Equal(80, style.BackgroundDim);
        Assert.Equal(100, style.ReactiveStrength);
        Assert.Equal(2, style.SlideSeconds);
        Assert.Equal(3000, style.SlideTransitionMs);

        Vm.StyleBackgroundDim = -3;
        Assert.Equal(0, Vm.StyleBackgroundDim);
    }

    [Fact]
    public void Dim_and_reactive_options_mark_the_document_and_repaint_without_rebuilding_the_source()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("fondo.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        Saved();
        var requests = Factory.Requests.Count;
        var source = Vm.PreviewBackgroundSource;
        var version = Vm.StyleVersion;

        Vm.StyleBackgroundDim = 40;
        Vm.StyleBackgroundReactive = true;
        Vm.StyleReactiveStrength = 70;

        Assert.Equal(requests, Factory.Requests.Count);
        Assert.Same(source, Vm.PreviewBackgroundSource);
        Assert.Equal(0, Factory.Created[0].DisposeCount);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal(version + 3, Vm.StyleVersion);
        var style = Vm.Document.Project.Style;
        Assert.Equal((40d, true, 70d), (style.BackgroundDim, style.BackgroundReactive, style.ReactiveStrength));
    }

    [Fact]
    public void The_slide_options_rebuild_the_source()
    {
        Vm.StyleBackgroundMode = BackgroundMode.Slideshow;
        Dialogs.ImagesPicks.Enqueue(CreateImages(2));
        Vm.AddBackgroundImagesCommand.Execute(null);
        var requests = Factory.Requests.Count;

        Vm.StyleSlideSeconds = 12;
        Vm.StyleSlideTransitionMs = 0;

        Assert.Equal(requests + 2, Factory.Requests.Count);
        Assert.Equal((12d, 0), (Factory.Requests[^1].SlideSeconds, Factory.Requests[^1].SlideTransitionMs));
    }

    // ---- Una imagen ----

    [Fact]
    public void Choosing_an_image_sets_the_mode_to_image_and_clearing_it_goes_back_to_default()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("fondo.png"));

        Vm.ChooseBackgroundCommand.Execute(null);

        Assert.Equal(BackgroundMode.Image, Vm.StyleBackgroundMode);
        Assert.True(Vm.IsBackgroundImageMode);
        Assert.Equal(BackgroundMode.Image, Vm.Document.Project.Style.BackgroundMode);
        Assert.NotNull(Vm.PreviewBackgroundSource);

        Vm.ClearBackgroundCommand.Execute(null);

        Assert.Equal(BackgroundMode.Default, Vm.StyleBackgroundMode);
        Assert.Null(Vm.PreviewBackgroundSource);
    }

    [Fact]
    public void Clearing_the_image_keeps_the_mode_when_it_was_not_image()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("fondo.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        Vm.StyleBackgroundMode = BackgroundMode.Slideshow;

        Vm.ClearBackgroundCommand.Execute(null);

        Assert.Equal(BackgroundMode.Slideshow, Vm.StyleBackgroundMode);
    }

    [Fact]
    public async Task Dropping_an_image_sets_the_mode_to_image()
    {
        await Vm.OpenFilesAsync([CreateImage("suelta.png")]);

        Assert.Equal(BackgroundMode.Image, Vm.StyleBackgroundMode);
    }

    // ---- Varias imágenes ----

    [Fact]
    public void Adding_images_appends_them_in_order_skipping_the_ones_already_there()
    {
        var images = CreateImages(4);
        Dialogs.ImagesPicks.Enqueue([images[2], images[0]]);
        Vm.AddBackgroundImagesCommand.Execute(null);
        Saved();
        Dialogs.ImagesPicks.Enqueue([images[0], images[3], images[3], images[1]]);

        Vm.AddBackgroundImagesCommand.Execute(null);

        Assert.Equal([images[2], images[0], images[3], images[1]], Vm.BackgroundImageItems.Select(item => item.Path));
        Assert.Equal(Vm.BackgroundImageItems.Select(item => item.Path), Vm.Document.Project.Style.BackgroundImages);
        Assert.Equal(string.Format(Strings.BackgroundImagesMany, 4), Vm.BackgroundImagesSummary);
        Assert.Equal(string.Format(Strings.StatusBackgroundImagesAdded, 2), Vm.StatusText);
        Assert.True(Vm.Document.IsDirty);
        Assert.Equal([null, Path.GetDirectoryName(images[0])], Dialogs.ImagesPickCalls);
    }

    [Fact]
    public void Adding_images_does_not_change_the_mode()
    {
        Dialogs.ImagesPicks.Enqueue(CreateImages(1));

        Vm.AddBackgroundImagesCommand.Execute(null);

        Assert.Equal(BackgroundMode.Default, Vm.StyleBackgroundMode);
        Assert.Equal(Strings.BackgroundImagesOne, Vm.BackgroundImagesSummary);
    }

    [Fact]
    public void Adding_stops_at_fifty_and_says_how_many_were_left_out()
    {
        var images = CreateImages(55);
        Dialogs.ImagesPicks.Enqueue(images[..30]);
        Vm.AddBackgroundImagesCommand.Execute(null);
        Dialogs.ImagesPicks.Enqueue(images[20..]);

        Vm.AddBackgroundImagesCommand.Execute(null);

        Assert.Equal(StyleLimits.MaxBackgroundImages, Vm.BackgroundImageItems.Count);
        Assert.Equal(images[..50], Vm.BackgroundImageItems.Select(item => item.Path));
        Assert.Equal(string.Format(Strings.StatusBackgroundImagesLeftOut, 20, 5, 50), Vm.StatusText);
    }

    [Fact]
    public void Cancelling_the_image_dialog_or_picking_only_known_images_changes_nothing()
    {
        var images = CreateImages(2);
        Dialogs.ImagesPicks.Enqueue(images);
        Vm.AddBackgroundImagesCommand.Execute(null);
        Saved();
        Dialogs.ImagesPicks.Enqueue([]);
        Vm.AddBackgroundImagesCommand.Execute(null);
        Dialogs.ImagesPicks.Enqueue([images[1]]);

        Vm.AddBackgroundImagesCommand.Execute(null);

        Assert.Equal(2, Vm.BackgroundImageItems.Count);
        Assert.False(Vm.Document.IsDirty);
        Assert.Equal(Strings.StatusBackgroundImagesNothingNew, Vm.StatusText);
    }

    [Fact]
    public void Removing_and_moving_images_keeps_the_list_and_the_style_in_step()
    {
        var images = CreateImages(3);
        Dialogs.ImagesPicks.Enqueue(images);
        Vm.AddBackgroundImagesCommand.Execute(null);
        var items = Vm.BackgroundImageItems.ToList();

        Vm.MoveBackgroundImageUpCommand.Execute(items[2]);
        Assert.Equal([images[0], images[2], images[1]], Vm.Document.Project.Style.BackgroundImages);
        Assert.Equal([items[0], items[2], items[1]], Vm.BackgroundImageItems);

        Vm.MoveBackgroundImageDownCommand.Execute(items[0]);
        Assert.Equal([images[2], images[0], images[1]], Vm.Document.Project.Style.BackgroundImages);

        // En los extremos no hace nada.
        Saved();
        Vm.MoveBackgroundImageUpCommand.Execute(items[2]);
        Vm.MoveBackgroundImageDownCommand.Execute(items[1]);
        Assert.False(Vm.Document.IsDirty);

        Vm.RemoveBackgroundImageCommand.Execute(items[0]);
        Assert.Equal([images[2], images[1]], Vm.Document.Project.Style.BackgroundImages);
        Assert.Equal([items[2], items[1]], Vm.BackgroundImageItems);
        Assert.True(Vm.Document.IsDirty);
    }

    [Fact]
    public void Clearing_all_images_empties_the_list()
    {
        Assert.False(Vm.ClearBackgroundImagesCommand.CanExecute(null));
        Dialogs.ImagesPicks.Enqueue(CreateImages(3));
        Vm.AddBackgroundImagesCommand.Execute(null);
        Assert.True(Vm.ClearBackgroundImagesCommand.CanExecute(null));

        Vm.ClearBackgroundImagesCommand.Execute(null);

        Assert.Empty(Vm.BackgroundImageItems);
        Assert.Empty(Vm.Document.Project.Style.BackgroundImages);
        Assert.Equal(Strings.BackgroundImagesNone, Vm.BackgroundImagesSummary);
        Assert.Equal(Strings.StatusBackgroundImagesCleared, Vm.StatusText);
        Assert.False(Vm.ClearBackgroundImagesCommand.CanExecute(null));
    }

    // ---- Video ----

    [Fact]
    public void Choosing_a_video_sets_the_mode_to_video_and_clearing_it_goes_back_to_default()
    {
        var video = Fixture.CreateFile("clip.mp4");
        Dialogs.BackgroundVideoPicks.Enqueue(video);

        Vm.ChooseBackgroundVideoCommand.Execute(null);

        Assert.Equal(BackgroundMode.Video, Vm.StyleBackgroundMode);
        Assert.Equal(video, Vm.Document.Project.Style.BackgroundVideo);
        Assert.Equal("clip.mp4", Vm.BackgroundVideoName);
        Assert.True(Vm.HasBackgroundVideo);
        Assert.True(Vm.Document.IsDirty);
        Assert.NotNull(Vm.PreviewBackgroundSource);
        Assert.Equal(string.Format(Strings.StatusBackgroundVideoSet, "clip.mp4"), Vm.StatusText);

        Vm.ClearBackgroundVideoCommand.Execute(null);

        Assert.Equal(BackgroundMode.Default, Vm.StyleBackgroundMode);
        Assert.Null(Vm.Document.Project.Style.BackgroundVideo);
        Assert.False(Vm.HasBackgroundVideo);
        Assert.Null(Vm.PreviewBackgroundSource);
        Assert.Equal(Strings.StatusBackgroundVideoCleared, Vm.StatusText);
    }

    [Fact]
    public void Cancelling_the_video_dialog_or_choosing_the_same_video_changes_nothing()
    {
        var video = Fixture.CreateFile("clip.mp4");
        Dialogs.BackgroundVideoPicks.Enqueue(null);
        Vm.ChooseBackgroundVideoCommand.Execute(null);
        Assert.False(Vm.HasBackgroundVideo);

        Dialogs.BackgroundVideoPicks.Enqueue(video);
        Vm.ChooseBackgroundVideoCommand.Execute(null);
        Saved();
        var requests = Factory.Requests.Count;
        Dialogs.BackgroundVideoPicks.Enqueue(video);
        Vm.ChooseBackgroundVideoCommand.Execute(null);

        Assert.Equal(requests, Factory.Requests.Count);
        Assert.False(Vm.Document.IsDirty);
        Assert.Equal([null, null, Path.GetDirectoryName(video)], Dialogs.BackgroundVideoPickCalls);
    }

    [Fact]
    public void The_preview_video_size_depends_only_on_the_quality_and_the_rate_is_capped_at_30()
    {
        Dialogs.BackgroundVideoPicks.Enqueue(Fixture.CreateFile("clip.mp4"));
        Vm.ChooseBackgroundVideoCommand.Execute(null);
        var first = Factory.Requests[^1];
        Assert.Equal((1280, 720, 30, false, @"C:\fake\ffmpeg.exe"), (first.Width, first.Height, first.FramesPerSecond, first.ExportMode, first.FfmpegPath));

        Vm.PreviewQuality = PreviewQuality.Half;
        Assert.Equal((640, 360, 30), (Factory.Requests[^1].Width, Factory.Requests[^1].Height, Factory.Requests[^1].FramesPerSecond));

        Vm.PreviewQuality = PreviewQuality.Quarter;
        Assert.Equal((320, 180), (Factory.Requests[^1].Width, Factory.Requests[^1].Height));

        Vm.PreviewFps = 15;
        Assert.Equal(15, Factory.Requests[^1].FramesPerSecond);

        Vm.PreviewFps = 60;
        Assert.Equal(30, Factory.Requests[^1].FramesPerSecond);
    }

    [Fact]
    public void Quality_and_rate_do_not_rebuild_anything_unless_the_background_is_a_video()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("fondo.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        var requests = Factory.Requests.Count;

        Vm.PreviewQuality = PreviewQuality.Half;
        Vm.PreviewFps = 24;

        Assert.Equal(requests, Factory.Requests.Count);
        Assert.Equal(0, Factory.Created[0].DisposeCount);
    }

    // ---- Fuentes: reconstrucción y liberación ----

    [Fact]
    public void Each_rebuild_disposes_the_previous_source_exactly_once()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("a.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        var first = Factory.Created[0];
        Assert.Equal(0, first.DisposeCount);

        Dialogs.ImagePicks.Enqueue(CreateImage("b.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        var second = Factory.Created[1];

        Assert.Equal(2, Factory.Created.Count);
        Assert.Equal(1, first.DisposeCount);
        Assert.Equal(0, second.DisposeCount);
        Assert.Same(second, Vm.PreviewBackgroundSource);

        Vm.StyleBackgroundMode = BackgroundMode.Default;
        Assert.Equal(1, second.DisposeCount);
        Assert.Equal(1, first.DisposeCount);
        Assert.Null(Vm.PreviewBackgroundSource);
    }

    [Fact]
    public void The_old_source_is_disposed_after_the_new_one_is_published()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("a.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        var first = Factory.Created[0];
        var disposedWhenPublished = -1;
        Vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Vm.PreviewBackgroundSource))
                disposedWhenPublished = first.DisposeCount;
        };

        Dialogs.ImagePicks.Enqueue(CreateImage("b.png"));
        Vm.ChooseBackgroundCommand.Execute(null);

        Assert.Equal(0, disposedWhenPublished);
        Assert.Equal(1, first.DisposeCount);
    }

    [Fact]
    public void Disposing_the_view_model_disposes_the_source()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("a.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        var source = Factory.Created[0];

        Vm.Dispose();

        Assert.Equal(1, source.DisposeCount);
    }

    [Fact]
    public async Task Opening_a_project_builds_one_source_and_disposes_the_previous_one()
    {
        Dialogs.ImagePicks.Enqueue(CreateImage("a.png"));
        Vm.ChooseBackgroundCommand.Execute(null);
        Saved();
        var previous = Factory.Created[0];
        var requests = Factory.Requests.Count;
        var other = CreateImage("c.png");

        await OpenAsync(project =>
        {
            project.Style.BackgroundMode = BackgroundMode.Slideshow;
            project.Style.BackgroundImages = [other];
        });

        Assert.Equal(1, previous.DisposeCount);
        Assert.Equal(requests + 1, Factory.Requests.Count);
        Assert.Equal(BackgroundMode.Slideshow, Vm.StyleBackgroundMode);
        Assert.Single(Vm.BackgroundImageItems);
        Assert.False(Vm.Document.IsDirty);
    }

    // ---- Avisos ----

    [Fact]
    public async Task Missing_slideshow_files_are_named_in_the_notice_and_the_status_bar_on_open()
    {
        var present = CreateImage("esta.png");
        var gone = Path.Combine(Fixture.Folder, "no-esta.png");

        await OpenAsync(project =>
        {
            project.Style.BackgroundMode = BackgroundMode.Slideshow;
            project.Style.BackgroundImages = [present, gone];
        });

        Assert.Equal(string.Format(Strings.BackgroundNoticeMissing, "no-esta.png"), Vm.BackgroundNotice);
        Assert.True(Vm.HasBackgroundNotice);
        Assert.Equal(string.Format(Strings.StatusBackgroundFilesMissing, "no-esta.png"), Vm.StatusText);
        Assert.Equal([false, true], Vm.BackgroundImageItems.Select(item => item.IsMissing));
        Assert.Equal([present, gone], Vm.Document.Project.Style.BackgroundImages);
        Assert.False(Vm.Document.IsDirty);
        Assert.Empty(Dialogs.Errors);
    }

    [Fact]
    public async Task A_missing_video_is_named_and_a_missing_ffmpeg_is_explained()
    {
        Fixture.FfmpegPath = null;
        var gone = Path.Combine(Fixture.Folder, "perdido.mp4");

        await OpenAsync(project =>
        {
            project.Style.BackgroundMode = BackgroundMode.Video;
            project.Style.BackgroundVideo = gone;
        });

        Assert.Equal(
            string.Format(Strings.BackgroundNoticeMissing, "perdido.mp4") + Environment.NewLine + Strings.BackgroundNoticeFfmpeg,
            Vm.BackgroundNotice);
        Assert.Equal(string.Format(Strings.StatusBackgroundFilesMissing, "perdido.mp4"), Vm.StatusText);
        Assert.Null(Vm.PreviewBackgroundSource);
        Assert.True(Vm.HasBackgroundVideo);
    }

    [Fact]
    public void A_video_without_ffmpeg_only_says_so_and_draws_the_default_background()
    {
        Fixture.FfmpegPath = null;
        Dialogs.BackgroundVideoPicks.Enqueue(Fixture.CreateFile("clip.mp4"));

        Vm.ChooseBackgroundVideoCommand.Execute(null);

        Assert.Equal(Strings.BackgroundNoticeFfmpeg, Vm.BackgroundNotice);
        Assert.Null(Vm.PreviewBackgroundSource);
        Assert.Null(Factory.Requests[^1].FfmpegPath);
    }

    [Fact]
    public void The_notice_clears_when_the_problem_is_fixed()
    {
        Dialogs.ImagesPicks.Enqueue([Path.Combine(Fixture.Folder, "fantasma.png")]);
        Vm.StyleBackgroundMode = BackgroundMode.Slideshow;
        Vm.AddBackgroundImagesCommand.Execute(null);
        Assert.NotEqual("", Vm.BackgroundNotice);

        Vm.ClearBackgroundImagesCommand.Execute(null);

        Assert.Equal("", Vm.BackgroundNotice);
    }

    [Fact]
    public void The_notice_only_covers_the_files_of_the_chosen_mode()
    {
        Dialogs.ImagesPicks.Enqueue([Path.Combine(Fixture.Folder, "fantasma.png")]);
        Vm.AddBackgroundImagesCommand.Execute(null);

        Assert.Equal("", Vm.BackgroundNotice);
    }

    // ---- Bloqueo, audio y archivo ----

    [Fact]
    public void The_background_commands_are_disabled_while_synchronising()
    {
        Dialogs.ImagesPicks.Enqueue(CreateImages(1));
        Vm.AddBackgroundImagesCommand.Execute(null);
        Dialogs.BackgroundVideoPicks.Enqueue(Fixture.CreateFile("clip.mp4"));
        Vm.ChooseBackgroundVideoCommand.Execute(null);
        var item = Vm.BackgroundImageItems[0];

        Vm.IsSyncing = true;

        Assert.False(Vm.AddBackgroundImagesCommand.CanExecute(null));
        Assert.False(Vm.RemoveBackgroundImageCommand.CanExecute(item));
        Assert.False(Vm.MoveBackgroundImageUpCommand.CanExecute(item));
        Assert.False(Vm.MoveBackgroundImageDownCommand.CanExecute(item));
        Assert.False(Vm.ClearBackgroundImagesCommand.CanExecute(null));
        Assert.False(Vm.ChooseBackgroundVideoCommand.CanExecute(null));
        Assert.False(Vm.ClearBackgroundVideoCommand.CanExecute(null));
        Assert.False(Vm.ChooseBackgroundCommand.CanExecute(null));
        Assert.False(Vm.ClearBackgroundCommand.CanExecute(null));
    }

    [Fact]
    public async Task The_audio_level_exists_once_the_song_has_a_waveform()
    {
        Assert.Null(Vm.PreviewAudioLevel);

        await OpenAsync();

        Assert.NotNull(Vm.PreviewAudioLevel);
        Assert.InRange(Vm.PreviewAudioLevel!(0), 0f, 1f);
    }

    [Fact]
    public async Task Every_background_option_survives_saving_and_reopening_without_marking_the_document()
    {
        var images = CreateImages(2);
        var video = Fixture.CreateFile("clip.mp4");
        Dialogs.ImagesPicks.Enqueue(images);
        Vm.AddBackgroundImagesCommand.Execute(null);
        Dialogs.BackgroundVideoPicks.Enqueue(video);
        Vm.ChooseBackgroundVideoCommand.Execute(null);
        Vm.StyleBackgroundMode = BackgroundMode.Slideshow;
        Vm.StyleSlideSeconds = 5;
        Vm.StyleSlideTransitionMs = 400;
        Vm.StyleBackgroundDim = 35;
        Vm.StyleBackgroundReactive = true;
        Vm.StyleReactiveStrength = 20;

        var project = await SaveAndReopenAsync();

        Assert.Equal(BackgroundMode.Slideshow, project.Style.BackgroundMode);
        Assert.Equal(images, project.Style.BackgroundImages);
        Assert.Equal(video, project.Style.BackgroundVideo);
        Assert.Equal(images, Vm.BackgroundImageItems.Select(item => item.Path));
        Assert.Equal((5d, 400, 35d, true, 20d), (Vm.StyleSlideSeconds, Vm.StyleSlideTransitionMs, Vm.StyleBackgroundDim, Vm.StyleBackgroundReactive, Vm.StyleReactiveStrength));
        Assert.Equal("clip.mp4", Vm.BackgroundVideoName);
        Assert.False(Vm.Document.IsDirty);
    }
}
