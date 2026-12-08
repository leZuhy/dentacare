using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Queries.ListMy;

public sealed class ListMyInvoiceQueryHandler(
    IAppDbContext ctx,
    IAppCurrentUser currentUser)
    : IRequestHandler<ListMyInvoiceQuery, PageResult<ListMyInvoiceQueryDto>>
{
    public async Task<PageResult<ListMyInvoiceQueryDto>> Handle(ListMyInvoiceQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var q = ctx.Invoices
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(x => !x.IsDeleted
                && !x.Appointment.IsDeleted
                && !x.Appointment.Patient.IsDeleted
                && x.Appointment.Patient.UserId == userId);

        if (request.Status is not null)
            q = q.Where(x => x.Status == request.Status);

        var projectedQuery = q
            .OrderByDescending(x => x.IssuedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListMyInvoiceQueryDto
            {
                InvoiceId = x.Id,
                AppointmentId = x.AppointmentId,
                VisitStartUtc = x.Appointment.StartUtc,
                DentistFullName = x.Appointment.Dentist.User.Firstname + " " + x.Appointment.Dentist.User.Lastname,
                TotalBam = x.TotalBam,
                CurrencyCode = x.CurrencyCode,
                AmountInCurrency = x.AmountInCurrency,
                Status = x.Status
            });

        return await PageResult<ListMyInvoiceQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
