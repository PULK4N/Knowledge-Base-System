import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { TaskTree } from './task.models';

/** Reads agent task assignments for the Sessions page. */
@Injectable({ providedIn: 'root' })
export class TaskService {
  private readonly http = inject(HttpClient);

  /** The whole assignment, by its root task ID. */
  getTree(rootTaskId: string): Observable<TaskTree> {
    return this.http.get<TaskTree>(`/api/agent-tasks/${encodeURIComponent(rootTaskId)}`);
  }
}
