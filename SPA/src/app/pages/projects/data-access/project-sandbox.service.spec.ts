import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { ProjectSandboxConfiguration, Sandbox } from './project-sandbox.models';
import { ProjectSandboxService } from './project-sandbox.service';

const projectId = 'pppppppp-0000-0000-0000-000000000000';
const path = `/api/projects/${projectId}/sandboxes`;
const sandbox: Sandbox = { id: 's1', agentId: 'a1', agentCli: 'Codex', repositoryPath: '/repo' };

const configuration = (id: string, sandboxes: readonly Sandbox[]): ProjectSandboxConfiguration => ({
  projectId: id,
  projectName: `Project ${id}`,
  autoCreateSandboxes: true,
  repositoryPaths: ['/repo'],
  actions: [],
  sandboxes,
});

describe('ProjectSandboxService', () => {
  let service: ProjectSandboxService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ProjectSandboxService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('returns the ID of an added action', async () => {
    const result = firstValueFrom(
      service.addAction(projectId, {
        name: 'build', description: '', argsSchema: '{}', luaScript: 'function build() end',
        permissionId: 'run', weight: 'Heavy', timeoutMinutes: 30, timeoutSeconds: 0,
        autoCompact: true, interrupt: true, toolResponse: '', resultMessage: '',
      }),
    );
    const request = http.expectOne(`${path}/actions`);

    expect(request.request.method).toBe('POST');
    expect(request.request.body.weight).toBe('Heavy');
    expect(request.request.body.interrupt).toBe(true);
    request.flush({ actionId: 'action-1' });

    await expect(result).resolves.toBe('action-1');
  });

  it('creates, updates and removes a sandbox on the collection and item routes', async () => {
    const { id, ...draft } = sandbox;
    const created = firstValueFrom(service.addSandbox(projectId, draft));
    const post = http.expectOne({ method: 'POST', url: path });
    expect(post.request.body).toEqual(draft);
    post.flush({ sandboxId: id });
    await expect(created).resolves.toBe(id);

    const updated = firstValueFrom(service.updateSandbox(projectId, id, draft));
    const put = http.expectOne({ method: 'PUT', url: `${path}/${id}` });
    expect(put.request.body).toEqual(draft);
    put.flush(null);
    await updated;

    const removed = firstValueFrom(service.removeSandbox(projectId, id));
    http.expectOne({ method: 'DELETE', url: `${path}/${id}` }).flush(null);
    await removed;
  });

  it('sends a message with its thread and trimmed text', async () => {
    const result = firstValueFrom(service.sendMessage(projectId, 's1', '  build it ', 'thread-1'));
    const request = http.expectOne(`${path}/s1/messages`);

    expect(request.request.body).toEqual({ threadId: 'thread-1', text: 'build it' });
    request.flush({ messageId: 'm1' });

    await expect(result).resolves.toBeUndefined();
  });

  it('lists the sandboxes of every project', async () => {
    const result = firstValueFrom(service.listTargets());
    http
      .expectOne(request => request.url === '/api/policies/projects')
      .flush({ items: [{ projectId: 'p1' }, { projectId: 'p2' }] });
    http.expectOne('/api/projects/p1/sandboxes').flush(configuration('p1', [sandbox]));
    http.expectOne('/api/projects/p2/sandboxes').flush(configuration('p2', []));

    await expect(result).resolves.toEqual([{ projectId: 'p1', projectName: 'Project p1', sandbox }]);
  });
});
