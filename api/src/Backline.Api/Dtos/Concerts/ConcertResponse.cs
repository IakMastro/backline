
namespace Backline.Api.Dtos;

public record ConcertResponse(
    Guid Id, string Title, DateOnly Date, VenueRef Venue, string? Promoter, short Rating,
    string? Notes, IReadOnlyList<ArtistRef> Artists, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
