import { Agent } from '../../administration/data-access/agents.models';
import {
  ProjectPermission,
  ProjectPermissions,
} from '../data-access/project-permissions.models';

export interface PermissionRow {
  readonly agent: Agent;
  readonly grantedIds: ReadonlySet<string>;
}

export interface PermissionsView {
  /** Sorted by key, A to Z. */
  readonly permissions: readonly ProjectPermission[];
  /** Every agent, by display name; agents without grants have an empty set. */
  readonly rows: readonly PermissionRow[];
}

export function buildPermissionsView(
  agents: readonly Agent[],
  projectPermissions: ProjectPermissions,
): PermissionsView {
  const grants = new Map(
    projectPermissions.users.map(user => [user.userId.toLowerCase(), new Set(user.permissionIds)]),
  );

  return {
    permissions: [...projectPermissions.permissions].sort((first, second) =>
      first.key.localeCompare(second.key),
    ),
    rows: [...agents]
      .sort((first, second) => first.displayName.localeCompare(second.displayName))
      .map(agent => ({
        agent,
        grantedIds: grants.get(agent.id.toLowerCase()) ?? new Set<string>(),
      })),
  };
}

/** A reason the key cannot be added, or null when it can. Keys are unique per project, ignoring case. */
export function permissionKeyError(
  key: string,
  permissions: readonly ProjectPermission[],
): string | null {
  const trimmed = key.trim();
  if (!trimmed) return 'A permission needs a key.';

  return permissions.some(permission => permission.key.toLowerCase() === trimmed.toLowerCase())
    ? `The project already has the permission '${trimmed}'.`
    : null;
}

/** Adds the permission when it is missing, removes it when it is there. */
export function togglePermission(
  grantedIds: ReadonlySet<string>,
  permissionId: string,
): ReadonlySet<string> {
  const next = new Set(grantedIds);
  if (!next.delete(permissionId)) next.add(permissionId);
  return next;
}

/** Granted IDs in the order the permissions are shown, so a save sends a stable list. */
export function grantedInOrder(
  grantedIds: ReadonlySet<string>,
  permissions: readonly ProjectPermission[],
): readonly string[] {
  return permissions.map(permission => permission.id).filter(id => grantedIds.has(id));
}
