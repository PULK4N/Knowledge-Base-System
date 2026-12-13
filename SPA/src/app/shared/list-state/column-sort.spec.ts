import { nextDirection } from './column-sort';

describe('directory column sorting', () => {
  it('reverses the current column and starts names and counts in their natural order', () => {
    const current = { sortBy: 'UpdatedAt', sortDirection: 'Descending' } as const;
    expect(nextDirection(current, 'UpdatedAt')).toBe('Ascending');
    expect(nextDirection({ ...current, sortDirection: 'Ascending' }, 'UpdatedAt')).toBe('Descending');
    expect(nextDirection(current, 'Name')).toBe('Ascending');
    expect(nextDirection(current, 'PromptCount')).toBe('Descending');
  });
});
