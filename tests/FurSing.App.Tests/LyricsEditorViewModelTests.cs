using FurSing.App.Resources;
using FurSing.App.ViewModels;
using FurSing.Core.Languages;

namespace FurSing.App.Tests;

public sealed class LyricsEditorViewModelTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "FurSing.App.Tests", Guid.NewGuid().ToString("N"));

    private int _detectCalls;

    public LyricsEditorViewModelTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Una carpeta temporal que no se puede borrar no debe tumbar el test.
        }
    }

    private static LanguageDetection Detected(params (string Code, double Share)[] shares) =>
        new(shares.Length > 1 ? LanguageDetectionKind.Mixed : LanguageDetectionKind.Single,
            [.. shares.Select(s => new LanguageShare(s.Code, s.Share))], 0.9);

    private static LanguageDetection Possible(string code) =>
        new(LanguageDetectionKind.Single, [new LanguageShare(code, 1)], 0.2);

    private LyricsEditorViewModel Create(
        string text, string[] codes, bool auto, LanguageDetection? result = null)
    {
        return new LyricsEditorViewModel(text, codes, auto, _ =>
        {
            _detectCalls++;
            return result ?? LanguageDetection.Empty;
        });
    }

    // ---- Construcción y selector ----

    [Fact]
    public void It_opens_with_the_main_language_and_the_extras_of_the_project()
    {
        var vm = Create("", ["en", "es"], auto: false);

        Assert.Equal("en", vm.SelectedLanguage.Code);
        Assert.Equal(["es"], vm.ExtraLanguages.Select(option => option.Code));
        Assert.Equal(["en", "es"], vm.SelectedCodes);
    }

    [Fact]
    public void Invalid_codes_become_spanish()
    {
        Assert.Equal(["es"], Create("", [], auto: false).SelectedCodes);
        Assert.Equal(["es"], new LyricsEditorViewModel("", null!, false).SelectedCodes);
    }

    [Fact]
    public void A_code_outside_the_catalog_is_kept_as_an_option_with_its_own_name()
    {
        var vm = Create("", ["xx"], auto: false);

        Assert.Equal("Otro idioma (XX)", vm.SelectedLanguage.Name);
        Assert.Contains(vm.SelectedLanguage, vm.Languages);
        Assert.Equal(["xx"], vm.SelectedCodes);
        Assert.DoesNotContain(vm.AvailableExtraLanguages, option => option.Code == "xx");
    }

    [Fact]
    public void The_options_follow_the_order_of_the_catalog()
    {
        var vm = Create("", ["es"], auto: false);

        Assert.Equal(LanguageCatalog.Codes, vm.Languages.Select(option => option.Code));
        Assert.Equal("Español", vm.Languages[0].Name);
    }

    [Fact]
    public void Adding_extras_takes_them_out_of_the_candidates_and_stops_at_three_languages()
    {
        var vm = Create("", ["es"], auto: false);

        vm.AddLanguageCommand.Execute("en");
        Assert.DoesNotContain(vm.AvailableExtraLanguages, option => option.Code is "es" or "en");
        Assert.True(vm.CanAddLanguage);

        vm.AddLanguageCommand.Execute("fr");
        Assert.False(vm.CanAddLanguage);
        Assert.False(vm.AddLanguageCommand.CanExecute("de"));

        vm.AddLanguageCommand.Execute("de");
        Assert.Equal(["es", "en", "fr"], vm.SelectedCodes);
    }

    [Fact]
    public void A_language_already_chosen_is_not_added_twice()
    {
        var vm = Create("", ["es"], auto: false);

        vm.AddLanguageCommand.Execute("es");
        vm.AddLanguageCommand.Execute("en");
        vm.AddLanguageCommand.Execute("en");

        Assert.Equal(["es", "en"], vm.SelectedCodes);
    }

    [Fact]
    public void Choosing_an_extra_as_main_removes_it_from_the_extras_and_the_old_main_does_not_move_there()
    {
        var vm = Create("", ["es", "en"], auto: false);

        vm.SelectedLanguage = vm.Languages.First(option => option.Code == "en");

        Assert.Empty(vm.ExtraLanguages);
        Assert.Equal(["en"], vm.SelectedCodes);
    }

    [Fact]
    public void Removing_an_extra_leaves_the_rest_and_the_main_cannot_be_removed()
    {
        var vm = Create("", ["es", "en", "fr"], auto: false);

        vm.RemoveExtraLanguageCommand.Execute("en");
        vm.RemoveExtraLanguageCommand.Execute("es");

        Assert.Equal(["es", "fr"], vm.SelectedCodes);
        Assert.True(vm.CanAddLanguage);
    }

    [Fact]
    public void The_result_is_main_first_then_the_extras()
    {
        var vm = Create("", ["es"], auto: false);
        vm.AddLanguageCommand.Execute("ja");
        vm.AddLanguageCommand.Execute("en");
        vm.SelectedLanguage = vm.Languages.First(option => option.Code == "de");

        Assert.Equal(["de", "ja", "en"], vm.SelectedCodes);
    }

    [Fact]
    public void Selection_changes_raise_the_dependent_properties()
    {
        var vm = Create("", ["es"], auto: false);
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        vm.AddLanguageCommand.Execute("en");

        Assert.Contains(nameof(LyricsEditorViewModel.AvailableExtraLanguages), raised);
        Assert.Contains(nameof(LyricsEditorViewModel.CanAddLanguage), raised);
    }

    // ---- Detección ----

    [Fact]
    public void Typing_only_marks_the_detection_as_pending()
    {
        var vm = Create("", ["es"], auto: true, Detected(("en", 1)));
        Assert.False(vm.IsDetectionPending);

        vm.Text = "hello there my friend";

        Assert.True(vm.IsDetectionPending);
        Assert.Equal(0, _detectCalls);
        Assert.False(vm.LanguageTouched);
    }

    [Fact]
    public void The_constructor_detects_once_when_there_is_text_and_never_when_blank()
    {
        Create("   ", ["es"], auto: true);
        Assert.Equal(0, _detectCalls);

        var vm = Create("hello there my friend", ["es"], auto: true, Detected(("en", 1)));
        Assert.Equal(1, _detectCalls);
        Assert.False(vm.IsDetectionPending);
    }

    [Fact]
    public void A_detected_result_is_applied_when_the_user_has_not_touched_the_selector()
    {
        var vm = Create("texto", ["es"], auto: true, Detected(("ja", 0.8), ("en", 0.2)));

        Assert.Equal(["ja", "en"], vm.SelectedCodes);
        Assert.Equal(string.Format(Strings.LanguageAutoDetected, "Japonés e Inglés"), vm.LanguageStatus);
        Assert.True(vm.HasLanguageStatus);
        Assert.False(vm.HasSuggestion);
        Assert.False(vm.LanguageTouched);
    }

    [Fact]
    public void A_second_detection_replaces_the_applied_languages()
    {
        var result = Detected(("en", 1));
        var vm = new LyricsEditorViewModel("hello there my friend", ["es"], true, _ => result);
        Assert.Equal(["en"], vm.SelectedCodes);

        result = Detected(("fr", 1));
        vm.Text = "bonjour mes amis";
        vm.DetectLanguage();

        Assert.Equal(["fr"], vm.SelectedCodes);
    }

    [Fact]
    public void A_detected_result_after_the_user_touched_the_selector_is_only_suggested()
    {
        var result = Detected(("en", 1));
        var vm = new LyricsEditorViewModel("hello there my friend", ["es"], true, _ => result);
        vm.AddLanguageCommand.Execute("fr");
        Assert.True(vm.LanguageTouched);
        Assert.Equal("", vm.LanguageStatus);

        result = Detected(("de", 1));
        vm.DetectLanguage();

        Assert.Equal(["en", "fr"], vm.SelectedCodes);
        Assert.True(vm.HasSuggestion);
        Assert.Equal(["de"], vm.SuggestedCodes);
    }

    [Fact]
    public void Editing_lyrics_that_already_have_languages_only_suggests()
    {
        var vm = Create("hello there my friend", ["es"], auto: false, Detected(("en", 1)));

        Assert.Equal(["es"], vm.SelectedCodes);
        Assert.True(vm.HasSuggestion);
        Assert.Equal(["en"], vm.SuggestedCodes);
        Assert.Equal(string.Format(Strings.LanguageSuggestionText, "Inglés"), vm.SuggestionText);
    }

    [Fact]
    public void A_possible_result_is_suggested_with_the_little_text_wording_even_if_untouched()
    {
        var vm = Create("hello", ["es"], auto: true, Possible("en"));

        Assert.Equal(["es"], vm.SelectedCodes);
        Assert.True(vm.HasSuggestion);
        Assert.Equal(string.Format(Strings.LanguageSuggestionPossible, "Inglés"), vm.SuggestionText);
    }

    [Fact]
    public void No_suggestion_when_every_detected_language_is_already_selected()
    {
        var vm = Create("hola amigos", ["es", "en"], auto: false, Detected(("es", 0.9), ("en", 0.1)));

        Assert.False(vm.HasSuggestion);
        Assert.Equal("", vm.LanguageStatus);
    }

    [Fact]
    public void Choosing_the_suggested_language_by_hand_hides_the_suggestion()
    {
        var vm = Create("hello there my friend", ["es"], auto: false, Detected(("en", 1)));
        Assert.True(vm.HasSuggestion);

        vm.AddLanguageCommand.Execute("en");

        Assert.False(vm.HasSuggestion);
        Assert.Empty(vm.SuggestedCodes);
        Assert.False(vm.UseSuggestionCommand.CanExecute(null));
    }

    [Fact]
    public void Choosing_the_suggested_language_as_main_hides_the_suggestion()
    {
        var vm = Create("hello there my friend", ["es"], auto: false, Detected(("en", 1)));

        vm.SelectedLanguage = vm.Languages.First(option => option.Code == "en");

        Assert.False(vm.HasSuggestion);
    }

    [Fact]
    public void Using_the_suggestion_selects_it_touches_the_selector_and_hides_the_suggestion()
    {
        var vm = Create("hello there my friend", ["es"], auto: false, Detected(("en", 0.7), ("fr", 0.3)));
        Assert.True(vm.UseSuggestionCommand.CanExecute(null));

        vm.UseSuggestionCommand.Execute(null);

        Assert.Equal(["en", "fr"], vm.SelectedCodes);
        Assert.True(vm.LanguageTouched);
        Assert.False(vm.HasSuggestion);
        Assert.Empty(vm.SuggestedCodes);
        Assert.False(vm.UseSuggestionCommand.CanExecute(null));
    }

    [Fact]
    public void An_unsure_detection_with_letters_says_so_and_leaves_the_selection()
    {
        var vm = Create("zzz qqq", ["fr"], auto: true);

        Assert.Equal(["fr"], vm.SelectedCodes);
        Assert.Equal(Strings.LanguageNotConfident, vm.LanguageStatus);
        Assert.False(vm.HasSuggestion);
    }

    [Fact]
    public void An_unsure_detection_without_letters_says_nothing()
    {
        var vm = Create("", ["fr"], auto: true);
        vm.Text = "123 456 !!!";
        vm.DetectLanguage();

        Assert.Equal("", vm.LanguageStatus);
        Assert.False(vm.HasLanguageStatus);
    }

    [Fact]
    public void Detect_clears_the_pending_flag_and_a_new_unsure_result_clears_the_old_suggestion()
    {
        var result = Detected(("en", 1));
        var vm = new LyricsEditorViewModel("hello there", ["es"], false, _ => result);
        Assert.True(vm.HasSuggestion);

        result = LanguageDetection.Empty;
        vm.Text = "hello there friend";
        Assert.True(vm.IsDetectionPending);
        vm.DetectLanguage();

        Assert.False(vm.IsDetectionPending);
        Assert.False(vm.HasSuggestion);
    }

    [Fact]
    public void Commit_detects_only_when_a_detection_is_pending()
    {
        var vm = Create("", ["es"], auto: true, Detected(("en", 1)));

        vm.Commit();
        Assert.Equal(0, _detectCalls);

        vm.Text = "hello there my friend";
        vm.Commit();

        Assert.Equal(1, _detectCalls);
        Assert.Equal(["en"], vm.SelectedCodes);
        Assert.False(vm.IsDetectionPending);
    }

    [Fact]
    public void Only_the_first_twenty_thousand_characters_reach_the_detector()
    {
        var seen = -1;
        var vm = new LyricsEditorViewModel("", ["es"], true, text =>
        {
            seen = text.Length;
            return LanguageDetection.Empty;
        });

        vm.Text = new string('a', 25_000);
        vm.DetectLanguage();

        Assert.Equal(20_000, seen);
    }

    [Fact]
    public void Loading_a_file_replaces_the_text_and_detects_once()
    {
        var vm = Create("", ["es"], auto: true, Detected(("en", 1)));
        var path = Path.Combine(_folder, "letra.txt");
        File.WriteAllText(path, "hello there my friend");

        Assert.Null(vm.LoadFile(path));

        Assert.Equal("hello there my friend", vm.Text);
        Assert.Equal(1, _detectCalls);
        Assert.Equal(["en"], vm.SelectedCodes);
        Assert.False(vm.IsDetectionPending);
    }

    [Fact]
    public void A_file_that_is_not_lyrics_returns_the_error_and_does_not_detect()
    {
        var vm = Create("", ["es"], auto: true, Detected(("en", 1)));
        var path = Path.Combine(_folder, "foto.png");
        File.WriteAllText(path, "x");

        Assert.Equal(string.Format(Strings.LyricsFileExpected, "foto.png"), vm.LoadFile(path));
        Assert.Equal(0, _detectCalls);
    }

    [Fact]
    public void The_real_detector_is_used_by_default()
    {
        var vm = new LyricsEditorViewModel(
            "Caminando por la calle con mi corazón\nNo me dejes solo en esta ciudad\nQuiero volver a verte esta noche",
            ["en"], detectAutomatically: true);

        Assert.Equal("es", vm.SelectedLanguage.Code);
    }

    // ---- Avisos ----

    [Theory]
    [InlineData("ar", true)]
    [InlineData("he", true)]
    [InlineData("hi", false)]
    [InlineData("th", false)]
    public void Scripts_the_video_does_not_shape_show_their_notice(string code, bool rightToLeft)
    {
        var vm = Create("", ["es"], auto: false);
        Assert.False(vm.ShowScriptNotice);

        vm.AddLanguageCommand.Execute(code);

        Assert.True(vm.ShowScriptNotice);
        Assert.Equal(rightToLeft ? Strings.ScriptNoticeRtl : Strings.ScriptNoticeComplex, vm.ScriptNoticeText);
    }

    [Fact]
    public void The_right_to_left_notice_wins_over_the_complex_one()
    {
        var vm = Create("", ["hi", "ar"], auto: false);

        Assert.Equal(Strings.ScriptNoticeRtl, vm.ScriptNoticeText);
    }

    [Fact]
    public void The_segmentation_hint_needs_a_language_without_spaces_and_single_token_lines()
    {
        const string joined = "私は学生です\n君の名前を呼ぶ\n夜空の星に願いを";
        Assert.True(Create(joined, ["ja"], auto: false).ShowSegmentationHint);
        Assert.False(Create(joined, ["es"], auto: false).ShowSegmentationHint);
        Assert.False(Create("私は 学生 です\n君の 名前を 呼ぶ", ["ja"], auto: false).ShowSegmentationHint);
    }

    [Fact]
    public void The_segmentation_hint_follows_the_text_and_the_selection()
    {
        var vm = Create("", ["es"], auto: false);
        Assert.False(vm.ShowSegmentationHint);

        vm.Text = "私は学生です\n夜空の星に願いを";
        Assert.False(vm.ShowSegmentationHint);

        vm.AddLanguageCommand.Execute("ja");
        Assert.True(vm.ShowSegmentationHint);

        vm.Text = "私は 学生 です\n夜空の 星に 願いを";
        Assert.False(vm.ShowSegmentationHint);
    }

    [Fact]
    public void Half_of_the_lines_is_enough_for_the_segmentation_hint()
    {
        Assert.True(Create("私は学生です\nあ い う", ["ja"], auto: false).ShowSegmentationHint);
        Assert.False(Create("私は学生です\nあ い う\nえ お か", ["ja"], auto: false).ShowSegmentationHint);
    }
}
