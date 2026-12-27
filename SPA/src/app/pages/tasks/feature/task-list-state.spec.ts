import { convertToParamMap } from '@angular/router';
import { parseTaskListRequest, taskListQueryParams } from './task-list-state';

const projectId = '01a24b64-5da6-718a-beea-539c044d741d';

describe('task list state', () => {
  it('reads valid filters and writes them back without defaults', () => {
    const params = { page: '3', pageSize: '25', search: ' night ', projectId, status: 'Paused' };
    const request = parseTaskListRequest(convertToParamMap(params));
    expect(request).toEqual({ page: 3, pageSize: 25, search: 'night', projectId, status: 'Paused' });
    expect(taskListQueryParams({ ...request, page: 1, status: '' })).toEqual({
      page: null, pageSize: 25, search: 'night', projectId, status: null,
    });
  });

  it('ignores values the API would refuse', () => {
    const params = { page: '-1', pageSize: '7', projectId: 'x', status: 'Broken' };
    expect(parseTaskListRequest(convertToParamMap(params))).toEqual({
      page: 1, pageSize: 10, search: '', projectId: '', status: '',
    });
  });
});
