using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Queries.List;

public sealed class ListInvoiceQueryHandler(IAppDbContext ctx)
    : IRequestHandler<ListInvoiceQuery, PageResult<ListInvoiceQueryDto>>
{
    public async Task<PageResult<ListInvoiceQueryDto>> Handle(ListInvoiceQuery request, CancellationToken ct)
    {
        var q = ctx.Invoices
            .AsNoTracking()
            .Where(x => x.Status == InvoiceStatus.Paid || x.Status == InvoiceStatus.Refunded);

        if (request.Status is not null)
            q = q.Where(x => x.Status == request.Status);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLower();
            q = q.Where(x =>
            (x.Appointment.Patient.User.Firstname + " " + x.Appointment.Patient.User.Lastname)
            .ToLower().Contains(search));
        }

        var projectedQuery = q
            .OrderByDescending(x => x.IssuedAtUtc)
            .ThenByDescending(x => x.Id)
            .Select(x => new ListInvoiceQueryDto
            {
                Id = x.Id,
                AppointmentId = x.AppointmentId,
                PatientFullName = x.Appointment.Patient.User.Firstname + " " + x.Appointment.Patient.User.Lastname,
                VisitStartUtc = x.Appointment.StartUtc,
                TotalBam = x.TotalBam,
                PaymentCurrencyCode = x.Payments
                    .Where(p => p.Type == PaymentType.Payment)
                    .Select(p => p.CurrencyCode)
                    .First(),
                PaymentAmount = x.Payments
                    .Where(p => p.Type == PaymentType.Payment)
                    .Select(p => p.Amount)
                    .First(),
                Provider = x.Payments
                    .Where(p => p.Type == PaymentType.Payment)
                    .Select(p => p.Provider)
                    .First(),
                Status = x.Status
            });

        return await PageResult<ListInvoiceQueryDto>.FromQueryableAsync(projectedQuery, request.Paging, ct);
    }
}
