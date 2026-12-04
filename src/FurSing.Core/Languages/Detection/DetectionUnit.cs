namespace FurSing.Core.Languages;

/// <summary>Evidencia de una frase, o de un grupo de una misma escritura dentro de ella.</summary>
internal sealed class DetectionUnit
{
    /// <summary>Masa de evidencia, aproximadamente en palabras.</summary>
    public double Weight;

    /// <summary>Idiomas posibles, el mejor primero; vacía si la unidad es desconocida y con varios si hay empate.</summary>
    public readonly List<string> Candidates = [];

    /// <summary>Veces que aparece la frase en la letra; una repetición prueba que es deliberada pero no suma masa.</summary>
    public int Repeats = 1;
}
