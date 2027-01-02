import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LuaHook } from '../data-access/lua-hooks.models';
import { LuaHooksPage } from './lua-hooks.page';

const hook: LuaHook = {
  id: 'hook-1', name: 'Slack', eventName: 'AgentTaskCompleted', script: 'function run() end',
  isEnabled: true, updatedAt: '2027-01-02T00:00:00Z', testEvent: '{"id": "saved"}', testState: '',
};

describe('LuaHooksPage', () => {
  let fixture: ComponentFixture<LuaHooksPage>;
  let http: HttpTestingController;
  let page: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    fixture = TestBed.createComponent(LuaHooksPage);
    http = TestBed.inject(HttpTestingController);
    page = fixture.nativeElement;
    fixture.detectChanges();
    const { script, testEvent, testState, ...item } = hook;
    http.expectOne('/api/lua-hooks').flush([item]);
    http.expectOne('/api/lua-hooks/events').flush([
      { family: 'AgentTaskCompleted', stateMachineId: 'agent-task', versions: ['AgentTaskCompletedV1'] },
    ]);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  it('creates a hook and shows why the API refused it', () => {
    click('+ Create hook');
    expect([...page.querySelectorAll('option')].map(option => option.value))
      .toEqual(['AgentTaskCompleted', 'AgentTaskCompletedV1']);
    click('Save hook');
    expect(page.textContent).toContain('Enter a name.');

    type('[formcontrolname=name]', ' Discord ');
    type('[formcontrolname=eventName]', 'AgentTaskCompletedV1');
    type('[formcontrolname=script]', 'x');
    click('Save hook');
    const request = http.expectOne({ url: '/api/lua-hooks', method: 'POST' });
    expect(request.request.body).toEqual(
      { name: 'Discord', eventName: 'AgentTaskCompletedV1', script: 'x', isEnabled: true });
    request.flush({ message: 'The script does not compile.' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(page.querySelector('[role=alert]')?.textContent).toContain('The script does not compile.');
    expect(page.querySelector<HTMLTextAreaElement>('[formcontrolname=script]')?.value).toBe('x');
  });

  it('runs the script as typed with custom values and shows its log', () => {
    click('Edit');
    http.expectOne('/api/lua-hooks/hook-1').flush(hook);
    fixture.detectChanges();
    type('[formcontrolname=script]', 'changed');
    type('[formcontrolname=event]', '{');
    expect(button('Run test').disabled).toBe(true);
    type('[formcontrolname=event]', '{"id": "x"}');
    click('Run test');

    const request = http.expectOne('/api/lua-hooks/test');
    expect(request.request.body).toEqual({ script: 'changed', event: { id: 'x' }, state: {} });
    request.flush({ succeeded: false, error: 'boom', durationMs: 12, log: [{ level: 'info', message: 'started' }] });
    fixture.detectChanges();

    expect(page.textContent).toContain('Failed in 12 ms');
    expect(page.textContent).toContain('boom');
    expect(page.querySelector('.test-log')?.textContent).toContain('started');
    expect(page.querySelector<HTMLTextAreaElement>('[formcontrolname=script]')?.value).toBe('changed');
  });

  it('keeps test data only when asked, without touching the script being edited', () => {
    click('+ Create hook');
    expect(button('Save test data').disabled).toBe(true);
    click('Edit');
    http.expectOne('/api/lua-hooks/hook-1').flush(hook);
    fixture.detectChanges();
    expect(page.querySelector<HTMLTextAreaElement>('[formcontrolname=event]')?.value).toBe(hook.testEvent);

    type('[formcontrolname=script]', 'unsaved');
    type('[formcontrolname=state]', '{"Open": true}');
    click('Save test data');
    const request = http.expectOne({ url: '/api/lua-hooks/hook-1/test-data', method: 'PUT' });
    expect(request.request.body).toEqual({ testEvent: hook.testEvent, testState: '{"Open": true}' });
    request.flush({ ...hook, testState: '{"Open": true}' });
    fixture.detectChanges();
    expect(page.textContent).toContain('Test data saved.');
    expect(page.querySelector<HTMLTextAreaElement>('[formcontrolname=script]')?.value).toBe('unsaved');

    type('[formcontrolname=state]', '{}');
    expect(page.textContent).not.toContain('Test data saved.');
  });

  it('turns a hook off and deletes it after a confirm', () => {
    click('On');
    http.expectOne('/api/lua-hooks/hook-1/disable').flush({ ...hook, isEnabled: false });
    fixture.detectChanges();
    expect(button('Off').getAttribute('aria-checked')).toBe('false');

    click('Delete');
    click('Confirm');
    http.expectOne({ url: '/api/lua-hooks/hook-1', method: 'DELETE' }).flush(hook);
    fixture.detectChanges();
    expect(page.textContent).toContain('No hooks yet.');
  });

  function button(text: string): HTMLButtonElement {
    return [...page.querySelectorAll('button')].find(item => item.textContent?.trim() === text)!;
  }

  function click(text: string): void {
    button(text).click();
    fixture.detectChanges();
  }

  function type(selector: string, value: string): void {
    const field = page.querySelector<HTMLInputElement>(selector)!;
    field.value = value;
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }
});
