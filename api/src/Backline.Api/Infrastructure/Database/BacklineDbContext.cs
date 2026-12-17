using Backline.Api.Features.Artists;
using Backline.Api.Features.Concerts;
using Backline.Api.Features.Media;
using Backline.Api.Features.Venues;
using Microsoft.EntityFrameworkCore;

namespace Backline.Api.Infrastructure.Database;

public sealed class BacklineDbContext(DbContextOptions<BacklineDbContext> options) : DbContext(options)
{
    public DbSet<MediaItem> MediaItems => Set<MediaItem>();
    public DbSet<Artist> Artists => Set<Artist>();
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<Concert> Concerts => Set<Concert>();
    public DbSet<ConcertArtist> ConcertArtists => Set<ConcertArtist>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new MediaItemConfiguration());
        modelBuilder.ApplyConfiguration(new ArtistConfiguration());
        modelBuilder.ApplyConfiguration(new VenueConfiguration());
        modelBuilder.ApplyConfiguration(new ConcertConfiguration());
        modelBuilder.ApplyConfiguration(new ConcertArtistConfiguration());
    }
}
