/**
 * Limits of a dentist rating (#28).
 * The same as DentistRatingEntity.Constraints on the backend
 * (UpsertDentistRatingCommandValidator). If they change, change them in both places.
 */
export const DENTIST_RATING_CONSTRAINTS = {
  scoreMin: 1,
  scoreMax: 5,
  commentMaxLength: 1000,
} as const;
