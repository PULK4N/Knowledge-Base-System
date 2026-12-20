import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { ToolCallCleanupResult, ToolCallCutoff } from './tool-call-cleanup.models';
import { ToolCallCleanupService } from './tool-call-cleanup.service';

describe('ToolCallCleanupService', () => {
  const cutoff: ToolCallCutoff = {
    label: '01.11.2026',
    before: '2026-10-31T23:00:00.000Z',
  };
  let service: ToolCallCleanupService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ToolCallCleanupService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('downloads the export as a blob with the cutoff and its label', async () => {
    const file = new Blob(['zip']);
    const resultPromise = firstValueFrom(service.export(cutoff));

    const request = http.expectOne(
      candidate => candidate.url === '/api/administration/tool-calls/export',
    );
    expect(request.request.method).toBe('GET');
    expect(request.request.responseType).toBe('blob');
    expect(request.request.params.get('before')).toBe(cutoff.before);
    expect(request.request.params.get('label')).toBe('01.11.2026');
    request.flush(file);

    await expect(resultPromise).resolves.toBe(file);
  });

  it('deletes with the cutoff and returns the counts', async () => {
    const result: ToolCallCleanupResult = {
      deletedEvents: 3,
      deletedToolCallEntries: 2,
      deletedOutboxRows: 7,
      freedBytes: 4096,
    };
    const resultPromise = firstValueFrom(service.delete(cutoff));

    const request = http.expectOne(
      candidate => candidate.url === '/api/administration/tool-calls',
    );
    expect(request.request.method).toBe('DELETE');
    expect(request.request.params.get('before')).toBe(cutoff.before);
    request.flush(result);

    await expect(resultPromise).resolves.toEqual(result);
  });

  it('names the file after the EU date', () => {
    expect(ToolCallCleanupService.fileName(cutoff)).toBe(
      'tool-calls-before-01.11.2026.zip',
    );
  });
});
