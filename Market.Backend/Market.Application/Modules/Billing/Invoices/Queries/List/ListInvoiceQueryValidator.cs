using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Invoices.Queries.List;

public sealed class ListInvoiceQueryValidator : AbstractValidator<ListInvoiceQuery>
{
    public ListInvoiceQueryValidator()
    {
        RuleFor(x => x.Status)
            .Must(x => x is InvoiceStatus.Paid or InvoiceStatus.Refunded)
            .WithMessage("Status mora biti placen ili vracen.")
            .When(x => x.Status.HasValue);

        RuleFor(x => x.Search)
            .MaximumLength(MarketUserEntity.Constraints.FirstnameMaxLength)
            .WithMessage($"Pretraga moze imati najvise {MarketUserEntity.Constraints.FirstnameMaxLength} karaktera.");
    }
}
