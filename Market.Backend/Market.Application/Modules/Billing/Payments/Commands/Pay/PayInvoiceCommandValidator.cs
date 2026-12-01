using Market.Shared.Options;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Billing.Payments.Commands.Pay;

public sealed class PayInvoiceCommandValidator : AbstractValidator<PayInvoiceCommand>
{
    public PayInvoiceCommandValidator(IOptions<ClinicOptions> clinicOptions)
    {
        var allowedCurrencies = clinicOptions.Value.PaymentCurrencies;

        RuleFor(x => x.CurrencyCode)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Valuta je obavezna.")
            .Must(code => allowedCurrencies.Contains(code.Trim(), StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Placanje je moguce samo u valutama: {string.Join(", ", allowedCurrencies)}.");
    }
}
