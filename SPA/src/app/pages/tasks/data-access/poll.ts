import { EMPTY, Observable, catchError, exhaustMap, throwError, timer } from 'rxjs';

/**
 * Loads now and again after every period, skipping a turn while a request is still running.
 * Only a failed first load is reported; a later failure keeps the data already shown and tries again.
 */
export function poll<T>(load: () => Observable<T>, periodMs: number): Observable<T> {
  return timer(0, periodMs).pipe(
    exhaustMap(attempt =>
      load().pipe(catchError(error => (attempt === 0 ? throwError(() => error) : EMPTY))),
    ),
  );
}
