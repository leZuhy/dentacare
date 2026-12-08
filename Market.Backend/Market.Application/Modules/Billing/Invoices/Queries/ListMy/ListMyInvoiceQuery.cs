using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Queries.ListMy;

/// <summary>
/// Invoices of the logged-in patient's own appointments, newest first.
/// Query string: ?status=Unpaid&amp;paging.page=1&amp;paging.pageSize=10
/// </summary>
public sealed class ListMyInvoiceQuery : BasePagedQuery<ListMyInvoiceQueryDto>
{
    public InvoiceStatus? Status { get; init; }
}
