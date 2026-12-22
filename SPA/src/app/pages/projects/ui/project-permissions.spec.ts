import { Agent } from '../../administration/data-access/agents.models';
import {
  buildPermissionsView,
  grantedInOrder,
  permissionKeyError,
  togglePermission,
} from './project-permissions';

const agent = (id: string, displayName: string): Agent => ({
  id,
  userName: displayName.toLowerCase(),
  displayName,
  model: '',
  reasoning: '',
  isAdministrator: false,
  permissions: [],
});

const run = { id: 'run', key: 'reviews.run' };
const read = { id: 'read', key: 'reviews.read' };

describe('buildPermissionsView', () => {
  it('lists every agent by name with its grants and sorts permissions by key', () => {
    const view = buildPermissionsView([agent('B', 'Codex'), agent('a', 'Claude')], {
      permissions: [run, read],
      users: [{ userId: 'b', permissionIds: ['run'] }],
    });

    expect(view.permissions).toEqual([read, run]);
    expect(view.rows.map(row => [row.agent.displayName, [...row.grantedIds]])).toEqual([
      ['Claude', []],
      ['Codex', ['run']],
    ]);
  });
});

describe('permissionKeyError', () => {
  it.each([
    ['reviews.write', null],
    ['  ', 'A permission needs a key.'],
    [' Reviews.RUN ', "The project already has the permission 'Reviews.RUN'."],
  ])('checks %j', (key, expected) => {
    expect(permissionKeyError(key, [run, read])).toBe(expected);
  });
});

describe('togglePermission', () => {
  it('adds a missing permission and removes a present one without changing the input', () => {
    const granted = new Set(['run']);

    expect([...togglePermission(granted, 'read')]).toEqual(['run', 'read']);
    expect([...togglePermission(granted, 'run')]).toEqual([]);
    expect([...granted]).toEqual(['run']);
  });
});

describe('grantedInOrder', () => {
  it('keeps the order of the shown permissions and drops unknown IDs', () => {
    expect(grantedInOrder(new Set(['run', 'gone', 'read']), [read, run])).toEqual(['read', 'run']);
  });
});
