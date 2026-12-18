using Backline.Api.Models;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace Backline.Api.Data.Configurations;

public class ConcertArtistConfiguration : IEntityTypeConfiguration<ConcertArtist>
{
    public void Configure(EntityTypeBuilder<ConcertArtist> builder)
    {
        // ArtistId comes first, so this key is also the index for finding an artist's concerts.
        // The index below starts with ConcertId and covers the other direction.
        builder.HasKey(x => new { x.ArtistId, x.ConcertId });
        builder.HasIndex(x => new { x.ConcertId, x.BillingOrder })
            .IsUnique();
        builder.HasOne(x => x.Artist)
            .WithMany(e => e.Concerts)
            .HasForeignKey(e => e.ArtistId)
            .IsRequired()
            // An artist that played a concert can't be deleted.
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Concert)
            .WithMany(e => e.Lineup)
            .HasForeignKey(e => e.ConcertId)
            .IsRequired()
            // Deleting a concert deletes its lineup rows, but not the artists.
            .OnDelete(DeleteBehavior.Cascade);
    }
}