namespace Backline.Api.Models;

/// An artist that belongs to one user. Media items and concerts share the same row.
public class Artist
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; } = "";
    public string Name { get; set; } = "";
    /// SearchText.Normalize(Name). Used for matching and searching; Name is only for display.
    public string SearchName { get; set; } = "";
    public List<MediaItem> MediaItems { get; set; } = [];
    public List<ConcertArtist> Concerts { get; set; } = [];
}