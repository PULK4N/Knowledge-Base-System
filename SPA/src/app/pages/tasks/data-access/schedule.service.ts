import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, filter, ignoreElements, map, merge, switchMap, tap } from 'rxjs';
import { EntityStore, PagedResult } from '../../../core/store/entity-store.service';
import { poll } from './poll';
import {
  Schedule,
  ScheduleInput,
  ScheduleRunsResult,
  ScheduleSearchRequest,
  ScheduleSearchResult,
  ScheduleSummary,
} from './schedule.models';

const SCHEDULE_ENTITY_TYPE = 'task-schedule';
/** The scheduler looks for due schedules every 15 seconds. */
const SCHEDULE_REFRESH_MS = 15_000;

function isDetailed(schedule: ScheduleSummary | undefined): schedule is Schedule {
  return !!schedule && 'steps' in schedule;
}

/** The API sends an empty step list in summaries; without it a cached schedule keeps its steps. */
function toSummary({ steps: _steps, ...summary }: Schedule): ScheduleSummary {
  return summary;
}

/** Manages scheduled agent sequences; the API allows only the administrator. */
@Injectable({ providedIn: 'root' })
export class ScheduleService {
  private readonly http = inject(HttpClient);
  private readonly store = inject(EntityStore);
  private readonly path = '/api/schedules';

  /** The cached page first, then the page from the API, refreshed while it is watched. */
  watchSearch(request: ScheduleSearchRequest): Observable<ScheduleSearchResult> {
    const queryKey = JSON.stringify({ entityType: SCHEDULE_ENTITY_TYPE, ...request });
    let params = new HttpParams().set('page', request.page).set('pageSize', request.pageSize);
    if (request.search) params = params.set('search', request.search);
    if (request.projectId) params = params.set('projectId', request.projectId);
    if (request.status) params = params.set('status', request.status);

    const cached$ = this.store
      .search$<ScheduleSummary>(queryKey)
      .pipe(filter((result): result is ScheduleSearchResult => result !== undefined));
    const refresh = () =>
      this.http.get<PagedResult<Schedule>>(this.path, { params }).pipe(
        map((result): ScheduleSearchResult => ({ ...result, items: result.items.map(toSummary) })),
        tap(result => this.store.replaceSearch(queryKey, SCHEDULE_ENTITY_TYPE, result)),
      );
    return merge(cached$, poll(refresh, SCHEDULE_REFRESH_MS).pipe(ignoreElements()));
  }

  /** The cached schedule with its steps first, then the one from the API, refreshed while it is watched. */
  watch(scheduleId: string): Observable<Schedule> {
    return merge(
      this.store.entity$<ScheduleSummary>(SCHEDULE_ENTITY_TYPE, scheduleId).pipe(filter(isDetailed)),
      poll(() => this.get(scheduleId), SCHEDULE_REFRESH_MS).pipe(ignoreElements()),
    );
  }

  get(scheduleId: string): Observable<Schedule> {
    return this.http
      .get<Schedule>(this.schedulePath(scheduleId))
      .pipe(tap(schedule => this.store.upsert(SCHEDULE_ENTITY_TYPE, schedule)));
  }

  runs(scheduleId: string, page: number, pageSize: number): Observable<ScheduleRunsResult> {
    return this.http.get<ScheduleRunsResult>(`${this.schedulePath(scheduleId)}/runs`, {
      params: { page, pageSize },
    });
  }

  /** The next three times of a cron expression. */
  preview(cron: string, timeZone: string): Observable<readonly string[]> {
    return this.http.get<readonly string[]>(`${this.path}/preview`, { params: { cron, timeZone } });
  }

  create(input: ScheduleInput): Observable<Schedule> {
    return this.http
      .post<Schedule>(this.path, input)
      .pipe(tap(schedule => this.store.upsert(SCHEDULE_ENTITY_TYPE, schedule)));
  }

  update(scheduleId: string, revision: number, input: ScheduleInput): Observable<Schedule> {
    return this.http
      .put<Schedule>(this.schedulePath(scheduleId), input, { params: { revision } })
      .pipe(tap(schedule => this.store.upsert(SCHEDULE_ENTITY_TYPE, schedule)));
  }

  pause(schedule: ScheduleSummary): Observable<Schedule> {
    return this.change(schedule, 'POST', '/pause');
  }

  resume(schedule: ScheduleSummary): Observable<Schedule> {
    return this.change(schedule, 'POST', '/resume');
  }

  /** Ends the schedule. Its history and the tasks it started stay. */
  cancel(schedule: ScheduleSummary): Observable<Schedule> {
    return this.change(schedule, 'DELETE', '');
  }

  /** Starts the sequence now and leaves the next scheduled time unchanged. */
  runNow(schedule: ScheduleSummary): Observable<Schedule> {
    return this.change(schedule, 'POST', '/runs');
  }

  /** Every change moves the revision and its answer has no steps, so the schedule is read again. */
  private change(schedule: ScheduleSummary, method: 'POST' | 'DELETE', action: string): Observable<Schedule> {
    return this.http
      .request(method, `${this.schedulePath(schedule.id)}${action}`, {
        params: { revision: schedule.revision },
      })
      .pipe(switchMap(() => this.get(schedule.id)));
  }

  private schedulePath(scheduleId: string): string {
    return `${this.path}/${encodeURIComponent(scheduleId)}`;
  }
}
