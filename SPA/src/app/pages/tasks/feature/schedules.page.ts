import { AsyncPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Observable, catchError, map, of, startWith, switchMap } from 'rxjs';
import { LoadState } from '../../../core/http/load-state';
import { ListControlsComponent } from '../../../shared/list-controls/list-controls.component';
import { PaginationComponent } from '../../../shared/pagination/pagination.component';
import {
  SCHEDULE_STATUSES,
  ScheduleSearchRequest,
  ScheduleSearchResult,
} from '../data-access/schedule.models';
import { ScheduleService } from '../data-access/schedule.service';
import { taskErrorMessage } from '../data-access/task-error';
import { scheduleText } from '../ui/schedule-text';
import { TasksTabsComponent } from '../ui/tasks-tabs.component';
import { TaskListRoute, projectFilterOptions, projectName } from './task-list-route';
import { TASK_PAGE_SIZES } from './task-list-state';

/** Every schedule with its next time, last changed first. */
@Component({
  selector: 'app-schedules-page',
  imports: [
    AsyncPipe,
    DatePipe,
    ListControlsComponent,
    PaginationComponent,
    RouterLink,
    TasksTabsComponent,
  ],
  providers: [TaskListRoute],
  templateUrl: './schedules.page.html',
  styleUrls: ['../../../shared/list-state/directory.css', './task-directory.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SchedulesPage {
  private readonly schedules = inject(ScheduleService);
  protected readonly list = inject(TaskListRoute);

  protected readonly pageSizes = TASK_PAGE_SIZES;
  protected readonly statuses = SCHEDULE_STATUSES;
  protected readonly scheduleText = scheduleText;
  protected readonly projectName = projectName;
  protected readonly projectFilterOptions = projectFilterOptions;

  protected readonly vm$ = this.list.request$.pipe(
    switchMap(request => this.load(request).pipe(map(state => ({ request, state })))),
  );

  private load(request: ScheduleSearchRequest): Observable<LoadState<ScheduleSearchResult>> {
    return this.schedules.watchSearch(request).pipe(
      map(data => ({ status: 'success', data }) as const),
      startWith({ status: 'loading' } as const),
      catchError(error => of({ status: 'error', message: taskErrorMessage(error) } as const)),
    );
  }
}
