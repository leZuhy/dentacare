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

        // Somebody else's invoice gives the same 404 as a missing one.
        return await ctx.Invoices
            .AsNoTracking()
            .Where(x => x.AppointmentId == request.AppointmentId)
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
                Items = x.Appointment.Services
                    .OrderBy(s => s.Id)
                    .Select(s => new GetAppointmentInvoiceQueryItemDto
                    {
                        PriceBam = s.PriceAtTimeBam,
                        ServiceName = s.DentalService.Name
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new MarketNotFoundException("Racun nije pronaden.");
    }
}
