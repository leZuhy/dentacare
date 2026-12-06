namespace Market.Domain.Entities.Billing;

/// <summary>
/// Payment state of an invoice. Paid is set by payment (#22).
/// </summary>
public enum InvoiceStatus
{
    Unpaid = 1,
    Paid = 2,
    Refunded = 3
}