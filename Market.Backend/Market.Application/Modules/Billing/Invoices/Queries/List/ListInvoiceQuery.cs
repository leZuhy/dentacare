using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Queries.List;

/// <summary>
/// Paid and refunded invoices for the admin, newest first.
/// Query string: ?status=Paid&amp;search=amra&amp;paging.page=1&amp;paging.pageSize=10
/// </summary>
public sealed class ListInvoiceQuery : BasePagedQuery<ListInvoiceQueryDto>
{
    public InvoiceStatus? Status { get; init; }
    public string? Search { get; init; }
}
