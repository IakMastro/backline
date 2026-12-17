using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Backline.Api.Features.Artists;

public class ArtistConfiguration : IEntityTypeConfiguration<Artist>
{
    public void Configure(EntityTypeBuilder<Artist> builder)
    {
        builder.HasKey(x => x.Id);
        // This index is what stops duplicates when two requests arrive together. ArtistResolver relies on it.
        builder.HasIndex(x => new { x.OwnerId, x.SearchName })
            .IsUnique();
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.OwnerId).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.SearchName).HasMaxLength(200);
    }
}
