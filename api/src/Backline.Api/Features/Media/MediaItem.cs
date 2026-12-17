using Backline.Api.Features.Artists;

namespace Backline.Api.Features.Media;

// EX-02 §3.2 stub: the shape is given. Mapping it (MediaItemConfiguration.cs) is yours.

/// EF entity for one physical item in my collection. Never returned from an endpoint.
public class MediaItem
{
    public Guid Id { get; set; }                 // UUID v7, set by the app (D-28)
    public string OwnerId { get; set; } = "";    // the token's "sub"; not exposed in the API
    public MediaFormat Format { get; set; }
    public string Title { get; set; } = "";
    public Artist Artist { get; set; } = null!;
    public Guid ArtistId { get; set; }
    public int? ReleaseYear { get; set; }
    public string? Label { get; set; }
    public string? CatalogNumber { get; set; }
    public DateOnly? AcquiredOn { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
