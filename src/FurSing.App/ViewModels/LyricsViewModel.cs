using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FurSing.Core.Model;
using FurSing.Core.Timing;

namespace FurSing.App.ViewModels;

/// <summary>Las frases y palabras de la letra con su estado visual (pendiente, sincronizada, sonando, siguiente).</summary>
public sealed partial class LyricsViewModel : ObservableObject
{
    private LyricWordItem? _singingItem;
    private WordRef? _singingRef;
    private WordRef? _nextRef;
    private bool _isSyncing;

    public ObservableCollection<LyricLineItem> Lines { get; } = [];

    /// <summary>Se recalcularon los estados: los tiempos de la letra pueden haber cambiado.</summary>
    public event EventHandler? Refreshed;

    /// <summary>
    /// Frase a la que debe seguir el desplazamiento: la de la palabra siguiente mientras se sincroniza,
    /// la de la palabra que suena en otro caso. -1 si no hay ninguna.
    /// </summary>
    [ObservableProperty]
    private int _focusLineIndex = -1;

    /// <summary>Mientras se sincroniza el foco sigue a la palabra que toca marcar y no a la que suena.</summary>
    public bool IsSyncing
    {
        get => _isSyncing;
        set
        {
            if (_isSyncing == value)
                return;

            _isSyncing = value;
            UpdateFocus();
        }
    }

    /// <summary>Vuelve a crear todos los elementos a partir de las frases del proyecto.</summary>
    public void Rebuild(IReadOnlyList<LyricLine> lines)
    {
        Lines.Clear();
        foreach (var line in lines)
        {
            var words = line.Words.Select(word => new LyricWordItem(word.Text)).ToList();
            Lines.Add(new LyricLineItem(words, HasGapBefore: line.StartsStanza && Lines.Count > 0));
        }

        RefreshStates(lines);
    }

    /// <summary>Recalcula el estado de todas las palabras. La palabra que sonaba deja de marcarse hasta el próximo <see cref="SetSinging"/>.</summary>
    public void RefreshStates(IReadOnlyList<LyricLine> lines)
    {
        _nextRef = LyricsTiming.FindNextToMark(lines);
        _singingItem = null;
        _singingRef = null;

        for (var l = 0; l < lines.Count && l < Lines.Count; l++)
        {
            var words = Lines[l].Words;
            for (var w = 0; w < lines[l].Words.Count && w < words.Count; w++)
            {
                words[w].State = _nextRef == new WordRef(l, w) ? LyricWordState.Next
                    : lines[l].Words[w].StartMs is null ? LyricWordState.Pending
                    : LyricWordState.Synced;
            }
        }

        UpdateFocus();
        Refreshed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Marca la palabra que suena. Solo toca la anterior y la nueva.</summary>
    public void SetSinging(WordRef? word)
    {
        if (_singingRef == word)
            return;

        if (_singingItem is not null)
            _singingItem.State = LyricWordState.Synced;

        _singingRef = word;
        _singingItem = word is { } w && w.Line >= 0 && w.Line < Lines.Count
                       && w.Word >= 0 && w.Word < Lines[w.Line].Words.Count
            ? (LyricWordItem)Lines[w.Line].Words[w.Word]
            : null;

        if (_singingItem is not null)
            _singingItem.State = LyricWordState.Singing;

        UpdateFocus();
    }

    private void UpdateFocus() =>
        FocusLineIndex = (_isSyncing ? _nextRef : _singingRef)?.Line ?? -1;
}
