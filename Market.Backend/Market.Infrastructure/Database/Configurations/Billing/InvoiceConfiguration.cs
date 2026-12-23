using Market.Domain.Entities.Billing;
using Market.Domain.Entities.Loyalty;
using Market.Domain.Entities.Finance;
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
            .Property(x => x.DiscountPercent)
            .IsRequired()
            .HasPrecision(5, 2);

        builder
            .Property(x => x.LoyaltyTierName)
            .HasMaxLength(LoyaltyTierEntity.Constraints.NameMaxLength);

        builder
            .Property(x => x.CurrencyCode)
            .IsRequired()
            .HasMaxLength(CurrencyEntity.Constraints.CodeLength)
            .IsFixedLength();

        builder
            .Property(x => x.AmountInCurrency)
            .IsRequired()
            .HasPrecision(10, 2);

        builder
            .Property(x => x.RateToBam)
            .IsRequired()
            .HasPrecision(ExchangeRateEntity.Constraints.RatePrecision, ExchangeRateEntity.Constraints.RateScale);
            

        builder
            .Property(x => x.StripeSessionId)
            .HasMaxLength(PaymentEntity.Constraints.ProviderReferenceMaxLength);

        builder
            .Property(x => x.Version)
            .IsConcurrencyToken();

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
