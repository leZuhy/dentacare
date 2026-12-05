using System.ComponentModel.DataAnnotations;

namespace Market.Shared.Options;

/// <summary>
/// "Stripe" section: card payment through Stripe Checkout (test mode).
/// SecretKey comes only from user-secrets or an environment variable, never from appsettings*.json.
/// </summary>
public sealed class StripeOptions
{
    public const string SectionName = "Stripe";

    /// <summary>Placeholder in SuccessUrl and CancelUrl; the backend replaces it with the appointment id.</summary>
    public const string AppointmentIdPlaceholder = "{APPOINTMENT_ID}";

    /// <summary>
    /// Secret API key (sk_test_...). Not checked on startup, so tests run without it;
    /// it is checked when a card payment starts.
    /// </summary>
    public string SecretKey { get; init; } = string.Empty;

    /// <summary>
    /// Where Stripe sends the patient after a successful payment, e.g.
    /// "http://localhost:4200/client/appointments/{APPOINTMENT_ID}/stripe-return?session_id={CHECKOUT_SESSION_ID}".
    /// Stripe replaces {CHECKOUT_SESSION_ID} itself.
    /// </summary>
    [Required]
    public string SuccessUrl { get; init; } = string.Empty;

    /// <summary>
    /// Where Stripe sends the patient when they cancel the payment, e.g.
    /// "http://localhost:4200/client/appointments/{APPOINTMENT_ID}?payment=cancelled".
    /// </summary>
    [Required]
    public string CancelUrl { get; init; } = string.Empty;
}