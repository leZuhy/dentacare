// === PATIENT DASHBOARD (GET api/dashboard/patient, Patient only) ===

/**
 * One appointment on the patient dashboard.
 * Corresponds to: PatientDashboardAppointmentDto.cs
 */
export interface PatientDashboardAppointmentDto {
  id: number;
  /** UTC, ends with "Z"; shown with the clinicTime pipe */
  startUtc: string;
  endUtc: string;
  dentistFullName: string;
  dentalServiceNames: string[];
}

/**
 * Loyalty state of the patient.
 * Corresponds to: PatientDashboardLoyaltyDto.cs
 */
export interface PatientDashboardLoyaltyDto {
  tierName: string;
  pointsBalance: number;
  /** MinPoints of the current tier (where the progress bar starts) */
  currentTierMinPoints: number;
  /** null on the highest tier */
  nextTierName: string | null;
  /** null on the highest tier */
  pointsToNextTier: number | null;
}

/**
 * Response of GET api/dashboard/patient
 * Corresponds to: GetPatientDashboardQueryDto.cs
 */
export interface GetPatientDashboardQueryDto {
  /** Scheduled appointments in the next 24 h, nearest first (the reminder) */
  upcomingAppointments: PatientDashboardAppointmentDto[];
  /** nearest Scheduled appointment, or null when there is none */
  nextAppointment: PatientDashboardAppointmentDto | null;
  /** null when the patient has no loyalty account */
  loyalty: PatientDashboardLoyaltyDto | null;
  unpaidInvoiceCount: number;
}

// === ADMIN DASHBOARD (GET api/dashboard/admin, Admin only) ===

/**
 * Number of appointments per status.
 * Corresponds to: AdminDashboardStatusCountsDto.cs
 */
export interface AdminDashboardStatusCountsDto {
  scheduled: number;
  cancelled: number;
  completed: number;
}

/**
 * Appointments of one local day of the clinic.
 * Corresponds to: AppointmentsByDayDto.cs
 */
export interface AppointmentsByDayDto {
  /** calendar day of the clinic, "yyyy-MM-dd" (DateOnly, not UTC: never convert it through Date) */
  date: string;
  scheduled: number;
  cancelled: number;
  completed: number;
}

/**
 * Net revenue of one local month of the clinic.
 * Corresponds to: RevenueByMonthDto.cs
 */
export interface RevenueByMonthDto {
  year: number;
  /** 1 = January */
  month: number;
  /** payments minus refunds, in KM; can be negative */
  netBam: number;
}

/**
 * Response of GET api/dashboard/admin
 * Corresponds to: GetAdminDashboardQueryDto.cs
 */
export interface GetAdminDashboardQueryDto {
  patientCount: number;
  appointmentsThisMonth: AdminDashboardStatusCountsDto;
  /** KM, can be negative (a refund without new payments) */
  netRevenueThisMonthBam: number;
  unpaidInvoiceCount: number;
  /** exactly 30 local days, oldest first, today last */
  appointmentsByDay: AppointmentsByDayDto[];
  /** exactly 6 local months, this month last */
  revenueByMonth: RevenueByMonthDto[];
}
