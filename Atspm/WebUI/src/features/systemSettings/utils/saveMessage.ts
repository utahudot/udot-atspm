/** When a saved override takes effect, as the page says it wherever saving comes up. */
export const OVERRIDES_APPLY_NOTE =
  'Overrides apply the next time each job runs.'

/**
 * The message for a save where some changes didn't go through.
 * Refused changes show their reason on their own rows. A setting the server no
 * longer has leaves the page, so the message names it.
 */
export const describeSaveFailure = ({
  savedCount,
  refusedCount,
  missingLabels,
}: {
  savedCount: number
  refusedCount: number
  missingLabels: string[]
}) =>
  [
    savedCount === 0 ? 'Nothing was saved.' : "Some changes weren't saved.",
    refusedCount > 0 ? 'See the errors on each setting.' : null,
    missingLabels.length > 0
      ? `${missingLabels.join(', ')} no longer ${missingLabels.length === 1 ? 'exists' : 'exist'}.`
      : null,
  ]
    .filter(Boolean)
    .join(' ')
