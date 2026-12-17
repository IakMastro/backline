namespace Backline.Api.Features.Venues;

public record VenueRef(Guid Id, string Name, string? City);
public record VenueSummary(Guid Id, string Name, string? City, int ConcertCount);