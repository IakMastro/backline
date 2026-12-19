using Backline.Api.Data.Configurations;
using Backline.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Backline.Api.Data;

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
