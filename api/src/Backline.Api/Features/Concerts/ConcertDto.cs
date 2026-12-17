using System.ComponentModel.DataAnnotations;
using Backline.Api.Features.Artists;
using Backline.Api.Features.Venues;

namespace Backline.Api.Features.Concerts;

public record ConcertRequest(
    [Required(ErrorMessage = "Title is missing"), StringLength(300, MinimumLength = 1)] string Title,
    DateOnly Date,
    [Required(ErrorMessage = "Venue is missing"), StringLength(200, MinimumLength = 1)] string Venue,
    [MaxLength(100)] string? City,
    [MaxLength(200)] string? Promoter,
    [Range(1, 5)] short Rating,
    [MaxLength(4000)] string? Notes,
    [Length(1, 20)] IReadOnlyList<string> Artists);

public record ConcertResponse(
    Guid Id, string Title, DateOnly Date, VenueRef Venue, string? Promoter, short Rating,
    string? Notes, IReadOnlyList<ArtistRef> Artists, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);