import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ProjectPermissions } from './project-permissions.models';

/** A project's own permissions and their grants; the API allows only the administrator. */
@Injectable({ providedIn: 'root' })
export class ProjectPermissionsService {
  private readonly http = inject(HttpClient);

  get(projectId: string): Observable<ProjectPermissions> {
    return this.http.get<ProjectPermissions>(this.path(projectId));
  }

  /** Returns the new permission's ID. */
  add(projectId: string, key: string): Observable<string> {
    return this.http
      .post<{ permissionId: string }>(this.path(projectId), { key: key.trim() })
      .pipe(map(result => result.permissionId));
  }

  remove(projectId: string, permissionId: string): Observable<void> {
    return this.http.delete<void>(`${this.path(projectId)}/${encodeURIComponent(permissionId)}`);
  }

  /** Replaces the agent's permissions on the project; an empty list removes them all. */
  setUserPermissions(
    projectId: string,
    userId: string,
    permissionIds: readonly string[],
  ): Observable<void> {
    return this.http.put<void>(`${this.path(projectId)}/users/${encodeURIComponent(userId)}`, {
      permissionIds,
    });
  }

  private path(projectId: string): string {
    return `/api/projects/${encodeURIComponent(projectId)}/permissions`;
  }
}
