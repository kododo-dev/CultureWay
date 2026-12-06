/** A cleared cell with a read-only default (.resx) means that default: the store value goes and the default comes back. */
export const effectiveValue = (value: string, externalDefault: string | undefined) =>
  value.trim() === '' && externalDefault !== undefined ? externalDefault : value;

/**
 * Whether a cell has no translation. An inherited value (from a parent language or the neutral .resx file) does not
 * count: the language still misses its own one.
 */
export const isMissingValue = (value: string, externalDefault: string | undefined) =>
  effectiveValue(value, externalDefault).trim() === '';

/**
 * The inherited value a cell shows as a hint: only when the cell is empty and the language has no read-only default
 * of its own, as that default would be shown instead.
 */
export const inheritedHint = (value: string, externalDefault: string | undefined, inherited: string | undefined) =>
  inherited !== undefined && isMissingValue(value, externalDefault) ? inherited : undefined;

/** What saving sends for one key and language. */
export type PairChange = 'none' | 'save' | 'delete';

/**
 * The change of one pair: `before` is the value shown when the translations were loaded (the store's value, or the
 * read-only default without one; `null` when there was neither, also when the value was only inherited), `value`
 * what the cell holds now. A cleared cell removes the store's value, also a blank one kept over a default, so the
 * change can always be saved. An empty cell over an inherited value is a missing translation, not a change; typing
 * the inherited text saves it as the language's own.
 */
export function pairChange(before: string | null, value: string, externalDefault: string | undefined): PairChange {
  if (effectiveValue(value, externalDefault) === (before ?? '')) return 'none';
  if (value.trim() !== '') return 'save';
  return before !== null ? 'delete' : 'none';
}
