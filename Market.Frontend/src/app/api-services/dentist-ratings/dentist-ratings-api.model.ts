import { BasePagedQuery } from '../../core/models/paging/base-paged-query';
import { PageResult } from '../../core/models/paging/page-result';

// === COMMANDS (WRITE) ===

/**
 * Body of PUT api/appointments/{id}/rating (Patient only).
 * Corresponds to: UpsertDentistRatingCommand.cs (AppointmentId comes from the route)
 */
export interface UpsertDentistRatingCommand {
  /** 1–5 (DENTIST_RATING_CONSTRAINTS) */
  score: number;
  /** up to 1000 characters; null = no comment */
  comment: string | null;
}

// === QUERIES (READ) ===

/**
 * Response of GET api/appointments/{id}/rating
 * Corresponds to: GetDentistRatingByAppointmentQueryDto.cs
 */
export interface GetDentistRatingByAppointmentQueryDto {
  id: number;
  appointmentId: number;
  score: number;
  comment: string | null;
  /** UTC string */
  createdAtUtc: string;
  /** UTC string; null = never changed */
  modifiedAtUtc: string | null;
}

/**
 * Query parameters for GET api/ratings/my (Dentist only)
 * Corresponds to: ListMyDentistRatingsQuery.cs
 */
export class ListMyDentistRatingsRequest extends BasePagedQuery {}

/**
 * One rating in GET api/ratings/my
 * Corresponds to: ListMyDentistRatingsQueryItemDto.cs
 */
export interface ListMyDentistRatingsQueryItemDto {
  id: number;
  appointmentId: number;
  /** UTC string */
  appointmentStartUtc: string;
  score: number;
  comment: string | null;
  createdAtUtc: string;
  modifiedAtUtc: string | null;
  patientFirstname: string;
  patientLastname: string;
}

/**
 * Response of GET api/ratings/my: NOT a PageResult, but a wrapper around one.
 * Corresponds to: ListMyDentistRatingsQueryDto.cs
 * averageRating and ratingCount are for ALL ratings of the dentist, not only this page.
 */
export interface ListMyDentistRatingsQueryDto {
  /** rounded to 1 decimal; null = no ratings yet */
  averageRating: number | null;
  ratingCount: number;
  ratings: PageResult<ListMyDentistRatingsQueryItemDto>;
}
