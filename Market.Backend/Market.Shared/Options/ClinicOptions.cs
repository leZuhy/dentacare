using System.ComponentModel.DataAnnotations;

namespace Market.Shared.Options;

/// <summary>
/// "Clinic" section: settings of the clinic itself.
/// </summary>
public sealed class ClinicOptions
{
    public const string SectionName = "Clinic";

    /// <summary>
    /// IANA time zone of the clinic, e.g. "Europe/Sarajevo".
    /// Working hours are in this zone; appointments are stored in UTC.
    /// </summary>
    [Required]
    public string TimeZoneId { get; init; } = string.Empty;
    /// <summary>
    /// How many days ahead a patient can book an appointment (e.g. 60).
    /// Free slots after that day are not shown either.
    /// </summary>
    [Range(1, 365)]
    public int MaxBookingDaysAhead { get; init; }

    /// <summary>
    /// Minimum number of hours before the start when an appointment can still be cancelled (e.g. 24).
    /// </summary>
    [Range(1, 168)]
    public int CancellationMinHoursBefore { get; init; }

    /// <summary>
    /// Currencies a patient can pay an invoice in, e.g. ["BAM", "EUR"].
    /// Each must exist and be enabled in the Currencies table.
    /// </summary>
    [MinLength(1)]
    public string[] PaymentCurrencies { get; init; } = [];
}