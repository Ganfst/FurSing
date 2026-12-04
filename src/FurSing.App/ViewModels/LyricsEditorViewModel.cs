using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FurSing.App.Resources;
using FurSing.Core.Languages;

namespace FurSing.App.ViewModels;

/// <summary>
/// El editor de la letra: el texto y los idiomas de la canción (uno principal y hasta dos más).
/// Propone el idioma al detectarlo, pero nunca cambia lo que el usuario ya eligió.
/// </summary>
public sealed partial class LyricsEditorViewModel : ObservableObject
{
    /// <summary>Tope de texto que mira el detector: el resto no cambia el resultado y cuesta tiempo en la interfaz.</summary>
    private const int MaxDetectedChars = 20_000;

    private const int MinSegmentationWordLetters = 5;

    private readonly Func<string, LanguageDetection> _detect;

    // Los cambios que hace el propio viewmodel a la selección no cuentan como una acción del usuario.
    private bool _isApplying;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSegmentationHint))]
    private string _text;

    [ObservableProperty]
    private LanguageOption _selectedLanguage;

    [ObservableProperty]
    private bool _isDetectionPending;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLanguageStatus))]
    private string _languageStatus = "";

    [ObservableProperty]
    private bool _hasSuggestion;

    [ObservableProperty]
    private string _suggestionText = "";

    /// <param name="languageCodes">Idiomas de la canción, el principal primero; una lista no válida queda como español.</param>
    /// <param name="detectAutomatically">Si es <c>false</c>, los idiomas ya son del usuario y la detección solo los sugiere.</param>
    /// <param name="detect">Detector del idioma; <c>null</c> usa <see cref="LanguageDetector"/>.</param>
    public LyricsEditorViewModel(
        string text,
        IReadOnlyList<string> languageCodes,
        bool detectAutomatically,
        Func<string, LanguageDetection>? detect = null)
    {
        _detect = detect ?? (static value => LanguageDetector.Detect(value));
        _text = text;
        LanguageTouched = !detectAutomatically;

        var codes = LanguageCodes.Normalize(languageCodes);
        var options = LanguageCatalog.Codes.Select(CreateOption).ToList();
        options.AddRange(codes.Where(code => !LanguageCatalog.Codes.Contains(code)).Select(CreateOption));
        Languages = options;

        _selectedLanguage = Languages.First(option => option.Code == codes[0]);
        foreach (var code in codes.Skip(1))
            ExtraLanguages.Add(Languages.First(option => option.Code == code));

        if (!string.IsNullOrWhiteSpace(text))
            DetectLanguage();
    }

    /// <summary>Las opciones del cuadro del idioma principal, en el orden del catálogo.</summary>
    public IReadOnlyList<LanguageOption> Languages { get; }

    /// <summary>Los idiomas elegidos además del principal (como mucho dos).</summary>
    public ObservableCollection<LanguageOption> ExtraLanguages { get; } = [];

    /// <summary>Los idiomas del catálogo que todavía no se eligieron.</summary>
    public IReadOnlyList<LanguageOption> AvailableExtraLanguages =>
        Languages.Where(option => LanguageCatalog.Codes.Contains(option.Code) && !IsChosen(option.Code)).ToList();

    /// <summary>Aún caben más idiomas.</summary>
    public bool CanAddLanguage => ExtraLanguages.Count + 1 < LanguageCodes.MaxLanguages;

    /// <summary>Los idiomas elegidos, el principal primero.</summary>
    public IReadOnlyList<string> SelectedCodes =>
        LanguageCodes.Normalize(ExtraLanguages.Select(option => option.Code).Prepend(SelectedLanguage.Code));

    /// <summary>El usuario ya tocó el selector: la detección deja de cambiarlo y solo sugiere.</summary>
    public bool LanguageTouched { get; private set; }

    /// <summary>Hay un mensaje sobre la detección para mostrar.</summary>
    public bool HasLanguageStatus => LanguageStatus.Length > 0;

    /// <summary>Idiomas que propone la detección cuando <see cref="HasSuggestion"/> es cierto.</summary>
    public IReadOnlyList<string> SuggestedCodes { get; private set; } = [];

    public bool ShowScriptNotice => ScriptNoticeText.Length > 0;

    /// <summary>Aviso de los alfabetos que el video todavía no dibuja bien; vacío si no hace falta.</summary>
    public string ScriptNoticeText
    {
        get
        {
            var codes = SelectedCodes;
            if (codes.Contains("ar") || codes.Contains("he"))
                return Strings.ScriptNoticeRtl;

            return codes.Contains("hi") || codes.Contains("th") ? Strings.ScriptNoticeComplex : "";
        }
    }

    /// <summary>
    /// Los idiomas sin espacios (japonés, chino, tailandés) con líneas de una sola «palabra»: se
    /// sincronizarían como un bloque.
    /// </summary>
    public bool ShowSegmentationHint
    {
        get
        {
            var codes = SelectedCodes;
            if (!codes.Contains("ja") && !codes.Contains("zh") && !codes.Contains("th"))
                return false;

            var lines = Text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
            var blocks = lines.Count(IsSingleLongToken);
            return lines.Count > 0 && blocks * 2 >= lines.Count;
        }
    }

    public string SegmentationHintText => Strings.SegmentationHint;

    /// <summary>
    /// Sustituye el texto por el contenido de un archivo soltado en el editor.
    /// Devuelve el mensaje de error, o <c>null</c> si se cargó.
    /// </summary>
    public string? LoadFile(string path)
    {
        var fileName = Path.GetFileName(path);

        if (!LyricsFiles.IsLyricsFile(path))
            return string.Format(Strings.LyricsFileExpected, fileName);

        if (!LyricsFiles.TryRead(path, out var text))
            return string.Format(Strings.LyricsLoadFailed, fileName);

        Text = text;
        DetectLanguage();
        return null;
    }

    /// <summary>Detecta el idioma del texto actual y lo aplica o lo sugiere según lo que el usuario ya haya tocado.</summary>
    public void DetectLanguage()
    {
        IsDetectionPending = false;

        var result = _detect(DetectedText());
        var suggestion = LanguageDetector.Suggest(result);

        if (suggestion == LanguageSuggestion.None)
        {
            ClearSuggestion();
            LanguageStatus = Text.Any(char.IsLetter) ? Strings.LanguageNotConfident : "";
            return;
        }

        var codes = result.Languages.Select(language => language.Code).ToList();
        if (suggestion == LanguageSuggestion.Detected && !LanguageTouched)
        {
            ClearSuggestion();
            SetSelection(codes);
            LanguageStatus = string.Format(Strings.LanguageAutoDetected, JoinNames(codes));
            return;
        }

        LanguageStatus = "";
        if (codes.All(IsChosen))
        {
            ClearSuggestion();
            return;
        }

        SuggestedCodes = codes;
        SuggestionText = string.Format(
            suggestion == LanguageSuggestion.Detected ? Strings.LanguageSuggestionText : Strings.LanguageSuggestionPossible,
            JoinNames(codes));
        HasSuggestion = true;
        UseSuggestionCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Se llama al aceptar: si el texto cambió hace menos de lo que tarda el temporizador, se detecta ahora.</summary>
    public void Commit()
    {
        if (IsDetectionPending)
            DetectLanguage();
    }

    [RelayCommand(CanExecute = nameof(HasSuggestion))]
    private void UseSuggestion()
    {
        SetSelection(SuggestedCodes);
        LanguageTouched = true;
        LanguageStatus = "";
        ClearSuggestion();
    }

    [RelayCommand(CanExecute = nameof(CanAddLanguage))]
    private void AddLanguage(string? code)
    {
        if (code is null || !LanguageCatalog.Codes.Contains(code) || IsChosen(code))
            return;

        ExtraLanguages.Add(Languages.First(option => option.Code == code));
        OnUserChangedSelection();
    }

    [RelayCommand]
    private void RemoveExtraLanguage(string? code)
    {
        if (ExtraLanguages.FirstOrDefault(option => option.Code == code) is not { } option)
            return;

        ExtraLanguages.Remove(option);
        OnUserChangedSelection();
    }

    partial void OnTextChanged(string value) => IsDetectionPending = true;

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        if (_isApplying)
            return;

        // El nuevo principal no puede seguir entre los demás; el anterior no pasa a ellos.
        if (ExtraLanguages.FirstOrDefault(option => option.Code == value.Code) is { } duplicate)
            ExtraLanguages.Remove(duplicate);

        OnUserChangedSelection();
    }

    private void OnUserChangedSelection()
    {
        LanguageTouched = true;
        LanguageStatus = "";
        RefreshSelectionState();

        // Proponer lo que ya está elegido no aporta nada.
        if (HasSuggestion && SuggestedCodes.All(IsChosen))
            ClearSuggestion();
    }

    private void SetSelection(IReadOnlyList<string> codes)
    {
        var normalized = LanguageCodes.Normalize(codes);
        _isApplying = true;
        try
        {
            ExtraLanguages.Clear();
            SelectedLanguage = OptionFor(normalized[0]);
            foreach (var code in normalized.Skip(1))
                ExtraLanguages.Add(OptionFor(code));
        }
        finally
        {
            _isApplying = false;
        }

        RefreshSelectionState();
    }

    private void RefreshSelectionState()
    {
        OnPropertyChanged(nameof(AvailableExtraLanguages));
        OnPropertyChanged(nameof(CanAddLanguage));
        OnPropertyChanged(nameof(ShowScriptNotice));
        OnPropertyChanged(nameof(ScriptNoticeText));
        OnPropertyChanged(nameof(ShowSegmentationHint));
        AddLanguageCommand.NotifyCanExecuteChanged();
    }

    private void ClearSuggestion()
    {
        SuggestedCodes = [];
        SuggestionText = "";
        HasSuggestion = false;
        UseSuggestionCommand.NotifyCanExecuteChanged();
    }

    private bool IsChosen(string code) =>
        SelectedLanguage.Code == code || ExtraLanguages.Any(option => option.Code == code);

    private LanguageOption OptionFor(string code) =>
        Languages.FirstOrDefault(option => option.Code == code) ?? CreateOption(code);

    private string DetectedText()
    {
        if (Text.Length <= MaxDetectedChars)
            return Text;

        // No se corta un par sustituto por la mitad.
        var length = char.IsHighSurrogate(Text[MaxDetectedChars - 1]) ? MaxDetectedChars - 1 : MaxDetectedChars;
        return Text[..length];
    }

    private static string JoinNames(IEnumerable<string> codes) => LanguageNames.Join(codes.Select(LanguageNames.NameOf));

    private static LanguageOption CreateOption(string code) => new(code, LanguageNames.NameOf(code));

    private static bool IsSingleLongToken(string line)
    {
        if (line.Any(char.IsWhiteSpace))
            return false;

        return line.EnumerateRunes().Count(Rune.IsLetter) >= MinSegmentationWordLetters;
    }
}
