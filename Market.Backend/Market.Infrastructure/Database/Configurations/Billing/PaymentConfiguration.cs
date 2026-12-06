using Market.Domain.Entities.Billing;
using Market.Domain.Entities.Finance;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Infrastructure.Database.Configurations.Billing;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<PaymentEntity>
{
    public void Configure(EntityTypeBuilder<PaymentEntity> builder)
    {
        builder
            .ToTable("Payments");

        builder
            .Property(x => x.CurrencyCode)
            .IsRequired()
            .HasMaxLength(CurrencyEntity.Constraints.CodeLength)
            .IsFixedLength();

        builder
            .Property(x => x.Amount)
            .IsRequired()
            .HasPrecision(10, 2);

        builder
            .Property(x => x.AmountBam)
            .IsRequired()
            .HasPrecision(10, 2);

        builder
            .Property(x => x.RateToBam)
            .IsRequired()
            .HasPrecision(ExchangeRateEntity.Constraints.RatePrecision, ExchangeRateEntity.Constraints.RateScale);

        builder
            .Property(x => x.ProviderReference)
            .HasMaxLength(PaymentEntity.Constraints.ProviderReferenceMaxLength);
        
        builder
            .HasOne(x => x.Invoice)
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        // One payment per invoice
        builder
            .HasIndex(x => x.InvoiceId, "IX_Payments_InvoiceId")
            .IsUnique()
            .HasFilter("[Type] = 1 AND [IsDeleted] = 0");

        // One refund per invoice
        builder
            .HasIndex(x => x.InvoiceId, "IX_Payments_InvoiceId_Refund")
            .IsUnique()
            .HasFilter("[Type] = 2 AND [IsDeleted] = 0");
    }
}
