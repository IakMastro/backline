namespace Backline.Api.Infrastructure.Text;

// EX-04 §3.2 stub: the signature and contract are given. The body is yours (Part A, rules 3.3.1 and 3.3.2).

public static class SearchText
{
    /// Normalises a display name for matching and searching:
    /// trim → collapse inner whitespace to one space → Unicode FormD →
    /// drop non-spacing marks (accents, Greek tonos and dialytika) →
    /// ToLowerInvariant → map final sigma 'ς' to 'σ' → FormC.
    /// Returns "" for null or whitespace-only input. Never throws.
    public static string Normalize(string? value)
    {
        throw new NotImplementedException();
    }
}
