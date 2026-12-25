import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Sandbox } from './project-sandbox.models';
import { ProjectSandboxService } from './project-sandbox.service';

const projectId = 'pppppppp-0000-0000-0000-000000000000';
const path = `/api/projects/${projectId}/sandboxes`;
const sandbox: Sandbox = { id: 's1', agentId: 'a1', agentCli: 'Codex', repositoryPath: '/repo' };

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

  it('creates the configuration with a single coordinator', async () => {
    const created = firstValueFrom(service.setCoordinator(projectId, 'a1'));
    const post = http.expectOne({ method: 'POST', url: `${path}/configuration` });
    expect(post.request.body).toEqual({ coordinatorAgentId: 'a1' });
    post.flush(null);
    await created;
  });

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
    const { id, agentId, ...draft } = sandbox;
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
    const result = firstValueFrom(service.sendMessage(projectId, 's1', '  build it ', 'thread-1', true));
    const request = http.expectOne(`${path}/s1/messages`);

    expect(request.request.body).toEqual({ threadId: 'thread-1', text: 'build it', interrupt: true });
    request.flush({ sessionId: 'memory-1', error: null });

    await expect(result).resolves.toEqual({ sessionId: 'memory-1', error: null });
  });

  it('lists the managed sandboxes of every project as message targets', async () => {
    const result = firstValueFrom(service.managedTargets());
    const { id: sandboxId, ...rest } = sandbox;
    http.expectOne('/api/sandbox/runner/sandboxes').flush([
      { projectId, projectName: 'KB', sandboxId, ...rest, agentIds: [], agentModels: {} },
    ]);

    await expect(result).resolves.toEqual([{ projectId, projectName: 'KB', sandbox }]);
  });

  it('stops the turn of a session', async () => {
    const result = firstValueFrom(service.stopSession(projectId, 's1', 'thread-1'));
    http.expectOne({ method: 'POST', url: `${path}/s1/sessions/thread-1/stop` }).flush(null);

    await result;
  });
});
