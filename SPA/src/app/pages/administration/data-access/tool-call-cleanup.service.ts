import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ToolCallCleanupResult, ToolCallCutoff } from './tool-call-cleanup.models';

@Injectable({ providedIn: 'root' })
export class ToolCallCleanupService {
  private readonly http = inject(HttpClient);
  private readonly controllerPath = '/api/administration/tool-calls';

  /** The zip with every tool call event before the cutoff. */
  export(cutoff: ToolCallCutoff): Observable<Blob> {
    return this.http.get(`${this.controllerPath}/export`, {
      params: { before: cutoff.before, label: cutoff.label },
      responseType: 'blob',
    });
  }

  delete(cutoff: ToolCallCutoff): Observable<ToolCallCleanupResult> {
    return this.http.delete<ToolCallCleanupResult>(this.controllerPath, {
      params: { before: cutoff.before },
    });
  }

  static fileName(cutoff: ToolCallCutoff): string {
    return `tool-calls-before-${cutoff.label}.zip`;
  }
}
