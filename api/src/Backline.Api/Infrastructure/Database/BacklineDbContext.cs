using Backline.Api.Features.Artists;
using Backline.Api.Features.Media;
using Microsoft.EntityFrameworkCore;

namespace Backline.Api.Infrastructure.Database;

public sealed class BacklineDbContext(DbContextOptions<BacklineDbContext> options) : DbContext(options)
{
    public DbSet<MediaItem> MediaItems => Set<MediaItem>();
    public DbSet<Artist> Artists => Set<Artist>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new MediaItemConfiguration());
        modelBuilder.ApplyConfiguration(new ArtistConfiguration());
    }
}
