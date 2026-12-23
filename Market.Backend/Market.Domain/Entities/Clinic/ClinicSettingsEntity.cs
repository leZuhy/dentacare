using Market.Domain.Common;

namespace Market.Domain.Entities.Clinic;

/// <summary>
/// Business settings of the clinic, changed by the admin.
/// The table always has exactly one row (created by the migration).
/// </summary>
public sealed class ClinicSettingsEntity : BaseEntity
{
    /// <summary>Id of the only row.</summary>
    public const int SingleRowId = 1;

    /// <summary>
    /// Minimum number of hours before the start when an appointment can still be cancelled or moved.
    /// </summary>
    public int CancellationMinHoursBefore { get; set; }

    public static class Constraints
    {
        public const int CancellationHoursMin = 1;
        public const int CancellationHoursMax = 168;
    }
}
