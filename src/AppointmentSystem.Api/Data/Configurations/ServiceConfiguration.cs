using AppointmentSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AppointmentSystem.Api.Data.Configurations;

public class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.ToTable("Services", t =>
        {
            t.HasCheckConstraint("CK_Services_DurationMinutes",
                "[DurationMinutes] > 0 AND [DurationMinutes] % 5 = 0");
            t.HasCheckConstraint("CK_Services_Price", "[Price] >= 0");
        });

        builder.Property(s => s.Name).HasMaxLength(100);
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.Property(s => s.Price).HasPrecision(10, 2);

        builder.HasIndex(s => s.Name).IsUnique();
    }
}
