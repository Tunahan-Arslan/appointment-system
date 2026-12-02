using AppointmentSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AppointmentSystem.Api.Data.Configurations;

public class WorkingHoursConfiguration : IEntityTypeConfiguration<WorkingHours>
{
    public void Configure(EntityTypeBuilder<WorkingHours> builder)
    {
        builder.ToTable("WorkingHours", t =>
        {
            t.HasCheckConstraint("CK_WorkingHours_DayOfWeek", "[DayOfWeek] BETWEEN 0 AND 6");
            t.HasCheckConstraint("CK_WorkingHours_Time", "[EndTime] > [StartTime]");
        });

        builder.Property(w => w.StaffMemberId).HasColumnName("StaffId");

        // .NET DayOfWeek is an int enum (Sunday = 0 ... Saturday = 6); tinyint is enough.
        builder.Property(w => w.DayOfWeek).HasConversion<byte>();

        builder.HasOne(w => w.StaffMember)
            .WithMany(s => s.WorkingHours)
            .HasForeignKey(w => w.StaffMemberId)
            .OnDelete(DeleteBehavior.Cascade);

        // One shift per staff member per weekday.
        builder.HasIndex(w => new { w.StaffMemberId, w.DayOfWeek }).IsUnique();
    }
}
