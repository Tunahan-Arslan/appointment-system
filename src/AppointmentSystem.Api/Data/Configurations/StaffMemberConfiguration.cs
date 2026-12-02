using AppointmentSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AppointmentSystem.Api.Data.Configurations;

public class StaffMemberConfiguration : IEntityTypeConfiguration<StaffMember>
{
    public void Configure(EntityTypeBuilder<StaffMember> builder)
    {
        builder.ToTable("Staff");

        builder.Property(s => s.Title).HasMaxLength(100);

        // One user has at most one staff profile.
        builder.HasOne(s => s.User)
            .WithOne(u => u.StaffProfile)
            .HasForeignKey<StaffMember>(s => s.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.UserId).IsUnique();
    }
}
