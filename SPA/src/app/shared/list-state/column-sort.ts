import { ListSortDirection } from './list-state';

export function nextDirection(
  current: { sortBy: string; sortDirection: ListSortDirection },
  field: string,
): ListSortDirection {
  if (current.sortBy === field) {
    return current.sortDirection === 'Ascending' ? 'Descending' : 'Ascending';
  }
  return field === 'Name' || field === 'ToolName' ? 'Ascending' : 'Descending';
}
