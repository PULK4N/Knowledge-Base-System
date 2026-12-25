import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import {
  HostActionRequest,
  ProjectSandboxConfiguration,
  RunnerSandbox,
  SandboxMessageSent,
  SandboxRequest,
  SandboxTarget,
} from './project-sandbox.models';

/** A project's host actions, sandboxes and messages to them; the API allows only the administrator. */
@Injectable({ providedIn: 'root' })
export class ProjectSandboxService {
  private readonly http = inject(HttpClient);

  get(projectId: string): Observable<ProjectSandboxConfiguration> {
    return this.http.get<ProjectSandboxConfiguration>(this.path(projectId));
  }

  /** The sandboxes of every project with auto-create on, which are the ones that take direct messages. */
  managedTargets(): Observable<readonly SandboxTarget[]> {
    return this.http.get<readonly RunnerSandbox[]>('/api/sandbox/runner/sandboxes').pipe(
      map(sandboxes =>
        sandboxes.map(({ projectId, projectName, sandboxId, agentId, agentCli, repositoryPath }) => ({
          projectId,
          projectName,
          sandbox: { id: sandboxId, agentId, agentCli, repositoryPath },
        })),
      ),
    );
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

  /**
   * Without a thread the sandbox starts a new session; with one, the text joins its running turn or starts
   * the next one. `interrupt` stops the running turn before the text is sent.
   */
  sendMessage(
    projectId: string,
    sandboxId: string,
    text: string,
    threadId: string | null,
    interrupt: boolean,
  ): Observable<SandboxMessageSent> {
    return this.http.post<SandboxMessageSent>(
      `${this.path(projectId)}/${encodeURIComponent(sandboxId)}/messages`,
      { threadId, text: text.trim(), interrupt },
    );
  }

  stopSession(projectId: string, sandboxId: string, threadId: string): Observable<void> {
    return this.http.post<void>(
      `${this.path(projectId)}/${encodeURIComponent(sandboxId)}/sessions/${encodeURIComponent(threadId)}/stop`,
      null,
    );
  }

  private path(projectId: string): string {
    return `/api/projects/${encodeURIComponent(projectId)}/sandboxes`;
  }
}
