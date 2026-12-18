using Backline.Api.Models;

namespace Backline.Api.Dtos;

/// What the API returns for one item. No OwnerId.
public record MediaItemResponse(
    Guid Id, MediaFormat Format, string Title, string Artist, int? ReleaseYear,
    string? Label, string? CatalogNumber, DateOnly? AcquiredOn, string? Notes,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
