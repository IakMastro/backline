using Backline.Api.Infrastructure.Auth;
using Backline.Api.Infrastructure.Database;
using Backline.Api.Infrastructure.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Backline.Api.Features.Venues;

public interface IVenueResolver
{
    /// Same contract for venues. If the venue exists and `city` is given while the stored City is null, City is filled in.
    Task<Venue> GetOrCreateAsync(string name, string? city, CancellationToken ct);
}

public sealed class VenueResolver(
    BacklineDbContext db,
    ICurrentUser currentUser,
    ILogger<VenueResolver> logger
) : IVenueResolver
{
    public async Task<Venue> GetOrCreateAsync(string name, string? city, CancellationToken ct)
    {
        var normalizedName = SearchText.Normalize(name);
        var venue = await db.Venues
            .Where(v => v.SearchName == normalizedName && v.OwnerId == currentUser.Id)
            .FirstOrDefaultAsync(ct);

        if (venue is null)
        {
            venue = new Venue
            {
                Id = Guid.CreateVersion7(),
                OwnerId = currentUser.Id,
                Name = name,
                SearchName = normalizedName,
                City = city
            };

            db.Venues.Add(venue);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Another request created the same venue first: see ArtistResolver.
                db.Entry(venue).State = EntityState.Detached;
                venue = await db.Venues.SingleAsync(a => a.OwnerId == currentUser.Id && a.SearchName == normalizedName, ct);
            }
        }

        if (venue.Name != name)
        {
            logger.LogWarning("Venue '{Requested}' matched existing venue '{Existing}'.", LogSafe.Value(name), LogSafe.Value(venue.Name));
        }

        // Fill in a missing city, but never overwrite one that is already there.
        if (venue.City is null && city is not null)
        {
            venue.City = city;
            await db.SaveChangesAsync(ct);
        }

        return venue;
    }
}