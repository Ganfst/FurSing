using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace FurSing.App.Tests;

/// <summary>
/// Los nombres de automatización y los <c>x:Name</c> de la ventana son el contrato con las pruebas de interfaz
/// y con el código: rediseñar la ventana no puede quitar ni repetir ninguno.
/// </summary>
public sealed class MainWindowNamesTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    // Los de la ventana antes de M8.
    private static readonly string[] AutomationIdsBeforeM8 =
    [
        "AlbumBox",
        "ArtistBox",
        "AudioFileName",
        "AudioMissingHint",
        "BackgroundName",
        "ChooseAudioButton",
        "ChooseBackgroundButton",
        "ClearBackgroundButton",
        "ClearSyncButton",
        "EditLyricsButton",
        "KaraokePreview",
        "LyricsLines",
        "MenuClearSync",
        "MenuClearSyncFrom",
        "MenuExit",
        "MenuExport",
        "MenuFile",
        "MenuNew",
        "MenuOpen",
        "MenuSave",
        "MenuSaveAs",
        "MenuStartSync",
        "MenuSync",
        "PlayPauseButton",
        "PlaybackTime",
        "RecentMenu",
        "StartSyncButton",
        "StatusSyncProgress",
        "StatusText",
        "StopSyncButton",
        "StyleAlignmentBox",
        "StyleFontBox",
        "StyleFontSizeBox",
        "StyleHighlightColor",
        "StyleLineSpacingBox",
        "StyleLinesBox",
        "StyleTextColor",
        "SyncHint",
        "Timeline",
        "TimelineHint",
        "TitleBox",
        "WelcomeNewButton",
        "WelcomeNoRecentsText",
        "WelcomeOpenButton",
        "WelcomePanel",
        "WelcomeRecentList",
        "ZoomInButton",
        "ZoomOutButton",
    ];

    private static readonly string[] NamesBeforeM8 =
    [
        "EditorContent",
        "LyricsItems",
        "LyricsScroll",
        "RecentMenu",
        "Timeline",
        "WelcomeNewButton",
        "WelcomeNoRecentsText",
        "WelcomeOpenButton",
        "WelcomePanel",
        "WelcomeRecentList",
    ];

    // M12 quitó la columna de pestañas (SidebarTabs, SongTab y StyleTab) y mudó LatencyBox y PhraseCapBox a
    // la ventana de Ajustes, que se comprueba aparte.
    private static readonly string[] SettingsWindowIds =
    [
        "AppIconChoices",
        "LatencyBox",
        "PhraseCapBox",
        "SettingsCloseButton",
        "SettingsSectionAppearance",
        "SettingsSectionHelp",
        "SettingsSectionList",
        "SettingsSectionSync",
        "SettingsSectionTranscription",
        "SettingsTranscriptionPage",
        "SettingsWindow",
        "ShowGuideButton",
        "SuggestionsToggle",
        "ThemeBox",
        "TranscriptionFolderButton",
        "TranscriptionFolderText",
        "TranscriptionModelList",
        "TranscriptionRuntimeState",
    ];

    // Los que añade M12 a la ventana principal.
    private static readonly string[] M12Ids =
    [
        "BottomBlock",
        "ExportSummaryCard",
        "GuidePrimaryButton",
        "GuideStepCaption",
        "LyricsHeader",
        "MenuSettings",
        "ModulePanel",
        "ModuleRail",
        "ModuleTitle",
        "NavExport",
        "NavLyrics",
        "NavScene",
        "NavSong",
        "NavStyle",
        "NavSync",
        "PreviewHeader",
        "ScenePageBackground",
        "ScenePageTitle",
        "ScenePageTransitions",
        "ScenePages",
        "SettingsButton",
        "SignatureBar",
        "StylePageColor",
        "StylePageEffects",
        "StylePagePosition",
        "StylePageText",
        "StylePages",
        "SyncSummaryCard",
        "ImportSubtitlesButton",
        "TranscribePrecisionBox",
        "TranscribeSongButton",
        "TranscribeFolderButton",
        // Los controles de las opciones del motor de dibujo, que añade el último ingeniero de M12.
        "PageInBox",
        "PageOutBox",
        "SelectedWordEffectBox",
        "SelectedWordStrip",
        "StyleBoldToggle",
        "StyleItalicToggle",
        "StyleLetterSpacingBox",
        "StyleOutlineColor",
        "StyleOutlineOpacityBox",
        "StyleOutlineWidthBox",
        "StyleShadowBlurBox",
        "StyleShadowColor",
        "StyleShadowOffsetBox",
        "StyleShadowOpacityBox",
        "StyleUpperToggle",
        "StyleVerticalMarginBox",
        "StyleVerticalPositionBox",
        "StyleWordSpacingBox",
        "TitleCardAlbumToggle",
        "TitleCardArtistToggle",
        "TitleCardDurationBox",
        "TitleCardEnabledToggle",
        "TransitionMsBox",
        "WordEffectBox",
    ];

    // La tarjeta «Transcribir audio» y la barra de estado (M15); TranscribePrecisionBox, TranscribeSongButton y
    // TranscribeFolderButton ya estaban en M12Ids.
    private static readonly string[] M15Ids =
    [
        "StatusTranscription",
        "TranscribeApplyButton",
        "TranscribeBatchCancelButton",
        "TranscribeBatchList",
        "TranscribeBatchOpenButton",
        "TranscribeBatchSummary",
        "TranscribeCancelButton",
        "TranscribeDiscardButton",
        "TranscribeLanguageBox",
        "TranscribeProgress",
        "TranscribeStatus",
    ];

    private static readonly string[] M15Names =
    [
        "TranscribeApplyButton",
        "TranscribeBatchCancelButton",
        "TranscribeBatchList",
        "TranscribeBatchOpenButton",
        "TranscribeBatchSummary",
        "TranscribeCancelButton",
        "TranscribeDiscardButton",
        "TranscribeFolderButton",
        "TranscribeLanguageBox",
        "TranscribePendingText",
        "TranscribePrecisionBox",
        "TranscribeProgress",
        "TranscribeSongButton",
        "TranscribeStatus",
    ];

    // Las opciones de la vista previa y del fondo (M13); ImportSubtitlesButton ya estaba en M12Ids.
    private static readonly string[] M13Ids =
    [
        "AddBackgroundImagesButton",
        "BackgroundDimBox",
        "BackgroundDimSlider",
        "BackgroundImageDownButton",
        "BackgroundImageList",
        "BackgroundImageMissingMark",
        "BackgroundImageRemoveButton",
        "BackgroundImageUpButton",
        "BackgroundImagesSummary",
        "BackgroundModeBox",
        "BackgroundNotice",
        "BackgroundReactiveToggle",
        "BackgroundVideoName",
        "ChooseBackgroundVideoButton",
        "ClearBackgroundImagesButton",
        "ClearBackgroundVideoButton",
        "PreviewFpsBox",
        "PreviewQualityBox",
        "ReactiveStrengthBox",
        "ReactiveStrengthSlider",
        "SlideSecondsBox",
        "SlideSecondsSlider",
        "SlideTransitionBox",
        "SlideTransitionSlider",
    ];

    // Las páginas de Estilo y de Escena y sus filas: ahí añaden controles los que sigan.
    private static readonly string[] M12Names =
    [
        "BottomBlock",
        "ExportPage",
        "LyricsColumn",
        "LyricsPage",
        "RootGrid",
        "ScenePageHost",
        "ScenePages",
        "SceneBackgroundPage",
        "SceneBackgroundRows",
        "SceneCoverPage",
        "SceneCoverRows",
        "SceneTransitionsPage",
        "SceneTransitionsRows",
        "SelectedWordStripHost",
        "SignatureBar",
        "SignatureFill",
        "SongPage",
        "StyleColorPage",
        "StyleEffectsPage",
        "StyleEffectsRows",
        "StylePageHost",
        "StylePages",
        "StylePositionPage",
        "StylePositionRows",
        "StyleTextPage",
        "SyncPage",
        "TimelineHeaderRow",
    ];

    // Los que añade M8.
    private static readonly string[] NewIds =
    [
        "ExportButton",
        "GuideBar",
        "GuideCloseButton",
        "GuideHint",
        "GuideOverlay",
        "LyricsEmptyState",
        "MenuHelp",
        "MenuShowGuide",
        "MenuToggleHints",
        "SongDataExpander",
        "WelcomeGuideSteps",
        "WelcomeStartButton",
    ];

    private static XDocument LoadWindow([CallerFilePath] string testFile = "")
    {
        var path = Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(testFile)!, "..", "..", "src", "FurSing.App", "MainWindow.xaml"));
        return XDocument.Load(path);
    }

    private static List<string> AutomationIds(XDocument window) =>
    [
        .. window.Descendants().Attributes()
            .Where(attribute => attribute.Name.LocalName == "AutomationProperties.AutomationId")
            .Select(attribute => attribute.Value),
    ];

    private static List<string> XNames(XDocument window) =>
    [
        .. window.Descendants().Attributes(Xaml + "Name").Select(attribute => attribute.Value),
    ];

    [Fact]
    public void Every_automation_id_before_M8_is_present_exactly_once()
    {
        var found = AutomationIds(LoadWindow());

        foreach (var id in AutomationIdsBeforeM8)
            Assert.True(found.Count(value => value == id) == 1, $"AutomationId '{id}' debe aparecer una vez.");
    }

    [Fact]
    public void Every_automation_id_added_by_M8_is_present_exactly_once()
    {
        var found = AutomationIds(LoadWindow());

        foreach (var id in NewIds)
            Assert.True(found.Count(value => value == id) == 1, $"AutomationId '{id}' debe aparecer una vez.");
    }

    [Fact]
    public void Every_automation_id_added_by_M12_is_present_exactly_once()
    {
        var found = AutomationIds(LoadWindow());

        foreach (var id in M12Ids)
            Assert.True(found.Count(value => value == id) == 1, $"AutomationId '{id}' debe aparecer una vez.");
    }

    [Fact]
    public void Every_automation_id_added_by_M13_is_present_exactly_once()
    {
        var found = AutomationIds(LoadWindow());

        foreach (var id in M13Ids)
            Assert.True(found.Count(value => value == id) == 1, $"AutomationId '{id}' debe aparecer una vez.");
    }

    [Fact]
    public void Every_automation_id_added_by_M15_is_present_exactly_once()
    {
        var found = AutomationIds(LoadWindow());

        foreach (var id in M15Ids)
            Assert.True(found.Count(value => value == id) == 1, $"AutomationId '{id}' debe aparecer una vez.");
    }

    [Fact]
    public void Every_x_name_added_by_M15_is_present_exactly_once()
    {
        var found = XNames(LoadWindow());

        foreach (var name in M15Names)
            Assert.True(found.Count(value => value == name) == 1, $"x:Name '{name}' debe aparecer una vez.");
    }

    [Fact]
    public void Every_x_name_added_by_M12_is_present_exactly_once()
    {
        var found = XNames(LoadWindow());

        foreach (var name in M12Names)
            Assert.True(found.Count(value => value == name) == 1, $"x:Name '{name}' debe aparecer una vez.");
    }

    [Fact]
    public void The_tabbed_column_is_gone_and_the_sync_settings_are_not_in_the_main_window()
    {
        var found = AutomationIds(LoadWindow());

        foreach (var id in new[] { "SidebarTabs", "SongTab", "StyleTab", "LatencyBox", "PhraseCapBox" })
            Assert.DoesNotContain(id, found);
    }

    [Fact]
    public void The_settings_window_holds_its_controls_once_each()
    {
        var path = Path.GetFullPath(Path.Combine(
            Path.GetDirectoryName(CallerFile())!, "..", "..", "src", "FurSing.App", "Views", "SettingsWindow.xaml"));
        Assert.True(File.Exists(path), "Falta Views/SettingsWindow.xaml.");

        var found = AutomationIds(XDocument.Load(path));
        foreach (var id in SettingsWindowIds)
            Assert.True(found.Count(value => value == id) == 1, $"AutomationId '{id}' debe aparecer una vez.");
    }

    private static string CallerFile([CallerFilePath] string testFile = "") => testFile;

    [Fact]
    public void Every_x_name_before_M8_is_present_exactly_once()
    {
        var found = XNames(LoadWindow());

        foreach (var name in NamesBeforeM8)
            Assert.True(found.Count(value => value == name) == 1, $"x:Name '{name}' debe aparecer una vez.");
    }

    [Fact]
    public void The_window_has_no_repeated_automation_id_or_name()
    {
        var window = LoadWindow();

        Assert.Equal(AutomationIds(window).Distinct().Count(), AutomationIds(window).Count);
        Assert.Equal(XNames(window).Distinct().Count(), XNames(window).Count);
    }
}
