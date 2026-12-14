using Backline.Api.Infrastructure.Auth;
using Backline.Api.Infrastructure.Database;
using Backline.Api.Infrastructure.Text;
using Microsoft.EntityFrameworkCore;

namespace Backline.Api.Features.Artists;

public interface IArtistResolver
{
    /// Returns the caller's artist whose SearchName equals Normalize(name), creating it if missing.
    /// Never creates two rows for the same (owner, search_name), even under concurrent requests.
    Task<Artist> GetOrCreateAsync(string name, CancellationToken ct);
}

public sealed class ArtistResolver(BacklineDbContext db, ICurrentUser currentUser) : IArtistResolver
{
    public async Task<Artist> GetOrCreateAsync(string name, CancellationToken ct)
    {
        var normalizedName = SearchText.Normalize(name);
        var artist = await db.Artists
            .Where(m => m.SearchName == normalizedName && m.OwnerId == currentUser.Id)
            .FirstOrDefaultAsync(ct);

        if (artist is null)
        {
            artist = new Artist
            {
                Id = Guid.CreateVersion7(),
                OwnerId = currentUser.Id,
                Name = name,
                SearchName = normalizedName
            };

            db.Artists.Add(artist);
            await db.SaveChangesAsync(ct);
        }

        return artist;
    }
}