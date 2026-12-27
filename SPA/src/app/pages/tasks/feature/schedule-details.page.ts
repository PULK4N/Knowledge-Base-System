import { AsyncPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  Observable,
  Subject,
  catchError,
  combineLatest,
  distinctUntilChanged,
  filter,
  map,
  of,
  shareReplay,
  startWith,
  switchMap,
} from 'rxjs';
import { LoadState } from '../../../core/http/load-state';
import { PaginationComponent } from '../../../shared/pagination/pagination.component';
import { AgentsService } from '../../administration/data-access/agents.service';
import { MutationRequest, mutationStates } from '../../projects/ui/mutation-state';
import { Schedule, ScheduleRunsResult } from '../data-access/schedule.models';
import { ScheduleService } from '../data-access/schedule.service';
import { taskErrorMessage } from '../data-access/task-error';
import { hasEnded, scheduleText } from '../ui/schedule-text';

type ScheduleAction = 'run' | 'pause' | 'resume' | 'cancel';

const RUNS_PAGE_SIZE = 10;

/** One schedule: its next times, steps and history, with run now, pause, resume, edit and cancel. */
@Component({
  selector: 'app-schedule-details-page',
  imports: [AsyncPipe, DatePipe, PaginationComponent, RouterLink],
  templateUrl: './schedule-details.page.html',
  styleUrls: ['../../projects/ui/project-pages.css', '../ui/task-details.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ScheduleDetailsPage {
  private readonly schedules = inject(ScheduleService);
  private readonly actions = new Subject<MutationRequest<ScheduleAction>>();

  protected readonly scheduleText = scheduleText;
  protected readonly hasEnded = hasEnded;
  protected readonly confirmingCancel = signal(false);
  protected readonly runsPage = signal(1);

  private readonly scheduleId$ = inject(ActivatedRoute).paramMap.pipe(
    map(params => params.get('scheduleId')),
    filter((scheduleId): scheduleId is string => scheduleId !== null),
    distinctUntilChanged(),
  );

  private readonly state$: Observable<LoadState<Schedule>> = this.scheduleId$.pipe(
    switchMap(scheduleId =>
      this.schedules.watch(scheduleId).pipe(
        map(data => ({ status: 'success', data }) as const),
        startWith({ status: 'loading' } as const),
        catchError(error => of({ status: 'error', message: taskErrorMessage(error) } as const)),
      ),
    ),
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  /** Names for the step list; an agent without a name is shown by its ID. */
  private readonly agentNames$: Observable<ReadonlyMap<string, string>> = inject(AgentsService)
    .watchAll()
    .pipe(
      map(agents => new Map(agents.map(agent => [agent.id, agent.displayName || agent.userName]))),
      catchError(() => of(new Map<string, string>())),
      startWith(new Map<string, string>()),
    );

  protected readonly vm$ = combineLatest({
    state: this.state$,
    action: mutationStates(this.actions, taskErrorMessage),
    agentNames: this.agentNames$,
  });

  /** Read again whenever the schedule changes, because every run moves its revision. */
  protected readonly runs$: Observable<LoadState<ScheduleRunsResult>> = combineLatest([
    this.state$.pipe(
      filter(state => state.status === 'success'),
      map(state => state.data),
      distinctUntilChanged((left, right) => left.id === right.id && left.revision === right.revision),
    ),
    toObservable(this.runsPage),
  ]).pipe(
    switchMap(([schedule, page]) =>
      this.schedules.runs(schedule.id, page, RUNS_PAGE_SIZE).pipe(
        map(data => ({ status: 'success', data }) as const),
        catchError(error => of({ status: 'error', message: taskErrorMessage(error) } as const)),
      ),
    ),
    startWith({ status: 'loading' } as const),
  );

  protected runNow(schedule: Schedule): void {
    this.actions.next({
      kind: 'run',
      request: this.schedules.runNow(schedule),
      done: () => this.runsPage.set(1),
    });
  }

  protected pause(schedule: Schedule): void {
    this.actions.next({ kind: 'pause', request: this.schedules.pause(schedule) });
  }

  protected resume(schedule: Schedule): void {
    this.actions.next({ kind: 'resume', request: this.schedules.resume(schedule) });
  }

  protected cancel(schedule: Schedule): void {
    this.actions.next({
      kind: 'cancel',
      request: this.schedules.cancel(schedule),
      done: () => this.confirmingCancel.set(false),
    });
  }
}
