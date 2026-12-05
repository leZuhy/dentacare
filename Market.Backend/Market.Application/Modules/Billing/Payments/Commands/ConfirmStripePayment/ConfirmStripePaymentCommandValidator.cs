using Market.Domain.Entities.Billing;

namespace Market.Application.Modules.Billing.Payments.Commands.ConfirmStripePayment;

public sealed class ConfirmStripePaymentCommandValidator : AbstractValidator<ConfirmStripePaymentCommand>
{
    public ConfirmStripePaymentCommandValidator()
    {
        RuleFor(x => x.SessionId)
            .NotEmpty()
            .WithMessage("Sesija plaćanja je obavezna.")
            .MaximumLength(PaymentEntity.Constraints.ProviderReferenceMaxLength)
            .WithMessage($"Sesija plaćanja može imati najviše {PaymentEntity.Constraints.ProviderReferenceMaxLength} znakova.");
    }
}