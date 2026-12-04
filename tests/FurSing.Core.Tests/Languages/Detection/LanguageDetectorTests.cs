using FurSing.Core.Languages;

namespace FurSing.Core.Tests.Languages.Detection;

public class LanguageDetectorTests
{
    private static readonly string[] SpanishVerse =
    [
        "Caminando por la calle sin rumbo",
        "Con el corazón en la mano",
        "Todos me miran y no dicen nada",
        "Las luces de la ciudad me hablan de ti",
        "Cada esquina guarda un beso",
        "Nunca te dije lo que sentía",
        "Esta noche quiero estar contigo",
        "Siempre estás en mi mente",
        "Ojalá pudieras verme ahora",
        "Y si el mundo se acaba mañana",
    ];

    private static readonly string[] PortugueseVerse =
    [
        "Eu não tenho medo de nada",
        "Você é a minha saudade",
        "Hoje o coração está pesado",
    ];

    private static string[] Codes(LanguageDetection d) => d.Languages.Select(l => l.Code).ToArray();

    private static void AssertSame(LanguageDetection a, LanguageDetection b)
    {
        Assert.Equal(a.Kind, b.Kind);
        Assert.Equal(a.Confidence, b.Confidence);
        Assert.Equal(a.Languages, b.Languages);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n \t \r\n")]
    [InlineData("1234 5678\n9.")]
    [InlineData("😀🎵 ♪♪ ¡!? ...")]
    public void Null_Empty_Whitespace_Digits_Emoji_ReturnEmpty(string? text)
    {
        var d = LanguageDetector.Detect(text);

        Assert.Equal(LanguageDetectionKind.Unknown, d.Kind);
        Assert.Empty(d.Languages);
        Assert.Equal(0, d.Confidence);
    }

    [Fact]
    public void OnlySectionTags_ReturnEmpty()
    {
        var d = LanguageDetector.Detect("[Coro]\n(x2)\n[Verso 1]\n(x4)");

        Assert.Equal(LanguageDetectionKind.Unknown, d.Kind);
    }

    [Fact]
    public void NeverThrows_OnLoneSurrogates_ControlChars_VeryLongInput()
    {
        var weird = new[] { "\uD800", "\uDC00x", "a\uD83Db", "\0\u0001\u0002", "​﻿", new string('\'', 50) };
        foreach (var w in weird) LanguageDetector.Detect(w);

        var longText = string.Concat(Enumerable.Repeat("Hola mundo cruel ", 60_000));
        var manyLines = string.Join('\n', Enumerable.Range(0, 20_000).Select(i => $"Línea número {i} del corazón"));

        Assert.NotNull(LanguageDetector.Detect(longText));
        Assert.NotNull(LanguageDetector.Detect(manyLines));
        Assert.NotNull(LanguageDetector.Detect((IEnumerable<string?>)[null, "", null]));
    }

    [Fact]
    public void SingleLatinSong_OfFourOrMoreLines_IsSingleAndDetected()
    {
        var d = LanguageDetector.Detect(SpanishVerse.Take(5));

        Assert.Equal(LanguageDetectionKind.Single, d.Kind);
        Assert.Equal("es", d.PrimaryCode);
        Assert.True(d.Confidence >= LanguageDetector.DetectedConfidence);
        Assert.Equal(LanguageSuggestion.Detected, LanguageDetector.Suggest(d));
    }

    [Fact]
    public void RepeatedLine_DoesNotChangeShares()
    {
        string[] mixed = [.. SpanishVerse, "I just wanna see your light", "Don't let me go, don't let me go"];
        string[] repeated = [.. mixed, mixed[10], mixed[10], mixed[10], mixed[0], mixed[0]];

        AssertSame(LanguageDetector.Detect(mixed), LanguageDetector.Detect(repeated));
    }

    [Fact]
    public void RepeatedChorusInOtherLanguage_IsKept()
    {
        string[] song =
        [
            "Ночь укрыла город тишиной",
            "Hold me close, don't let me fall",
            "Только ветер шепчет твоё имя",
            "Hold me close, don't let me fall",
            "Мы идём по тёмной улице домой",
            "Hold me close, don't let me fall",
            "Hold me close, don't let me fall",
        ];

        var d = LanguageDetector.Detect(song);

        Assert.Equal(LanguageDetectionKind.Mixed, d.Kind);
        Assert.Equal(["ru", "en"], Codes(d));
    }

    [Fact]
    public void StrayLineInOtherLanguage_IsNotAMix()
    {
        var d = LanguageDetector.Detect(SpanishVerse.Append("I love you so much baby"));

        Assert.Equal(LanguageDetectionKind.Single, d.Kind);
        Assert.Equal(["es"], Codes(d));
    }

    [Fact]
    public void SectionTagsEmptyLinesAndNumbers_DoNotChangeResult()
    {
        string[] noisy = ["[Verso 1]", "", .. SpanishVerse.Take(5), "(x2)", "1.", "♪♪", "   ", "[Coro]"];

        AssertSame(LanguageDetector.Detect(SpanishVerse.Take(5)), LanguageDetector.Detect(noisy));
    }

    [Theory]
    [InlineData("Oh oh oh")]
    [InlineData("La la la")]
    [InlineData("Yeah yeah")]
    [InlineData("Ay, ay, ay")]
    public void InterjectionsOnly_AreUnknown(string text)
    {
        Assert.Equal(LanguageDetectionKind.Unknown, LanguageDetector.Detect(text).Kind);
    }

    [Fact]
    public void InterjectionsNextToARealLine_DoNotChangeTheSongResult()
    {
        var plain = LanguageDetector.Detect(SpanishVerse);
        var noisy = LanguageDetector.Detect(SpanishVerse.Append("Ay, ay, ay"));

        AssertSame(plain, noisy);
    }

    [Fact]
    public void Apostrophes_StraightAndCurly_BehaveTheSame()
    {
        var straight = LanguageDetector.Detect("Don't you cry tonight, I'll hold you now");
        var curly = LanguageDetector.Detect("Don’t you cry tonight, I’ll hold you now");

        Assert.Equal("en", straight.PrimaryCode);
        AssertSame(straight, curly);
    }

    [Fact]
    public void Apostrophes_Elisions_AreReadAsTheirLanguage()
    {
        Assert.Equal("fr", LanguageDetector.Detect("J'aime l'amour qui nous attend dans la nuit").PrimaryCode);
        Assert.Equal("it", LanguageDetector.Detect("La pace dell'anima è nel mio cuore stanotte").PrimaryCode);
        AssertSame(
            LanguageDetector.Detect("La pace dell'anima è nel mio cuore stanotte"),
            LanguageDetector.Detect("La pace dell’anima è nel mio cuore stanotte"));
    }

    [Fact]
    public void SpanishPunctuation_MakesAWeakWordSpanish()
    {
        Assert.Equal("es", LanguageDetector.Detect("¿Dónde estás?").PrimaryCode);
    }

    [Fact]
    public void Han_WithoutKana_IsZh()
    {
        Assert.Equal("zh", LanguageDetector.Detect("我爱你\n你是我的心").PrimaryCode);
        Assert.Equal("zh", LanguageDetector.Detect("海空山川").PrimaryCode);
    }

    [Fact]
    public void Han_NextToKana_IsJa()
    {
        var d = LanguageDetector.Detect("桜の花びらが舞う\n海空山川\n夜空の星に願いを");

        Assert.Equal(["ja"], Codes(d));
    }

    [Fact]
    public void Hangul_IsKo()
    {
        Assert.Equal("ko", LanguageDetector.Detect("별빛 아래 우리 둘이서").PrimaryCode);
    }

    [Fact]
    public void Cyrillic_YiIsUk_And_YeryIsRu()
    {
        Assert.Equal("uk", LanguageDetector.Detect("Ми йдемо крізь ніч, і серце співає").PrimaryCode);
        Assert.Equal("ru", LanguageDetector.Detect("Это моё сердце, оно поёт").PrimaryCode);
    }

    [Fact]
    public void Cyrillic_NoMarkers_FollowsSongOrDefaultsRu()
    {
        Assert.Equal("ru", LanguageDetector.Detect("Море").PrimaryCode);
        Assert.Equal("uk", LanguageDetector.Detect(["Ми йдемо крізь ніч, і серце співає", "Море"]).PrimaryCode);
    }

    [Fact]
    public void JapaneseWithEnglishHook_IsMixed_JaFirst()
    {
        string[] song =
        [
            "君の名前を呼ぶよ",
            "Take me higher, take me higher",
            "夜空の星に願いを",
            "Take me higher, take me higher",
            "遠い空の向こうへ行こう",
        ];

        var d = LanguageDetector.Detect(song);

        Assert.Equal(LanguageDetectionKind.Mixed, d.Kind);
        Assert.Equal(["ja", "en"], Codes(d));
    }

    [Fact]
    public void ArabicHebrewGreekThaiDevanagari_AreDetectedByScript()
    {
        Assert.Equal("ar", LanguageDetector.Detect("أحبك كثيرا يا قلبي").PrimaryCode);
        Assert.Equal("he", LanguageDetector.Detect("אני אוהב אותך מאוד").PrimaryCode);
        Assert.Equal("el", LanguageDetector.Detect("Σ' αγαπώ πολύ καρδιά μου").PrimaryCode);
        Assert.Equal("th", LanguageDetector.Detect("ฉันรักเธอมากเหลือเกิน").PrimaryCode);
        Assert.Equal("hi", LanguageDetector.Detect("मैं तुमसे बहुत प्यार करता हूँ").PrimaryCode);
    }

    [Fact]
    public void TiedLines_FollowSongContext()
    {
        const string tied = "Esqueci como é que se respira";

        var inSong = LanguageDetector.Detect([.. PortugueseVerse, tied]);
        var alone = LanguageDetector.Detect(tied);

        Assert.Equal(["pt"], Codes(inSong));
        Assert.True(alone.Confidence < LanguageDetector.PossibleConfidence);
        Assert.Equal("es", alone.PrimaryCode);
    }

    [Fact]
    public void SharesSumToOne_AreSortedDescending_AndKindMatchesTheCount()
    {
        string[] song =
        [
            .. SpanishVerse,
            "I just wanna see your light", "Don't let me go, don't let me go",
            "I just wanna see your light", "Don't let me go, don't let me go",
        ];

        var d = LanguageDetector.Detect(song);

        Assert.Equal(1.0, d.Languages.Sum(l => l.Share), 1e-9);
        Assert.Equal(d.Languages.OrderByDescending(l => l.Share), d.Languages);
        Assert.All(d.Languages, l => Assert.InRange(l.Share, 1e-9, 1.0));
        Assert.Equal(d.Languages.Count == 1 ? LanguageDetectionKind.Single : LanguageDetectionKind.Mixed, d.Kind);
    }

    [Fact]
    public void MaxThreeLanguages()
    {
        string[] four =
        [
            "Caminando por la calle sin rumbo con el corazón en la mano",
            "Walking down the street with nowhere to go tonight",
            "Je marche seul dans la pluie sans personne avec moi",
            "Ich laufe durch die Nacht ohne Ziel und ohne dich",
        ];

        var d = LanguageDetector.Detect([.. four, .. four]);

        Assert.Equal(3, d.Languages.Count);
        Assert.Equal(LanguageDetectionKind.Mixed, d.Kind);
    }

    [Fact]
    public void Confidence_StaysBetweenZeroAndOne_AndThreeWordsNeverExceedThreeEighths()
    {
        foreach (var text in new[] { "Te quiero mucho", "Hola", string.Join('\n', SpanishVerse), "我爱你", "Oh oh" })
            Assert.InRange(LanguageDetector.Detect(text).Confidence, 0.0, 1.0);

        Assert.True(LanguageDetector.Detect("Te quiero mucho").Confidence <= 3.0 / 8.0 + 1e-9);
    }

    [Fact]
    public void Determinism_SameInputSameResult()
    {
        var text = string.Join('\n', SpanishVerse.Append("Take me higher"));

        AssertSame(LanguageDetector.Detect(text), LanguageDetector.Detect(text));
    }

    [Fact]
    public void Detect_String_EqualsDetect_Lines()
    {
        var withCrLf = string.Join("\r\n", SpanishVerse);

        AssertSame(LanguageDetector.Detect(withCrLf), LanguageDetector.Detect(SpanishVerse));
        AssertSame(LanguageDetector.Detect(string.Join('\n', SpanishVerse)), LanguageDetector.Detect(SpanishVerse));
    }

    [Fact]
    public void UpperCaseAndAccentLessInput_BehaveLikeTheNormalText()
    {
        Assert.Equal("es", LanguageDetector.Detect("QUÉ HARÉ SIN TI, CORAZÓN").PrimaryCode);
        Assert.Equal("es", LanguageDetector.Detect("Que hare sin ti corazon mio").PrimaryCode);
    }

    [Theory]
    [InlineData("\r")]
    [InlineData("\u0085")]
    [InlineData("\u2028")]
    [InlineData("\u2029")]
    [InlineData("\r\n")]
    public void Detect_splits_lines_at_every_line_terminator(string terminator)
    {
        var lines = SpanishVerse.Concat(PortugueseVerse).Prepend("[Coro]").Concat(SpanishVerse).ToArray();

        AssertSame(LanguageDetector.Detect(lines), LanguageDetector.Detect(string.Join(terminator, lines)));
    }

    [Fact]
    public void Detect_does_not_count_empty_pieces_as_lines()
    {
        AssertSame(
            LanguageDetector.Detect(SpanishVerse),
            LanguageDetector.Detect("\r\r" + string.Join("\u2028\u2028", SpanishVerse) + "\u0085"));
    }

    [Fact]
    public void Foldings()
    {
        Assert.Equal("corazon nandu ss oe", TextFolder.Fold("Corazón ñandú ß œ"));
        Assert.Equal("l'amour", TextFolder.Fold("L’AMOUR"));
    }

    private static IEnumerable<(string Code, string[] Entries)> WordLists()
    {
        var codes = LanguageWordData.LatinCodes;
        var lists = LanguageWordData.Words;
        for (int i = 0; i < codes.Length; i++)
            yield return (codes[i], lists[i].Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void AllWordListEntries_AreLowerCase_NoDuplicatesWithinList()
    {
        foreach (var (code, entries) in WordLists())
        {
            Assert.All(entries, e => Assert.Equal(e.ToLowerInvariant(), e));
            Assert.Equal(entries.Length, entries.Distinct().Count());
        }
    }

    [Fact]
    public void EveryRequiredLanguage_HasAList()
    {
        var present = WordLists().ToDictionary(l => l.Code, l => l.Entries.Length);

        foreach (var code in CorpusLoader.LatinCodes)
            Assert.True(present.GetValueOrDefault(code) >= 100, code);
    }
}
