import { ParamMap } from '@angular/router';
import {
  ListQueryParams,
  omitDefault,
  omitEmpty,
  readAllowedInteger,
  readAllowedValue,
  readPositiveInteger,
} from '../../../shared/list-state/list-route-state';
import { SCHEDULE_STATUSES, ScheduleSearchRequest, ScheduleStatus } from '../data-access/schedule.models';

export const TASK_PAGE_SIZES = [10, 25, 50] as const;
const DEFAULT_PAGE_SIZE = 10;
const MAXIMUM_OFFSET = 100_000;
const MAXIMUM_SEARCH_LENGTH = 500;
const GUID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** The URL state of the task lists; only the schedule list has a status filter. */
export type TaskListRequest = ScheduleSearchRequest;

export function parseTaskListRequest(params: ParamMap): TaskListRequest {
  const pageSize = readAllowedInteger(params, 'pageSize', TASK_PAGE_SIZES, DEFAULT_PAGE_SIZE);
  const page = readPositiveInteger(params, 'page', 1);

  return {
    page: (page - 1) * pageSize <= MAXIMUM_OFFSET ? page : 1,
    pageSize,
    search: (params.get('search')?.trim() ?? '').slice(0, MAXIMUM_SEARCH_LENGTH),
    projectId: readProjectId(params),
    status: readAllowedValue<ScheduleStatus | ''>(params, 'status', ['', ...SCHEDULE_STATUSES], ''),
  };
}

export function readProjectId(params: ParamMap): string {
  const projectId = params.get('projectId')?.trim() ?? '';
  return GUID_PATTERN.test(projectId) ? projectId : '';
}

export function taskListQueryParams(request: TaskListRequest): ListQueryParams {
  return {
    page: omitDefault(request.page, 1),
    pageSize: omitDefault(request.pageSize, DEFAULT_PAGE_SIZE),
    search: omitEmpty(request.search),
    projectId: omitEmpty(request.projectId),
    status: omitEmpty(request.status),
  };
}

export function equalTaskListRequest(left: TaskListRequest, right: TaskListRequest): boolean {
  return (
    left.page === right.page &&
    left.pageSize === right.pageSize &&
    left.search === right.search &&
    left.projectId === right.projectId &&
    left.status === right.status
  );
}
