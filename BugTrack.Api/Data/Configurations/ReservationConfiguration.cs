using BugTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BugTrack.Api.Data.Configurations;

public class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.HasIndex(r => r.TicketId)
            .IsUnique()
            .HasFilter(""" "EndedAt" IS NULL""");

        builder.HasOne(r => r.Ticket)
            .WithMany(t => t.Reservations)
            .HasForeignKey(r => r.TicketId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}