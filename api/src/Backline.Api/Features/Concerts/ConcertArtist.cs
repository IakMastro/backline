using Backline.Api.Features.Artists;

namespace Backline.Api.Features.Concerts;

public class ConcertArtist
{
    public Guid ConcertId { get; set; }
    public Concert Concert { get; set; } = null!;
    public Guid ArtistId { get; set; }
    public Artist Artist { get; set; } = null!;
    public short BillingOrder { get; set; }
}