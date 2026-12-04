namespace FurSing.Core.Languages;

/// <summary>Un idioma detectado y la parte de la letra que le corresponde.</summary>
/// <param name="Code">Código ISO 639-1 en minúsculas.</param>
/// <param name="Share">Parte de la letra, en (0, 1]; las partes de un resultado suman 1.</param>
public sealed record LanguageShare(string Code, double Share);
