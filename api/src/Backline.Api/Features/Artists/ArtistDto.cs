namespace Backline.Api.Features.Artists;

public record ArtistRef(Guid Id, string Name);
public record ArtistSummary(Guid Id, string Name, int ConcertCount, int MediaCount);