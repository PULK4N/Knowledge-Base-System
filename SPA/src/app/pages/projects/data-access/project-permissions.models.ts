export interface ProjectPermission {
  readonly id: string;
  /** The text shown on the tag, for example `reviews.run`. */
  readonly key: string;
}

export interface ProjectUserPermissions {
  readonly userId: string;
  readonly permissionIds: readonly string[];
}

export interface ProjectPermissions {
  readonly permissions: readonly ProjectPermission[];
  /** Only agents that have, or had, permissions on the project. */
  readonly users: readonly ProjectUserPermissions[];
}
