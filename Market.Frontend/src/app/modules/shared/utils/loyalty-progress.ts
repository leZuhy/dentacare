/**
 * Progress (0–100 %) from the start of the current loyalty tier to the next tier.
 * Returns null on the highest tier (pointsToNextTier = null): no progress bar is shown.
 *
 * Example: Silver starts at 500, the patient has 1000 points and needs 500 more for Gold
 *   → (1000 - 500) / (1000 - 500 + 500) = 500 / 1000 = 50 %.
 */
export function loyaltyProgressPercent(
  pointsBalance: number,
  currentTierMinPoints: number,
  pointsToNextTier: number | null
): number | null {
  if (pointsToNextTier === null) {
    return null;
  }

  const earnedInTier = pointsBalance - currentTierMinPoints;
  const tierWidth = earnedInTier + pointsToNextTier;
  if (tierWidth <= 0) {
    return 0;
  }

  const percent = (earnedInTier / tierWidth) * 100;
  return Math.min(100, Math.max(0, percent));
}
