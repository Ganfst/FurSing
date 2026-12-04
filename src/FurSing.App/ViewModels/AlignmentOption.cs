using FurSing.Core.Model;

namespace FurSing.App.ViewModels;

/// <summary>Una alineación de la letra con su nombre para mostrar en la lista.</summary>
public sealed record AlignmentOption(LyricsAlignment Value, string Label);
