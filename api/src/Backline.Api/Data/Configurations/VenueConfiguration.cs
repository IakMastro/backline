using Backline.Api.Models;
using Backline.Api.Services;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace Backline.Api.Data.Configurations;

public class VenueConfiguration : IEntityTypeConfiguration<Venue>
{
    public void Configure(EntityTypeBuilder<Venue> builder)
    {
        builder.HasKey(x => x.Id);
        // This index is what stops duplicates when two requests arrive together. VenueResolver relies on it.
        builder.HasIndex(x => new { x.OwnerId, x.SearchName })
            .IsUnique();
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.OwnerId).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.SearchName).HasMaxLength(200);
        builder.Property(x => x.City).HasMaxLength(100);
    }
}
