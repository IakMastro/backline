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
                // Another request created the same artist first, and the unique index refused ours.
                // Detach our row, or the next SaveChanges would try to insert it again, then read theirs.
                // Inside a transaction this still works, because EF Core rolls back to a savepoint.
                db.Entry(artist).State = EntityState.Detached;
                artist = await db.Artists.SingleAsync(a => a.OwnerId == currentUser.Id && a.SearchName == normalizedName, ct);
            }
        }

        // The first spelling wins. Log the difference, because it could also be a typo.
        if (artist.Name != name)
        {
            logger.LogWarning("Artist '{Requested}' matched existing artist '{Existing}'.", LogSafe.Value(name), LogSafe.Value(artist.Name));
        }

        return artist;
    }
}