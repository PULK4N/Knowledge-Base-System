import { HttpErrorResponse } from '@angular/common/http';
import { taskErrorMessage } from './task-error';

describe('taskErrorMessage', () => {
  it.each([
    [409, 'The schedule changed. Refresh and try again.', 'The schedule changed. Refresh and try again.'],
    [400, ' The previous run is still active. ', 'The previous run is still active.'],
    [403, { title: 'Forbidden' }, 'Only an administrator can manage tasks and schedules.'],
  ])('explains status %i', (status, error, expected) => {
    expect(taskErrorMessage(new HttpErrorResponse({ status, error }))).toBe(expected);
  });

  it('does not show the text of a server failure', () => {
    const message = taskErrorMessage(new HttpErrorResponse({ status: 500, error: 'Npgsql.PostgresException at ...' }));
    expect(message).not.toContain('Npgsql');
  });
});
