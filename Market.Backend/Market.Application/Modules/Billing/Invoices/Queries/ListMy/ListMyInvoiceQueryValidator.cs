namespace Market.Application.Modules.Billing.Invoices.Queries.ListMy;

public sealed class ListMyInvoiceQueryValidator : AbstractValidator<ListMyInvoiceQuery>
{
    public ListMyInvoiceQueryValidator()
    {
        RuleFor(x => x.Status)
            .IsInEnum()
            .WithMessage("Status mora biti neplaćen, plaćen ili vraćen.")
            .When(x => x.Status.HasValue);
    }
}