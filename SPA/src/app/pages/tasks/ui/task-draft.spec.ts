import { Agent } from '../../administration/data-access/agents.models';
import { SandboxTarget } from '../../projects/data-access/project-sandbox.models';
import { Schedule } from '../data-access/schedule.models';
import { TaskDraft, changeProject, draftError, draftFrom, newDraft, newScript, newStep, sandboxAgents, toSubmission } from './task-draft';

const target = (id: string, agentId: string): SandboxTarget => ({
  projectId: 'p1', projectName: 'P', sandbox: { id, agentId, agentCli: 'Codex', repositoryPath: `/${id}` },
});
const places = { targets: [target('b1', 'a1')], repositoryPaths: ['/one', '/two'] };
const now = new Date('2027-01-04T07:00:00Z');
const filled = (change: Partial<TaskDraft> = {}): TaskDraft => {
  const draft = newDraft('p1', 'now', places);
  const steps = [draft.steps[0], newStep(places)].map(step => ({
    ...step, agents: step.agents.map(agent => ({ ...agent, prompt: ' Go ', includeEarlierResults: true })),
  }));
  return { ...draft, name: ' Nightly ', steps, ...change };
};

describe('task draft', () => {
  it.each([
    [{}, null],
    [{ name: '' }, null],
    [{ projectId: '' }, 'Choose a project.'],
    [{ timing: 'recurring', name: ' ' }, 'Give the schedule a name.'],
    [{ timing: 'recurring', cron: '0 7 * *' }, 'The cron expression needs five fields.'],
    [{ timing: 'once', runAt: '' }, 'Choose a time in the future.'],
    [{ timing: 'once', runAt: '2020-01-01T10:00' }, 'Choose a time in the future.'],
    [{ timing: 'once', runAt: '2030-01-01T10:00' }, null],
  ] as [Partial<TaskDraft>, string | null][])('checks %o', (change, expected) => {
    expect(draftError(filled(change), now)).toBe(expected);
  });

  it('names the step with a missing prompt', () => {
    const draft = filled();
    expect(draftError({ ...draft, steps: [draft.steps[0], newStep(places)] }, now)).toContain('step 2');
  });

  it('sends only what the chosen start needs and never earlier replies for step one', () => {
    const start = toSubmission(filled());
    expect(start.kind === 'start' && start.request.steps.map(step => step.agents)).toEqual([
      [{ sandboxId: 'b1', agentId: 'a1', prompt: 'Go', includeEarlierResults: false }],
      [{ sandboxId: 'b1', agentId: 'a1', prompt: 'Go', includeEarlierResults: true }],
    ]);
    expect(toSubmission(filled({ timing: 'recurring', timeZone: 'UTC' }))).toMatchObject({
      kind: 'schedule', input: { name: 'Nightly', cron: '0 7 * * *', timeZone: 'UTC', runAt: null },
    });
    expect(toSubmission(filled({ timing: 'once', runAt: '2030-01-01T10:00' }))).toMatchObject({
      input: { cron: null, runAt: new Date('2030-01-01T10:00').toISOString() },
    });
  });

  it('opens a one-time schedule with the same minute it was saved with', () => {
    const runAt = '2030-06-01T10:15:00.000Z';
    const draft = draftFrom({ name: 'N', projectId: 'p1', cron: '', timeZone: 'UTC', runAt, steps: filled().steps } as unknown as Schedule);
    const saved = toSubmission(draft);
    expect(draft.timing).toBe('once');
    expect(saved.kind === 'schedule' && saved.input.runAt).toBe(runAt);
  });

  it('keeps prompts but not sandboxes when the project changes', () => {
    const agent = changeProject(filled(), 'p2', { targets: [target('b2', 'a2')], repositoryPaths: [] }).steps[1].agents[0];
    expect(agent).toMatchObject({ sandboxId: 'b2', agentId: 'a2', prompt: ' Go ' });
  });

  it('starts a project without sandboxes with a script', () => {
    const step = newStep({ targets: [], repositoryPaths: ['/one'] });
    expect(step.agents).toEqual([]);
    expect(step.scripts).toMatchObject([{ repositoryPath: '/one', shell: 'bash', timeoutMinutes: 60 }]);
  });

  it.each([
    [{}, null],
    [{ repositoryPath: '' }, 'Choose a folder'],
    [{ script: ' ' }, 'write the script'],
    [{ timeoutMinutes: 0 }, 'whole minutes'],
    [{ timeoutMinutes: 1.5 }, 'whole minutes'],
    [{ timeoutMinutes: Number.NaN }, 'whole minutes'],
  ])('checks a script with %o', (change, expected) => {
    const script = { ...newScript(['/one']), script: 'make', ...change };
    const error = draftError(filled({ steps: [{ key: 1, agents: [], scripts: [script] }] }), now);
    if (expected) expect(error).toContain(expected);
    else expect(error).toBeNull();
  });

  it('refuses an empty step', () => {
    expect(draftError(filled({ steps: [{ key: 1, agents: [], scripts: [] }] }), now)).toContain('step 1');
  });

  it('sends a script exactly as written, also after the schedule is opened again', () => {
    const script = { repositoryPath: '/two', shell: 'pwsh' as const, script: '  make\n', timeoutMinutes: 5 };
    const steps = [{ key: 1, agents: [], scripts: [{ key: 2, ...script }] }];
    const sent = toSubmission(filled({ timing: 'recurring', steps }));
    expect(sent.kind === 'schedule' && sent.input.steps).toEqual([{ agents: [], scripts: [script] }]);
    const reopened = draftFrom({ ...(sent.kind === 'schedule' && sent.input) } as unknown as Schedule);
    expect(toSubmission(reopened)).toEqual(sent);
    expect(changeProject(reopened, 'p2', { targets: [], repositoryPaths: ['/new'] }).steps[0].scripts)
      .toMatchObject([{ repositoryPath: '/new', script: '  make\n' }]);
  });

  it('offers the sandbox agent and everyone it can delegate to, also in a loop', () => {
    const agents = ['a1', 'a2', 'a3', 'a4'].map(id => ({ id }) as Agent);
    const hierarchy = { revision: 1, allowedDelegations: { a1: ['a2'], a2: ['a3'], a3: ['a1'] } };
    expect(sandboxAgents('a1', hierarchy, agents).map(agent => agent.id)).toEqual(['a1', 'a2', 'a3']);
  });
});
