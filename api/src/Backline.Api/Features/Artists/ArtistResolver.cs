using Backline.Api.Infrastructure.Auth;
using Backline.Api.Infrastructure.Database;
using Backline.Api.Infrastructure.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Backline.Api.Features.Artists;

public interface IArtistResolver
{
    /// Returns the caller's artist whose SearchName equals Normalize(name), creating it if missing.
    /// Never creates two rows for the same (owner, search_name), even under concurrent requests.
    Task<Artist> GetOrCreateAsync(string name, CancellationToken ct);
}

public sealed class ArtistResolver(
    BacklineDbContext db,
    ICurrentUser currentUser,
    ILogger<ArtistResolver> logger
) : IArtistResolver
{
    public async Task<Artist> GetOrCreateAsync(
        string name,
        CancellationToken ct
    )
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

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                db.Entry(artist).State = EntityState.Detached;
                artist = await db.Artists.SingleAsync(a => a.OwnerId == currentUser.Id && a.SearchName == normalizedName, ct);
            }
        }

        if (artist.Name != name)
        {
            logger.LogWarning("Artist '{Requested}' matched existing artist '{Existing}'.", LogSafe.Value(name), LogSafe.Value(artist.Name));
        }

        return artist;
    }
}