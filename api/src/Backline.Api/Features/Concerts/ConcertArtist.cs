using Backline.Api.Features.Artists;

namespace Backline.Api.Features.Concerts;

/// One artist in the lineup of one concert.
public class ConcertArtist
{
    public Guid ConcertId { get; set; }
    public Concert Concert { get; set; } = null!;
    public Guid ArtistId { get; set; }
    public Artist Artist { get; set; } = null!;
    /// Position in the lineup, starting at 1, in the order the request listed the artists.
    public short BillingOrder { get; set; }
}