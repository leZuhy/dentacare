using Market.Application.Modules.Billing.Invoices;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Billing;

namespace Market.Application.Modules.Appointments.Commands.Complete;

public sealed class CompleteAppointmentCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<CompleteAppointmentCommand>
{
    public async Task Handle(CompleteAppointmentCommand request, CancellationToken ct)
    {
        // 1. Who is completing: always from the access token
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        // 2. Only the dentist of this appointment (IDOR), checked inside the query.
        //    Somebody else's appointment gives the same 404 as a missing one.
        //    Tracked (no AsNoTracking), because the appointment is changed below.
        var appointment = await ctx.Appointments
            .Include(x => x.Services)
            .Where(x => x.Id == request.Id && x.Dentist.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Termin nije pronađen.");

        // 3. Only a scheduled appointment can be completed (not cancelled, not completed twice)
        if (appointment.Status != AppointmentStatus.Scheduled)
            throw new MarketConflictException("Može se završiti samo zakazan termin.");

        // 4. Only after the appointment has started
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        if (appointment.StartUtc > nowUtc)
            throw new MarketConflictException("Posjeta se može završiti tek kada termin počne.");

        // 5. Current prices of the extra services. Only active services can be added.
        //    Distinct: the same service can be added more times, but is read once.
        var requestedIds = request.AdditionalDentalServiceIds.Distinct().ToList();

        var prices = await ctx.DentalServices
            .AsNoTracking()
            .Where(x => requestedIds.Contains(x.Id) && x.IsActive)
            .ToDictionaryAsync(x => x.Id, x => x.PriceBam, ct);

        if (prices.Count != requestedIds.Count)
            throw new MarketConflictException("Neka od izabranih usluga više nije dostupna. Osvježite listu usluga.");

        // 6. One new row per performed procedure. The price is copied,
        //    so later price changes don't affect this appointment.
        //    The service chosen at booking stays as it is.
        foreach (var serviceId in request.AdditionalDentalServiceIds)
        {
            appointment.Services.Add(new AppointmentServiceEntity
            {
                DentalServiceId = serviceId,
                PriceAtTimeBam = prices[serviceId]
            });
        }

        // 7. Status, time and the medical record
        appointment.Status = AppointmentStatus.Completed;
        appointment.CompletedAtUtc = nowUtc;
        appointment.MedicalRecord = new MedicalRecordEntity
        {
            Findings = request.Findings.Trim(),
            Therapy = string.IsNullOrWhiteSpace(request.Therapy) ? null : request.Therapy.Trim()
        };

        // 8. Discount of the patient's loyalty tier at this moment.
        //    A patient without a loyalty account (shouldn't exist) gets no discount.
        var tier = await ctx.LoyaltyAccounts
            .Where(x => x.PatientId == appointment.PatientId)
            .Select(x => new { x.Tier.DiscountPercent, x.Tier.Name })
            .FirstOrDefaultAsync(ct);

        var discountPercent = tier?.DiscountPercent ?? 0m;

        // 9. Invoice from all service rows: the booked one and the ones added above.
        var amounts = InvoiceCalculator.Calculate(
            appointment.Services.Select(x => x.PriceAtTimeBam).ToList(),
            discountPercent: discountPercent);

        appointment.Invoice = new InvoiceEntity
        {
            SubtotalBam = amounts.SubtotalBam,
            DiscountBam = amounts.DiscountBam,
            TotalBam = amounts.TotalBam,
            CurrencyCode = InvoiceEntity.BaseCurrencyCode,
            AmountInCurrency = amounts.TotalBam,
            RateToBam = 1m,
            DiscountPercent = discountPercent,
            LoyaltyTierName = tier?.Name,
            Status = InvoiceStatus.Unpaid,
            IssuedAtUtc = nowUtc
        };

        // 10. Appointment, new services, the record and the invoice in one SaveChangesAsync = one transaction.
        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Unique index on MedicalRecords or Invoices (AppointmentId):
            // the same appointment was completed at the same moment by another request.
            throw new MarketConflictException("Termin je već završen.");
        }
    }
}
