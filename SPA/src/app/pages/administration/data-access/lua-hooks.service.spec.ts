import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { LuaHook, LuaHookListItem } from './lua-hooks.models';
import { LuaHooksService } from './lua-hooks.service';

const item: LuaHookListItem = {
  id: 'hook-1', name: 'Slack', eventName: 'AgentTaskCompleted', isEnabled: true, updatedAt: '2027-01-02T00:00:00Z',
};
const draft = { name: 'Discord', eventName: 'AgentTaskCompletedV1', script: 'function run() end', isEnabled: false };
const created: LuaHook = {
  ...draft, id: 'hook-2', updatedAt: '2027-01-02T01:00:00Z', testEvent: '', testState: '',
};

describe('LuaHooksService', () => {
  let http: HttpTestingController;
  let service: LuaHooksService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(LuaHooksService);
  });

  afterEach(() => http.verify());

  it('keeps the list current through create, turn off, edit and delete without reloading it', () => {
    const lists: string[] = [];
    const subscription = service.watchAll().subscribe(hooks =>
      lists.push(hooks.map(hook => `${hook.name}:${hook.isEnabled}`).join(',')));
    http.expectOne({ url: '/api/lua-hooks', method: 'GET' }).flush([item]);

    service.create(draft).subscribe();
    const create = http.expectOne({ url: '/api/lua-hooks', method: 'POST' });
    expect(create.request.body).toEqual(draft);
    create.flush(created);

    service.setEnabled('hook-1', false).subscribe();
    http.expectOne({ url: '/api/lua-hooks/hook-1/disable', method: 'POST' }).flush({ ...item, isEnabled: false });

    service.update('hook-2', { ...draft, name: 'Teams' }).subscribe();
    const update = http.expectOne({ url: '/api/lua-hooks/hook-2', method: 'PUT' });
    expect(update.request.body).toEqual({ name: 'Teams', eventName: draft.eventName, script: draft.script });
    update.flush({ ...created, name: 'Teams' });

    service.delete('hook-1').subscribe();
    http.expectOne({ url: '/api/lua-hooks/hook-1', method: 'DELETE' }).flush(item);

    expect(lists).toEqual([
      'Slack:true', 'Discord:false,Slack:true', 'Discord:false,Slack:false', 'Teams:false,Slack:false', 'Teams:false',
    ]);
    subscription.unsubscribe();
  });

  it('sends the script and the custom values of a test', () => {
    const request = { script: draft.script, event: { id: 'x' }, state: {} };
    service.test(request).subscribe();
    const test = http.expectOne({ url: '/api/lua-hooks/test', method: 'POST' });
    expect(test.request.body).toEqual(request);
    test.flush({ succeeded: true, error: null, durationMs: 1, log: [] });
  });
});
