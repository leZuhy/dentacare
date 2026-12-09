using Market.Domain.Entities.Billing;

namespace Market.Application.Modules.Dashboard.Common;

/// <summary>
/// One payment or refund, only what the revenue chart needs.
/// </summary>
public sealed record PaymentPoint(DateTime PaidAtUtc, PaymentType Type, decimal AmountBam);