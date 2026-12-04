namespace FurSing.Core.Settings;

/// <summary>
/// Reglas de la lista de proyectos recientes: rutas completas, la más reciente primero, sin repetir
/// el mismo archivo (las rutas se comparan sin distinguir mayúsculas) y con un máximo de
/// <see cref="MaxCount"/> entradas. No toca el disco.
/// </summary>
public static class RecentProjectList
{
    /// <summary>Número máximo de proyectos que se recuerdan.</summary>
    public const int MaxCount = 10;

    /// <summary>
    /// Pone <paramref name="path"/> al principio de la lista, quita las demás entradas del mismo
    /// archivo y recorta la lista a <see cref="MaxCount"/>. Devuelve <c>true</c> si la lista cambió.
    /// </summary>
    public static bool Add(IList<string> list, string path)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var alreadyFirst = list.Count > 0 && string.Equals(list[0], path, StringComparison.Ordinal);
        var changed = !alreadyFirst;

        if (!alreadyFirst)
            list.Insert(0, path);

        for (var i = list.Count - 1; i >= 1; i--)
        {
            if (IsSameFile(list[i], path))
            {
                list.RemoveAt(i);
                changed = true;
            }
        }

        while (list.Count > MaxCount)
        {
            list.RemoveAt(list.Count - 1);
            changed = true;
        }

        return changed;
    }

    /// <summary>Quita de la lista todas las entradas de ese archivo. Devuelve <c>true</c> si quitó alguna.</summary>
    public static bool Remove(IList<string> list, string path)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(path);

        var removed = false;
        for (var i = list.Count - 1; i >= 0; i--)
        {
            if (IsSameFile(list[i], path))
            {
                list.RemoveAt(i);
                removed = true;
            }
        }

        return removed;
    }

    /// <summary>
    /// Devuelve una lista nueva y válida a partir de lo leído de un archivo: sin entradas nulas o en
    /// blanco, sin archivos repetidos (se conserva la primera aparición) y con <see cref="MaxCount"/>
    /// entradas como mucho. Con <c>null</c> devuelve una lista vacía.
    /// </summary>
    public static List<string> Normalize(IEnumerable<string?>? paths)
    {
        var result = new List<string>();
        if (paths is null)
            return result;

        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path) || result.Exists(existing => IsSameFile(existing, path)))
                continue;

            result.Add(path);
            if (result.Count == MaxCount)
                break;
        }

        return result;
    }

    private static bool IsSameFile(string? first, string? second) =>
        string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}
