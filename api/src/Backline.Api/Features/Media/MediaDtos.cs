namespace Backline.Api.Features.Media;

// EX-02 §3.2 stub: shapes only. Validation attributes come in Part C (rule 3.3.14).

/// Body of POST /v1/media and PUT /v1/media/{id} (PUT replaces every field).
public record MediaItemRequest(
    MediaFormat Format,
    string Title,
    string Artist,
    int? ReleaseYear,
    string? Label,
    string? CatalogNumber,
    DateOnly? AcquiredOn,
    string? Notes);

/// What the API returns for one item. No OwnerId.
public record MediaItemResponse(
    Guid Id, MediaFormat Format, string Title, string Artist, int? ReleaseYear,
    string? Label, string? CatalogNumber, DateOnly? AcquiredOn, string? Notes,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// One page of results.
public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
