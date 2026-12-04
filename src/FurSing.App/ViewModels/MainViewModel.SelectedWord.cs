using FurSing.App.Resources;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.ViewModels;

/// <summary>La palabra seleccionada en la línea de tiempo y su efecto propio.</summary>
public sealed partial class MainViewModel
{
    private static readonly ChoiceOption<WordEffect?> SameAsProject = new(null, Strings.WordEffectSameAsProject);

    private WordRef? _selectedWord;
    private ChoiceOption<WordEffect?>? _selectedWordEffect;

    /// <summary>«Igual que el proyecto» y después los cinco efectos.</summary>
    public IReadOnlyList<ChoiceOption<WordEffect?>> SelectedWordEffects { get; } =
    [
        SameAsProject,
        new(WordEffect.Wipe, Strings.WordEffectWipe),
        new(WordEffect.Instant, Strings.WordEffectInstant),
        new(WordEffect.Fade, Strings.WordEffectFade),
        new(WordEffect.Pop, Strings.WordEffectPop),
        new(WordEffect.Underline, Strings.WordEffectUnderline),
    ];

    public bool HasSelectedWord => _selectedWord is not null;

    /// <summary>El texto de la palabra seleccionada; vacío si no hay ninguna.</summary>
    public string SelectedWordText => SelectedLyricWord()?.Text ?? "";

    /// <summary>
    /// El efecto propio de la palabra seleccionada (un elemento de <see cref="SelectedWordEffects"/>).
    /// Elegirlo lo escribe en la palabra; «Igual que el proyecto» lo quita. Sin palabra seleccionada es <c>null</c>.
    /// </summary>
    public ChoiceOption<WordEffect?>? SelectedWordEffect
    {
        get => _selectedWordEffect;
        set
        {
            if (value is null || _selectedWord is null || SelectedLyricWord() is not { } word)
            {
                // El cuadro vuelve a mostrar lo que sigue vigente.
                OnPropertyChanged();
                return;
            }

            if (IsSyncing || word.Effect == value.Value)
            {
                OnPropertyChanged();
                return;
            }

            word.Effect = value.Value;
            _selectedWordEffect = SelectedWordEffects.First(option => option.Value == value.Value);
            OnPropertyChanged();
            _document.MarkDirty();
            StyleVersion++;
        }
    }

    /// <summary>La línea de tiempo cambió su palabra seleccionada. Una palabra que no existe equivale a ninguna.</summary>
    public void SelectWord(WordRef? word)
    {
        if (word is { } reference && !Exists(reference))
            word = null;

        if (word == _selectedWord)
            return;

        _selectedWord = word;
        RefreshSelectedWord();
    }

    private void ClearSelectedWord()
    {
        if (_selectedWord is null)
            return;

        _selectedWord = null;
        RefreshSelectedWord();
    }

    private void RefreshSelectedWord()
    {
        _selectedWordEffect = SelectedLyricWord() is { } word
            ? SelectedWordEffects.First(option => option.Value == word.Effect)
            : null;

        OnPropertyChanged(nameof(HasSelectedWord));
        OnPropertyChanged(nameof(SelectedWordText));
        OnPropertyChanged(nameof(SelectedWordEffect));
    }

    private LyricWord? SelectedLyricWord() => _selectedWord is { } reference && Exists(reference)
        ? _document.Project.Lines[reference.Line].Words[reference.Word]
        : null;

    private bool Exists(WordRef reference)
    {
        var lines = _document.Project.Lines;
        return reference.Line >= 0 && reference.Line < lines.Count
            && reference.Word >= 0 && reference.Word < lines[reference.Line].Words.Count;
    }
}
