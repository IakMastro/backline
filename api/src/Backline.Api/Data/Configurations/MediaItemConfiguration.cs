using Backline.Api.Models;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace Backline.Api.Data.Configurations;

public class MediaItemConfiguration : IEntityTypeConfiguration<MediaItem>
{
    public void Configure(EntityTypeBuilder<MediaItem> builder)
    {
        builder.HasKey(x => x.Id);
        // By default Postgres treats nulls as different, so two copies without a year would both be accepted.
        builder.HasIndex(x => new { x.OwnerId, x.Format, x.ArtistId, x.Title, x.ReleaseYear })
                .AreNullsDistinct(false)
                .IsUnique();
        // Restrict: an artist that is still used can't be deleted.
        builder.HasOne(x => x.Artist)
            .WithMany(e => e.MediaItems)
            .HasForeignKey(e => e.ArtistId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        // The app creates the IDs (UUID v7), not the database.
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.OwnerId).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Format).IsRequired().HasConversion(
            format => format.ToString().ToLowerInvariant(),
            text => Enum.Parse<MediaFormat>(text, ignoreCase: true)
        );
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Label).HasMaxLength(100).IsRequired(false);
        builder.Property(x => x.CatalogNumber).HasMaxLength(50).IsRequired(false);
        builder.Property(x => x.Notes).HasMaxLength(2000).IsRequired(false);
    }
}