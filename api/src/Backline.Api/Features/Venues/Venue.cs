using Backline.Api.Features.Concerts;

namespace Backline.Api.Features.Venues;

/// A venue that belongs to one user.
public class Venue
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; } = "";
    public string Name { get; set; } = "";
    /// SearchText.Normalize(Name). Used for matching and searching; Name is only for display.
    public string SearchName { get; set; } = "";
    public string? City { get; set; }
    public List<Concert> Concerts { get; set; } = [];
}