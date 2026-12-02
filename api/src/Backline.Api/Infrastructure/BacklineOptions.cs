namespace Backline.Api.Infrastructure;

// EX-02 §3.2 stub: the shape is given. Binding and startup validation (rule 3.3.1) are yours to add.

/// Typed options bound from the "Backline" section, validated at startup.
public sealed class BacklineOptions
{
    public const string SectionName = "Backline";
    public PagingOptions Paging { get; init; } = new();
    public DatabaseOptions Database { get; init; } = new();
}

public sealed class PagingOptions
{
    /// 1 ≤ DefaultPageSize ≤ MaxPageSize.
    public int DefaultPageSize { get; init; } = 20;
    /// 1 ≤ MaxPageSize ≤ 500.
    public int MaxPageSize { get; init; } = 100;
}

public sealed class DatabaseOptions
{
    /// When true, pending EF migrations are applied at startup. True only in appsettings.Development.json.
    public bool MigrateOnStartup { get; init; }
}
