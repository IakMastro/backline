using Backline.Api.Features.Venues;

namespace Backline.Api.Features.Concerts;

/// A concert the user went to. The same user can have only one per date and venue.
public class Concert
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; } = "";
    public string Title { get; set; } = "";
    public DateOnly Date { get; set; }
    public Guid VenueId { get; set; }
    public Venue Venue { get; set; } = null!;
    public string? Promoter { get; set; }
    public short Rating { get; set; }
    public string? Notes { get; set; }
    public List<ConcertArtist> Lineup { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}