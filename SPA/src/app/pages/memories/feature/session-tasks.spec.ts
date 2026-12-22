import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, Subject, of, throwError } from 'rxjs';
import { AgentTaskTree } from '../data-access/agent-task.models';
import { AgentTaskService } from '../data-access/agent-task.service';
import { MemoryTaskRoot } from '../data-access/memory.models';
import { chooseRoot, taskRows, taskTreeError } from './session-tasks';
import { SessionTasksComponent } from './session-tasks.component';

const task = (
  taskId: string,
  memoryId: string | null,
  isCompleted: boolean,
  children: AgentTaskTree[] = [],
  notes: AgentTaskTree['notes'] = [],
): AgentTaskTree => ({ taskId, agent: `agent-${taskId}`, isCompleted, response: null, memoryId, notes, children });

const root = (rootTaskId: string, assignedAt: string, archived: boolean): MemoryTaskRoot => ({
  rootTaskId,
  assignedAt,
  archived,
});

// The coordinator's tree: two developers, one of them with a grandchild that has not started.
const tree = task('root', 'lead', false, [
  task('dev-a', 'session-a', true, [task('tester', null, false)]),
  task('dev-b', 'session-b', false, [], [{ timestamp: '2026-12-22T10:00:00Z', content: 'API checked' }]),
]);

describe('session task helpers', () => {
  it.each([
    [[root('old', '2026-12-20T10:00:00Z', true), root('new', '2026-12-21T10:00:00Z', true)], null, 'new'],
    [[root('done', '2026-12-21T10:00:00Z', true), root('active', '2026-12-20T10:00:00Z', false)], null, 'active'],
    [[root('active', '2026-12-21T10:00:00Z', false), root('old', '2026-12-20T10:00:00Z', true)], 'old', 'old'],
    [[root('active', '2026-12-21T10:00:00Z', false)], 'gone', 'active'],
    [[], null, null],
  ])('chooses the assignment from %o and choice %s', (roots, chosen, expected) => {
    expect(chooseRoot(roots, chosen)).toBe(expected);
  });

  it('lists parents before children with depth, status and the current session marked', () => {
    expect(
      taskRows(tree, 'session-b').map(row => [row.task.taskId, row.depth, row.status, row.isCurrent]),
    ).toEqual([
      ['root', 0, 'Running', false],
      ['dev-a', 1, 'Completed', false],
      ['tester', 2, 'Not started', false],
      ['dev-b', 1, 'Running', true],
    ]);
  });

  it('names a denied tree', () => {
    expect(taskTreeError(new HttpErrorResponse({ status: 403 }))).toBe('You do not have access to this task tree.');
  });
});

describe('SessionTasksComponent', () => {
  let getTree: ReturnType<typeof vi.fn<(rootTaskId: string) => Observable<AgentTaskTree>>>;

  async function render(memoryId: string, roots: readonly MemoryTaskRoot[]) {
    await TestBed.configureTestingModule({
      imports: [SessionTasksComponent],
      providers: [provideRouter([]), { provide: AgentTaskService, useValue: { getTree } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(SessionTasksComponent);
    fixture.componentRef.setInput('memoryId', memoryId);
    fixture.componentRef.setInput('roots', roots);
    await fixture.whenStable();
    return fixture;
  }

  async function open(fixture: Awaited<ReturnType<typeof render>>, index: number): Promise<HTMLElement> {
    const element = fixture.nativeElement as HTMLElement;
    const panel = element.querySelectorAll('details')[index];
    panel.open = true;
    panel.dispatchEvent(new Event('toggle'));
    await fixture.whenStable();
    fixture.detectChanges();
    return element;
  }

  beforeEach(() => {
    getTree = vi.fn(() => of(tree));
  });

  it('requests nothing until a panel opens, then shows the active assignment with session links', async () => {
    const fixture = await render('session-b', [root('root', '2026-12-21T10:00:00Z', false)]);
    expect(getTree).not.toHaveBeenCalled();

    const element = await open(fixture, 0);

    expect(getTree).toHaveBeenCalledWith('root');
    const rows = [...element.querySelectorAll('.task-row')];
    expect(rows.map(row => row.querySelector('strong')?.textContent)).toEqual([
      'agent-root', 'agent-dev-a', 'agent-tester', 'agent-dev-b',
    ]);
    expect(rows[2].textContent).toContain('Not started');
    expect(rows[2].querySelector('a')).toBeNull();
    expect(rows[1].querySelector('a')?.getAttribute('href')).toBe('/sessions/session-a');
    expect(rows[3].textContent).toContain('This session');
    expect(element.querySelector('select')).toBeNull();
  });

  it('shows the notes of the session task in the selected assignment', async () => {
    const fixture = await render('session-b', [root('root', '2026-12-21T10:00:00Z', false)]);

    const element = await open(fixture, 1);

    expect(element.querySelectorAll('summary')[1].textContent).toContain('· 1');
    expect(element.querySelector('.task-notes')?.textContent).toContain('API checked');
  });

  it('keeps a late answer for a previous assignment from replacing the selected one', async () => {
    const answers: Record<string, Subject<AgentTaskTree>> = { active: new Subject(), old: new Subject() };
    getTree = vi.fn((rootTaskId: string) => answers[rootTaskId]);
    const fixture = await render('lead', [
      root('active', '2026-12-21T10:00:00Z', false),
      root('old', '2026-12-20T10:00:00Z', true),
    ]);
    const element = await open(fixture, 0);

    const select = element.querySelector('select')!;
    select.value = 'old';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    await fixture.whenStable();
    expect(getTree.mock.calls.map(call => call[0])).toEqual(['active', 'old']);
    answers['old'].next(task('old', 'lead', true));
    answers['active'].next(tree);
    fixture.detectChanges();

    expect([...element.querySelectorAll('.task-row strong')].map(row => row.textContent)).toEqual(['agent-old']);
  });

  it('keeps the panel usable when the tree is denied', async () => {
    getTree = vi.fn(() => throwError(() => new HttpErrorResponse({ status: 403 })));
    const fixture = await render('lead', [root('root', '2026-12-21T10:00:00Z', false)]);

    const element = await open(fixture, 0);

    expect(element.querySelector('[role=alert]')?.textContent).toContain('You do not have access to this task tree.');
  });
});
