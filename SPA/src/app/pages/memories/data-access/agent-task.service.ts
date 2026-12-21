import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AgentTaskTree } from './agent-task.models';

/** Reads agent task assignments for the Sessions page. */
@Injectable({ providedIn: 'root' })
export class AgentTaskService {
  private readonly http = inject(HttpClient);

  /** The whole assignment, by its root task ID. */
  getTree(rootTaskId: string): Observable<AgentTaskTree> {
    return this.http.get<AgentTaskTree>(`/api/agent-tasks/${encodeURIComponent(rootTaskId)}`);
  }
}
