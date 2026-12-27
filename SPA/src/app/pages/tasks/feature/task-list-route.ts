import { Injectable, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Observable, catchError, distinctUntilChanged, map, of, shareReplay, startWith } from 'rxjs';
import { ListControlOption } from '../../../shared/list-controls/list-controls.component';
import { PolicyService } from '../../policies/data-access/policy.service';
import {
  TaskListRequest,
  equalTaskListRequest,
  parseTaskListRequest,
  taskListQueryParams,
} from './task-list-state';

const ALL_PROJECTS: ListControlOption = { value: '', label: 'All projects' };

/** The filters a task list keeps in its URL. Provide it in the list page, so it reads that page's route. */
@Injectable()
export class TaskListRoute {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly request$: Observable<TaskListRequest> = this.route.queryParamMap.pipe(
    map(parseTaskListRequest),
    distinctUntilChanged(equalTaskListRequest),
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  /** The project filter; the lists work without the project names. */
  readonly projects$: Observable<readonly ListControlOption[]> = inject(PolicyService)
    .searchProjects({ page: 1, pageSize: 100, search: '' })
    .pipe(
      map(result => [
        ALL_PROJECTS,
        ...result.items.map(project => ({ value: project.id, label: project.name })),
      ]),
      catchError(() => of([ALL_PROJECTS])),
      startWith([ALL_PROJECTS]),
      shareReplay({ bufferSize: 1, refCount: true }),
    );

  /** Every change except a page change returns to the first page. */
  change(request: TaskListRequest, change: Partial<TaskListRequest>): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: taskListQueryParams({ ...request, page: 1, ...change }),
      replaceUrl: change.search !== undefined,
    });
  }
}

export function projectName(projects: readonly ListControlOption[], projectId: string): string {
  return projects.find(project => project.value === projectId)?.label ?? 'Unknown project';
}

/** Keeps the filter selected when its project is not in the list. */
export function projectFilterOptions(
  projects: readonly ListControlOption[],
  projectId: string,
): readonly ListControlOption[] {
  return !projectId || projects.some(project => project.value === projectId)
    ? projects
    : [...projects, { value: projectId, label: `Project ${projectId.slice(0, 8)}` }];
}
