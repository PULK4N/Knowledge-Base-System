import { Requirement } from '../data-access/feature.models';
import { sortRequirementsByLabel } from './specification-requirement-sort';

function requirement(label: string): Requirement {
  return {
    id: label,
    label,
    type: 'Functional',
    number: 1,
    description: '',
    externalId: label,
    source: '',
    comment: '',
  };
}

describe('sortRequirementsByLabel', () => {
  const requirements = ['FR10', 'fr2', 'FR-3', 'FR1'].map(requirement);

  it.each([
    ['Ascending', ['FR-3', 'FR1', 'fr2', 'FR10']],
    ['Descending', ['FR10', 'fr2', 'FR1', 'FR-3']],
  ] as const)('sorts labels %s with numbers by value', (direction, expected) => {
    expect(sortRequirementsByLabel(requirements, direction).map(item => item.label)).toEqual(expected);
  });

  it('does not change the given list', () => {
    sortRequirementsByLabel(requirements, 'Ascending');
    expect(requirements.map(item => item.label)).toEqual(['FR10', 'fr2', 'FR-3', 'FR1']);
  });
});
