using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Backline.Api.Features.Media;

public class MediaItemConfiguration : IEntityTypeConfiguration<MediaItem>
{
    public void Configure(EntityTypeBuilder<MediaItem> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.OwnerId, x.Format, x.ArtistId, x.Title, x.ReleaseYear })
                .AreNullsDistinct(false)
                .IsUnique();
        builder.HasOne(x => x.Artist)
            .WithMany(e => e.MediaItems)
            .HasForeignKey(e => e.ArtistId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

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