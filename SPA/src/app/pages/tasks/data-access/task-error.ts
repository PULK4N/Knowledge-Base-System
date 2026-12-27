import { HttpErrorResponse } from '@angular/common/http';
import { toCommandErrorMessage } from '../../../core/http/load-state';

const REASON_STATUSES = [400, 404, 409];

/** The reason the tasks API sends as plain text, for example that the previous run is still active. */
export function taskErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 403) return 'Only an administrator can manage tasks and schedules.';
    if (REASON_STATUSES.includes(error.status) && typeof error.error === 'string' && error.error.trim()) {
      return error.error.trim();
    }
  }
  return toCommandErrorMessage(error);
}
