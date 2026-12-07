using System.ComponentModel.DataAnnotations;

namespace Backline.Api.Features.Media;

/// Body of POST /v1/media and PUT /v1/media/{id} (PUT replaces every field).
public record MediaItemRequest(
    MediaFormat Format,
    [Required(ErrorMessage = "Title is missing"), StringLength(200, MinimumLength = 1)] string Title,
    [Required(ErrorMessage = "Artist is missing"), StringLength(200, MinimumLength = 1)] string Artist,
    [Range(1900, 2100)] int? ReleaseYear,
    [MaxLength(100)] string? Label,
    [MaxLength(50)] string? CatalogNumber,
    DateOnly? AcquiredOn,
    [MaxLength(2000)] string? Notes);

/// What the API returns for one item. No OwnerId.
public record MediaItemResponse(
    Guid Id, MediaFormat Format, string Title, string Artist, int? ReleaseYear,
    string? Label, string? CatalogNumber, DateOnly? AcquiredOn, string? Notes,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// One page of results.
public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);
