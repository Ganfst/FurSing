using System.Text;

namespace FurSing.Core.Languages;

/// <summary>Pasa el texto a minúsculas sin acentos con una tabla propia, para que no dependa de la cultura ni de Normalize.</summary>
internal static class TextFolder
{
    public static string Fold(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
            AppendFolded(sb, char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    private static void AppendFolded(StringBuilder sb, char c)
    {
        switch (c)
        {
            case 'à' or 'á' or 'â' or 'ã' or 'ä' or 'å': sb.Append('a'); break;
            case 'ç': sb.Append('c'); break;
            case 'è' or 'é' or 'ê' or 'ë': sb.Append('e'); break;
            case 'ì' or 'í' or 'î' or 'ï': sb.Append('i'); break;
            case 'ñ': sb.Append('n'); break;
            case 'ò' or 'ó' or 'ô' or 'õ' or 'ö': sb.Append('o'); break;
            case 'ù' or 'ú' or 'û' or 'ü': sb.Append('u'); break;
            case 'ý' or 'ÿ': sb.Append('y'); break;
            case 'œ': sb.Append("oe"); break;
            case 'ß': sb.Append("ss"); break;
            case '’': sb.Append('\''); break;
            default: sb.Append(c); break;
        }
    }
}
