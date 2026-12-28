using System.Globalization;
using System.Text;

namespace Mandarina.Core;

/// <summary>La parte de la dirección que identifica a un sitio: /s/pizzeria-la-esquina.</summary>
public static class Slug
{
    public const int MaxLength = 50;

    /// <summary>«Pizzería Ñoño &amp; Cía.» queda como «pizzeria-nono-cia».</summary>
    public static string From(string name)
    {
        var slug = new StringBuilder();
        foreach (var letter in name.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(letter)) slug.Append(letter);
            else if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark
                && slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }

        return slug.ToString()[..Math.Min(slug.Length, MaxLength)].Trim('-');
    }
}
