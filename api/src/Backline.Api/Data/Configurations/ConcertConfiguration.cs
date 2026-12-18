using Backline.Api.Models;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace Backline.Api.Data.Configurations;

public class ConcertConfiguration : IEntityTypeConfiguration<Concert>
{
    public void Configure(EntityTypeBuilder<Concert> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.OwnerId, x.Date, x.VenueId })
            .IsUnique();
        builder.HasOne(x => x.Venue)
            .WithMany(e => e.Concerts)
            .HasForeignKey(e => e.VenueId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("ck_concerts_rating", "rating BETWEEN 1 AND 5"));

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.OwnerId).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Title).HasMaxLength(300);
        builder.Property(x => x.Promoter).HasMaxLength(200);
        builder.Property(x => x.Notes).HasMaxLength(4000);
    }
}
