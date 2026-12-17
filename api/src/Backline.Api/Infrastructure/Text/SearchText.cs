using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Backline.Api.Infrastructure.Text;

/// Decides when two names are the same: "Κύτταρο", "ΚΥΤΤΑΡΟ" and "κυτταρο" all become "κυτταρο".
public static partial class SearchText
{
    private static readonly Rune FinalSigma = new('ς'), Sigma = new('σ');

    /// Normalizes a display name for matching and searching:
    /// trim → collapse inner whitespace to one space → Unicode FormD →
    /// drop non-spacing marks (accents, Greek tonos and dialytika) →
    /// ToLowerInvariant → map final sigma 'ς' to 'σ' → FormC.
    /// Returns "" for null or whitespace-only input. Never throws.
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        // FormD splits "ύ" into "υ" + an accent mark, so the loop can drop the mark.
        var decomposedValue = CollapseWhitespace(value)
            .Trim()
            .Normalize(NormalizationForm.FormD);

        var stringBuilder = new StringBuilder(capacity: decomposedValue.Length);
        foreach (var rune in decomposedValue.EnumerateRunes())
        {
            var unicodeCategory = Rune.GetUnicodeCategory(rune);
            if (unicodeCategory == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            // Greek writes sigma as "ς" at the end of a word and "σ" elsewhere. Map both to "σ", so part of a word still matches.
            var lowercaseRune = Rune.ToLowerInvariant(rune);
            stringBuilder.Append(lowercaseRune == FinalSigma ? Sigma : lowercaseRune);
        }

        // FormC joins what FormD split and the loop kept, such as Korean syllables.
        return stringBuilder.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private static string CollapseWhitespace(string value) => Whitespace().Replace(value, " ");
}
