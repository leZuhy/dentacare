using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Queries.GetAppointmentInvoice;

public sealed class GetAppointmentInvoiceQueryHandler(IAppDbContext ctx,
    IAppCurrentUser currentUser) : IRequestHandler<GetAppointmentInvoiceQuery, GetAppointmentInvoiceQueryDto>
{
    public async Task<GetAppointmentInvoiceQueryDto> Handle(GetAppointmentInvoiceQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var isAdmin = currentUser.IsAdmin;

        // Global filters are off so a deleted dentist doesn't hide the invoice;
        // deleted rows of our own records are excluded by hand.
        // Somebody else's invoice gives the same 404 as a missing one.
        return await ctx.Invoices
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(x => x.AppointmentId == request.AppointmentId
                && !x.IsDeleted
                && !x.Appointment.IsDeleted
                && !x.Appointment.Patient.IsDeleted)
            .Where(x => isAdmin
                || x.Appointment.Patient.UserId == userId
                || x.Appointment.Dentist.UserId == userId)
            .Select(x => new GetAppointmentInvoiceQueryDto
            {
                Id = x.Id,
                AppointmentId = x.AppointmentId,
                IssuedAtUtc = x.IssuedAtUtc,
                Status = x.Status,
                SubtotalBam = x.SubtotalBam,
                DiscountBam = x.DiscountBam,
                DiscountPercent = x.DiscountPercent,
                LoyaltyTierName = x.LoyaltyTierName,
                TotalBam = x.TotalBam,
                CurrencyCode = x.CurrencyCode,
                AmountInCurrency = x.AmountInCurrency,
                RateToBam = x.RateToBam,
                RateValidFromUtc = x.RateValidFromUtc,
                HasStripeSession = x.Status == InvoiceStatus.Unpaid && x.StripeSessionId != null,
                Items = x.Appointment.Services
                    .Where(s => !s.IsDeleted)
                    .OrderBy(s => s.Id)
                    .Select(s => new GetAppointmentInvoiceQueryItemDto
                    {
                        PriceBam = s.PriceAtTimeBam,
                        ServiceName = s.DentalService.Name
                    })
                    .ToList(),

                Payment = x.Payments
                    .Where(p => p.Type == PaymentType.Payment && !p.IsDeleted)
                    .Select(p => new GetAppointmentInvoiceQueryPaymentDto
                    {
                       CurrencyCode = p.CurrencyCode,
                       Amount = p.Amount,
                       AmountBam = p.AmountBam,
                       RateToBam = p.RateToBam,
                       RateValidFromUtc = p.RateValidFromUtc,
                       PaidAtUtc = p.PaidAtUtc,
                       PointsAwarded = p.PointsAwarded
                    })
                    .FirstOrDefault(),
                Refund = x.Payments
                    .Where(p => p.Type == PaymentType.Refund && !p.IsDeleted)
                    .Select(p => new GetAppointmentInvoiceQueryRefundDto
                    {
                        CurrencyCode = p.CurrencyCode,
                        Amount = p.Amount,
                        RefundedAtUtc = p.PaidAtUtc,
                        PointsReversed = -p.PointsAwarded
                    })
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Racun nije pronaden.");
    }
}
