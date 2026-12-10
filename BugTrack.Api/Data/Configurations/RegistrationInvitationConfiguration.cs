using BugTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BugTrack.Api.Data.Configurations;

public sealed class RegistrationInvitationConfiguration
    : IEntityTypeConfiguration<RegistrationInvitation>
{
    public void Configure(EntityTypeBuilder<RegistrationInvitation> builder)
    {
        builder.Property(invitation => invitation.TokenHash)
            .HasMaxLength(64)
            .IsRequired();

        builder.HasIndex(invitation => invitation.TokenHash)
            .IsUnique();

        builder.Property(invitation => invitation.Role)
            .HasConversion<string>();

        builder.HasOne(invitation => invitation.IssuedByAdmin)
            .WithMany()
            .HasForeignKey(invitation => invitation.IssuedByAdminId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(invitation => invitation.RegisteredUser)
            .WithOne()
            .HasForeignKey<RegistrationInvitation>(invitation => invitation.RegisteredUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}