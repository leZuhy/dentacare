/** Same limits as ClinicSettingsEntity.Constraints on the backend. */
export const CLINIC_SETTINGS_CONSTRAINTS = {
  cancellationHoursMin: 1,
  cancellationHoursMax: 168,
} as const;
