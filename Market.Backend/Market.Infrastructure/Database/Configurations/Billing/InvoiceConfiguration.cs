using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Infrastructure.Database.Configurations.Billing;

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<InvoiceEntity>
{
    public void Configure(EntityTypeBuilder<InvoiceEntity> builder)
    {
        builder
            .ToTable("Invoices");

        builder
            .Property(x => x.SubtotalBam)
            .IsRequired()
            .HasPrecision(10, 2);

        builder
            .Property(x => x.TotalBam)
            .IsRequired()
            .HasPrecision(10, 2);

        builder
            .Property(x => x.DiscountBam)
            .IsRequired()
            .HasPrecision(10, 2);

        builder
            .HasOne(x => x.Appointment)
            .WithOne(x => x.Invoice)
            .HasForeignKey<InvoiceEntity>(x => x.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasIndex(x => x.AppointmentId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
