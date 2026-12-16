using Backline.Api.Features.Concerts;
using Backline.Api.Features.Media;

namespace Backline.Api.Features.Artists;

public class Artist
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; } = "";
    public string Name { get; set; } = "";
    public string SearchName { get; set; } = "";
    public List<MediaItem> MediaItems { get; set; } = [];
    public List<ConcertArtist> Concerts { get; set; } = [];
}