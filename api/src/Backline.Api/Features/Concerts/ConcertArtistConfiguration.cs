using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Backline.Api.Features.Concerts;

public class ConcertArtistConfiguration : IEntityTypeConfiguration<ConcertArtist>
{
    public void Configure(EntityTypeBuilder<ConcertArtist> builder)
    {
        builder.HasKey(x => new { x.ArtistId, x.ConcertId });
        builder.HasIndex(x => new { x.ConcertId, x.BillingOrder })
            .IsUnique();
        builder.HasOne(x => x.Artist)
            .WithMany(e => e.Concerts)
            .HasForeignKey(e => e.ArtistId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Concert)
            .WithMany(e => e.Lineup)
            .HasForeignKey(e => e.ConcertId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}