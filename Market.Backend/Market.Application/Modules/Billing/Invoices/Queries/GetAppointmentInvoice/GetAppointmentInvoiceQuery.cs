using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Queries.GetAppointmentInvoice;

public sealed class GetAppointmentInvoiceQuery : IRequest<GetAppointmentInvoiceQueryDto>
{
    public int AppointmentId { get; set; }
}
