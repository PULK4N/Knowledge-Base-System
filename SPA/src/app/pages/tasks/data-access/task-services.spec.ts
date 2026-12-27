import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Schedule, ScheduleSearchResult } from './schedule.models';
import { ScheduleService } from './schedule.service';
import { SequenceSearchResult } from './sequence.models';
import { SequenceService } from './sequence.service';

const schedule: Schedule = {
  id: 's1', revision: 4, name: 'Nightly', projectId: 'p1', status: 'Enabled', cron: '0 7 * * *', timeZone: 'UTC',
  runAt: null, upcoming: [], updatedAt: '2027-01-04T07:00:00Z', lastRun: null, lastTaskId: null,
  steps: [{ agents: [{ sandboxId: 'b1', agentId: 'a1', prompt: 'Go', includeEarlierResults: false }], scripts: [] }],
};
const page = <T>(items: readonly T[]) => ({
  items, page: 1, pageSize: 10, totalCount: items.length, totalPages: 1, hasPreviousPage: false, hasNextPage: false,
});

describe('task services', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  it('asks for one page of running sequences and refreshes it', () => {
    const seen: SequenceSearchResult[] = [];
    const watching = TestBed.inject(SequenceService)
      .watchSearch({ page: 2, pageSize: 25, search: 'night', projectId: 'p1', completed: false })
      .subscribe(result => seen.push(result));
    const url = '/api/agent-tasks/sequences?page=2&pageSize=25&completed=false&search=night&projectId=p1';
    vi.advanceTimersByTime(0);
    http.expectOne(url).flush(page([]));
    vi.advanceTimersByTime(10_000);
    http.expectOne(url).flush(page([]));
    watching.unsubscribe();
    expect(seen[0].items).toEqual([]);
  });

  it('starts a sequence and returns its task ID', async () => {
    const request = { projectId: 'p1', name: '', steps: schedule.steps };
    const started = firstValueFrom(TestBed.inject(SequenceService).start(request));
    const post = http.expectOne({ method: 'POST', url: '/api/agent-tasks/sequences' });
    expect(post.request.body).toEqual(request);
    post.flush('t1');
    expect(await started).toBe('t1');
  });

  it('keeps the steps of a loaded schedule when a list without steps arrives', () => {
    const service = TestBed.inject(ScheduleService);
    let shown: Schedule | undefined;
    let listed: ScheduleSearchResult | undefined;
    const watching = service.watch('s1').subscribe(value => (shown = value));
    vi.advanceTimersByTime(0);
    http.expectOne('/api/schedules/s1').flush(schedule);
    const listing = service
      .watchSearch({ page: 1, pageSize: 10, search: '', projectId: '', status: 'Enabled' })
      .subscribe(value => (listed = value));
    vi.advanceTimersByTime(0);
    http.expectOne('/api/schedules?page=1&pageSize=10&status=Enabled')
      .flush(page([{ ...schedule, name: 'Renamed', steps: [] }]));
    watching.unsubscribe();
    listing.unsubscribe();
    expect(listed?.items[0].name).toBe('Renamed');
    expect(shown).toEqual({ ...schedule, name: 'Renamed' });
  });

  it.each([
    ['pause', 'POST', '/api/schedules/s1/pause?revision=4'],
    ['resume', 'POST', '/api/schedules/s1/resume?revision=4'],
    ['cancel', 'DELETE', '/api/schedules/s1?revision=4'],
    ['runNow', 'POST', '/api/schedules/s1/runs?revision=4'],
  ] as const)('%s sends the revision and reads the schedule again', async (action, method, url) => {
    const changed = firstValueFrom(TestBed.inject(ScheduleService)[action](schedule));
    http.expectOne({ method, url }).flush({});
    http.expectOne({ method: 'GET', url: '/api/schedules/s1' }).flush({ ...schedule, revision: 5 });
    expect((await changed).revision).toBe(5);
  });

  it('creates, updates and previews', () => {
    const service = TestBed.inject(ScheduleService);
    const input = { name: 'N', projectId: 'p1', cron: '0 7 * * *', timeZone: 'UTC', runAt: null, steps: [] };
    service.create(input).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/schedules' }).request.body).toEqual(input);
    service.update('s1', 4, input).subscribe();
    http.expectOne({ method: 'PUT', url: '/api/schedules/s1?revision=4' });
    service.preview('0 7 * * *', 'Etc/GMT+2').subscribe();
    const preview = http.expectOne(request => request.url === '/api/schedules/preview').request;
    expect(new URL(preview.urlWithParams, 'http://x').searchParams.get('timeZone')).toBe('Etc/GMT+2');
  });
});
