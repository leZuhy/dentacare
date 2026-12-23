/** GET api/clinic-settings */
export interface GetClinicSettingsQueryDto {
  /** an appointment can be cancelled or moved at least this many hours before the start */
  cancellationMinHoursBefore: number;
}

/** PUT api/clinic-settings (Admin only) */
export interface UpdateClinicSettingsCommand {
  cancellationMinHoursBefore: number;
}
