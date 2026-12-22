import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom, take, toArray } from 'rxjs';
import { Agent } from './agents.models';
import { AgentsService } from './agents.service';

const codex: Agent = {
  id: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa',
  userName: 'codex',
  displayName: 'Codex',
  isAdministrator: false,
  permissions: ['memory.write'],
  model: '',
  reasoning: '',
};

const claude: Agent = {
  id: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb',
  userName: 'claude',
  displayName: 'Claude',
  isAdministrator: true,
  permissions: [],
  model: 'gpt-6.1-sol',
  reasoning: 'high',
};

describe('AgentsService', () => {
  let service: AgentsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AgentsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads the graph and sends only the edited agent’s choices at the loaded revision', async () => {
    const read = firstValueFrom(service.hierarchy());
    http.expectOne({ method: 'GET', url: '/api/agents/hierarchy' })
      .flush({ revision: 3, allowedDelegations: {} });
    const saved = firstValueFrom(service.setDelegations(codex.id, [claude.id], (await read).revision));
    const request = http.expectOne({ method: 'PUT', url: `/api/agents/${codex.id}/delegations` });
    expect(request.request.body).toEqual({ children: [claude.id], expectedRevision: 3 });
    const updated = { revision: 4, allowedDelegations: { [codex.id]: [claude.id] } };
    request.flush(updated);
    await expect(saved).resolves.toEqual(updated);
  });

  it('loads the agents and serves them from the cache next time', async () => {
    const agentsPromise = firstValueFrom(service.watchAll());
    const request = http.expectOne('/api/agents');

    expect(request.request.method).toBe('GET');
    request.flush([codex, claude]);

    await expect(agentsPromise).resolves.toEqual([codex, claude]);

    await expect(firstValueFrom(service.watchAll())).resolves.toEqual([codex, claude]);
  });

  it('creates an agent with trimmed names, then reloads the list', async () => {
    const createdPromise = firstValueFrom(
      service.create({
        userName: ' codex ',
        displayName: '  ',
        isAdministrator: false,
        permissions: ['memory.write'],
        model: '',
        reasoning: '',
      }),
    );
    const create = http.expectOne('/api/agents');

    expect(create.request.method).toBe('POST');
    expect(create.request.body).toEqual({
      userName: 'codex',
      displayName: null,
      isAdministrator: false,
      permissions: ['memory.write'],
      model: '',
      reasoning: '',
    });
    create.flush(codex);
    const reload = http.expectOne('/api/agents');
    expect(reload.request.method).toBe('GET');
    reload.flush([codex, claude]);

    await expect(createdPromise).resolves.toEqual(codex);
  });

  it('renames the agent, sets its permissions and model and updates the cached agent in the list', async () => {
    const listPromise = firstValueFrom(service.watchAll().pipe(take(2), toArray()));
    http.expectOne('/api/agents').flush([codex]);

    const updatedPromise = firstValueFrom(
      service.update(codex.id, {
        userName: ' codex-cli ',
        displayName: ' ',
        isAdministrator: false,
        permissions: ['skills.read'],
        model: ' gpt-6.1-luna ',
        reasoning: ' high ',
      }),
    );
    const request = http.expectOne(`/api/agents/${codex.id}`);

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      userName: 'codex-cli',
      displayName: null,
      isAdministrator: false,
      permissions: ['skills.read'],
      model: 'gpt-6.1-luna',
      reasoning: 'high',
    });
    const updated = {
      ...codex, userName: 'codex-cli', displayName: 'codex-cli', permissions: ['skills.read'],
      model: 'gpt-6.1-luna', reasoning: 'high',
    };
    request.flush(updated);

    await expect(updatedPromise).resolves.toEqual(updated);
    await expect(listPromise).resolves.toEqual([[codex], [updated]]);
  });

  it('sets permissions and updates the cached agent in the list', async () => {
    const listPromise = firstValueFrom(service.watchAll().pipe(take(2), toArray()));
    http.expectOne('/api/agents').flush([codex]);

    const updatedPromise = firstValueFrom(
      service.setPermissions(codex.id, {
        isAdministrator: true,
        permissions: ['skills.read'],
      }),
    );
    const request = http.expectOne(`/api/agents/${codex.id}/permissions`);

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      isAdministrator: true,
      permissions: ['skills.read'],
    });
    const updated = { ...codex, isAdministrator: true, permissions: ['skills.read'] };
    request.flush(updated);

    await expect(updatedPromise).resolves.toEqual(updated);
    await expect(listPromise).resolves.toEqual([[codex], [updated]]);
  });

  it('posts a session key request and returns the key', async () => {
    const resultPromise = firstValueFrom(service.generateSessionKey(codex.id));
    const request = http.expectOne(`/api/agents/${codex.id}/session-keys`);

    expect(request.request.method).toBe('POST');
    request.flush({ sessionKey: 'secret-key' });

    await expect(resultPromise).resolves.toBe('secret-key');
  });
  it('deletes an agent and drops it from the cached list', async () => {
    const agentsPromise = firstValueFrom(service.watchAll());
    http.expectOne('/api/agents').flush([codex, claude]);
    await agentsPromise;

    const deleted = firstValueFrom(service.delete(codex.id), { defaultValue: undefined });
    const request = http.expectOne(`/api/agents/${codex.id}`);

    expect(request.request.method).toBe('DELETE');
    request.flush(null, { status: 204, statusText: 'No Content' });
    await deleted;

    await expect(firstValueFrom(service.watchAll())).resolves.toEqual([claude]);
  });
});
