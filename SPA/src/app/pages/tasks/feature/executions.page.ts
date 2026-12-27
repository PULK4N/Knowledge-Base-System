import { AsyncPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Observable, catchError, combineLatest, map, of, startWith, switchMap } from 'rxjs';
import { LoadState } from '../../../core/http/load-state';
import { ListControlsComponent } from '../../../shared/list-controls/list-controls.component';
import { PaginationComponent } from '../../../shared/pagination/pagination.component';
import { SequenceSearchRequest, SequenceSearchResult } from '../data-access/sequence.models';
import { SequenceService } from '../data-access/sequence.service';
import { taskErrorMessage } from '../data-access/task-error';
import { TasksTabsComponent } from '../ui/tasks-tabs.component';
import { TaskListRoute, projectFilterOptions, projectName } from './task-list-route';
import { TASK_PAGE_SIZES } from './task-list-state';

/** The running sequences, or the completed ones on the History tab; the route's `completed` data decides. */
@Component({
  selector: 'app-executions-page',
  imports: [
    AsyncPipe,
    DatePipe,
    ListControlsComponent,
    PaginationComponent,
    RouterLink,
    TasksTabsComponent,
  ],
  providers: [TaskListRoute],
  templateUrl: './executions.page.html',
  styleUrls: ['../../../shared/list-state/directory.css', './task-directory.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExecutionsPage {
  private readonly sequences = inject(SequenceService);
  protected readonly list = inject(TaskListRoute);

  protected readonly pageSizes = TASK_PAGE_SIZES;
  protected readonly projectName = projectName;
  protected readonly projectFilterOptions = projectFilterOptions;

  private readonly completed$ = inject(ActivatedRoute).data.pipe(map(data => data['completed'] === true));

  protected readonly vm$ = combineLatest([this.list.request$, this.completed$]).pipe(
    switchMap(([request, completed]) => {
      const { page, pageSize, search, projectId } = request;
      return this.load({ page, pageSize, search, projectId, completed }).pipe(
        map(state => ({ request, completed, state })),
      );
    }),
  );

  private load(request: SequenceSearchRequest): Observable<LoadState<SequenceSearchResult>> {
    return this.sequences.watchSearch(request).pipe(
      map(data => ({ status: 'success', data }) as const),
      startWith({ status: 'loading' } as const),
      catchError(error => of({ status: 'error', message: taskErrorMessage(error) } as const)),
    );
  }
}
