import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import {
  HostActionRequest,
  ProjectSandboxConfiguration,
  SandboxRequest,
} from './project-sandbox.models';

/** A project's host actions, sandboxes and messages to them; the API allows only the administrator. */
@Injectable({ providedIn: 'root' })
export class ProjectSandboxService {
  private readonly http = inject(HttpClient);

  get(projectId: string): Observable<ProjectSandboxConfiguration> {
    return this.http.get<ProjectSandboxConfiguration>(this.path(projectId));
  }

  /** Sets the project's coordinator or replaces it; its sandboxes keep running under the new one. */
  setCoordinator(projectId: string, coordinatorAgentId: string): Observable<void> {
    return this.http.post<void>(`${this.path(projectId)}/configuration`, { coordinatorAgentId });
  }

  setAutoCreate(projectId: string, enabled: boolean): Observable<void> {
    return this.http.put<void>(`${this.path(projectId)}/auto-create`, { enabled });
  }

  addAction(projectId: string, action: HostActionRequest): Observable<string> {
    return this.http
      .post<{ actionId: string }>(`${this.path(projectId)}/actions`, action)
      .pipe(map(result => result.actionId));
  }

  updateAction(projectId: string, actionId: string, action: HostActionRequest): Observable<void> {
    return this.http.put<void>(`${this.path(projectId)}/actions/${encodeURIComponent(actionId)}`, action);
  }

  removeAction(projectId: string, actionId: string): Observable<void> {
    return this.http.delete<void>(`${this.path(projectId)}/actions/${encodeURIComponent(actionId)}`);
  }

  addSandbox(projectId: string, sandbox: SandboxRequest): Observable<string> {
    return this.http
      .post<{ sandboxId: string }>(this.path(projectId), sandbox)
      .pipe(map(result => result.sandboxId));
  }

  updateSandbox(projectId: string, sandboxId: string, sandbox: SandboxRequest): Observable<void> {
    return this.http.put<void>(
      `${this.path(projectId)}/${encodeURIComponent(sandboxId)}`,
      sandbox,
    );
  }

  removeSandbox(projectId: string, sandboxId: string): Observable<void> {
    return this.http.delete<void>(`${this.path(projectId)}/${encodeURIComponent(sandboxId)}`);
  }

  /** Without a thread the sandbox starts a new one; with one, the text continues that thread. */
  sendMessage(projectId: string, sandboxId: string, text: string, threadId: string | null): Observable<void> {
    return this.http
      .post<unknown>(`${this.path(projectId)}/${encodeURIComponent(sandboxId)}/messages`, {
        threadId,
        text: text.trim(),
      })
      .pipe(map(() => undefined));
  }

  private path(projectId: string): string {
    return `/api/projects/${encodeURIComponent(projectId)}/sandboxes`;
  }
}
