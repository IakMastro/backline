using Backline.Api.Infrastructure.Text;

namespace Backline.Api.Tests.Infrastructure;

/// EX-04 Part A: search text normalisation (§6.1 AC-01..AC-03). Unit tests, no database.
public sealed class SearchTextTests
{
    /// Rule 3.3.1, one row per listed case.
    public static TheoryData<string?, string> Rule331Cases => new()
    {
        { "  Κύτταρο ", "κυτταρο" },
        { "ΚΥΤΤΑΡΟ", "κυτταρο" },
        { "Motörhead", "motorhead" },
        { "Sigur   Rós", "sigur ros" },
        { "Ημισκούμπρια", "ημισκουμπρια" },
        { "ΟΔΥΣΣΕΑΣ", "οδυσσεασ" },
        // An already-lowercase final sigma: ToLowerInvariant leaves 'ς' alone, so only the explicit mapping catches it.
        { "Οδυσσέας", "οδυσσεασ" },
        { "Λunatics", "λunatics" },
        { null, "" },
        { "   ", "" },
    };

    [Theory]
    [MemberData(nameof(Rule331Cases))]
    public void AC01_Normalize_strips_greek_tonos(string? input, string expected)
    {
        var actual = SearchText.Normalize(input);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("Mötley Crüe", "motley crue")]
    [InlineData("Røyksopp", "røyksopp")]
    public void AC02_Normalize_keeps_characters_without_a_decomposition(string input, string expected)
    {
        var actual = SearchText.Normalize(input);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(Rule331Cases))]
    public void AC03_Normalize_is_idempotent(string? input, string _)
    {
        var once = SearchText.Normalize(input);

        var twice = SearchText.Normalize(once);

        Assert.Equal(once, twice);
    }
}
