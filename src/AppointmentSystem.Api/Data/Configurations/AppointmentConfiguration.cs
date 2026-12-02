using AppointmentSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AppointmentSystem.Api.Data.Configurations;

public class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("Appointments", t =>
        {
            t.HasCheckConstraint("CK_Appointments_Time", "[EndUtc] > [StartUtc]");
            t.HasCheckConstraint("CK_Appointments_Price", "[Price] >= 0");
            t.HasCheckConstraint("CK_Appointments_Status", "[Status] IN (1, 2)");
        });

        builder.Property(a => a.StaffMemberId).HasColumnName("StaffId");
        builder.Property(a => a.Price).HasPrecision(10, 2);
        builder.Property(a => a.Notes).HasMaxLength(500);
        builder.Property(a => a.RowVersion).IsRowVersion();

        // Restrict: appointment history must never disappear because a related row is deleted.
        builder.HasOne(a => a.Customer)
            .WithMany()
            .HasForeignKey(a => a.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.StaffMember)
            .WithMany()
            .HasForeignKey(a => a.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Service)
            .WithMany()
            .HasForeignKey(a => a.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Overlap check and availability: only scheduled appointments matter.
        builder.HasIndex(a => new { a.StaffMemberId, a.StartUtc })
            .HasDatabaseName("IX_Appointments_Staff_Scheduled")
            .HasFilter("[Status] = 1")
            .IncludeProperties(a => a.EndUtc);

        // "My appointments" list and the customer overlap check.
        builder.HasIndex(a => new { a.CustomerId, a.StartUtc })
            .IncludeProperties(a => new { a.EndUtc, a.Status });
    }
}
