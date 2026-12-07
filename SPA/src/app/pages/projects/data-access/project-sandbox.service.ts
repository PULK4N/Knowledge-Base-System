import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, forkJoin, map, of, switchMap } from 'rxjs';
import {
  HostActionRequest,
  ProjectSandboxConfiguration,
  SandboxRequest,
  SandboxTarget,
} from './project-sandbox.models';

interface ProjectPage {
  readonly items: readonly { readonly projectId: string }[];
}

const PROJECT_PAGE_SIZE = 100;

/** A project's host actions, sandboxes and messages to them; the API allows only the administrator. */
@Injectable({ providedIn: 'root' })
export class ProjectSandboxService {
  private readonly http = inject(HttpClient);

  get(projectId: string): Observable<ProjectSandboxConfiguration> {
    return this.http.get<ProjectSandboxConfiguration>(this.path(projectId));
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
      .post<{ sandboxId: string }>(`${this.path(projectId)}/sandboxes`, sandbox)
      .pipe(map(result => result.sandboxId));
  }

  updateSandbox(projectId: string, sandboxId: string, sandbox: SandboxRequest): Observable<void> {
    return this.http.put<void>(
      `${this.path(projectId)}/sandboxes/${encodeURIComponent(sandboxId)}`,
      sandbox,
    );
  }

  removeSandbox(projectId: string, sandboxId: string): Observable<void> {
    return this.http.delete<void>(`${this.path(projectId)}/sandboxes/${encodeURIComponent(sandboxId)}`);
  }

  /** Without a thread the sandbox starts a new one; with one, the text continues that thread. */
  sendMessage(projectId: string, sandboxId: string, text: string, threadId: string | null): Observable<void> {
    return this.http
      .post<unknown>(`${this.path(projectId)}/sandboxes/${encodeURIComponent(sandboxId)}/messages`, {
        threadId,
        text: text.trim(),
      })
      .pipe(map(() => undefined));
  }

  /** Every sandbox of every project, for choosing where a message goes. */
  listTargets(): Observable<readonly SandboxTarget[]> {
    const params = new HttpParams().set('page', 1).set('pageSize', PROJECT_PAGE_SIZE);
    return this.http.get<ProjectPage>('/api/policies/projects', { params }).pipe(
      switchMap(page =>
        page.items.length === 0
          ? of([])
          : forkJoin(page.items.map(project => this.get(project.projectId))),
      ),
      map(configurations =>
        configurations.flatMap(configuration =>
          configuration.sandboxes.map(sandbox => ({
            projectId: configuration.projectId,
            projectName: configuration.projectName,
            sandbox,
          })),
        ),
      ),
    );
  }

  private path(projectId: string): string {
    return `/api/projects/${encodeURIComponent(projectId)}/sandbox`;
  }
}
