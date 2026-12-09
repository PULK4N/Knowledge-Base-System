import { ListSortDirection } from '../../../shared/list-state/list-state';
import { Requirement } from '../data-access/feature.models';

const collator = new Intl.Collator(undefined, { numeric: true, sensitivity: 'base' });

/** Sorts requirements by label, reading digits as numbers so FR2 comes before FR10. */
export function sortRequirementsByLabel(
  requirements: readonly Requirement[],
  direction: ListSortDirection,
): readonly Requirement[] {
  const factor = direction === 'Descending' ? -1 : 1;
  return [...requirements].sort((first, second) => factor * collator.compare(first.label, second.label));
}
