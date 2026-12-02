using AppointmentSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AppointmentSystem.Api.Data.Configurations;

public class StaffMemberServiceConfiguration : IEntityTypeConfiguration<StaffMemberService>
{
    public void Configure(EntityTypeBuilder<StaffMemberService> builder)
    {
        builder.ToTable("StaffServices");

        builder.HasKey(x => new { x.StaffMemberId, x.ServiceId });
        builder.Property(x => x.StaffMemberId).HasColumnName("StaffId");

        // The link has no meaning without the staff member, so it is removed with it.
        builder.HasOne(x => x.StaffMember)
            .WithMany(s => s.Services)
            .HasForeignKey(x => x.StaffMemberId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Service)
            .WithMany(s => s.StaffMembers)
            .HasForeignKey(x => x.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
