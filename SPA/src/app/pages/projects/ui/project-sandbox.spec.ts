import { Agent } from '../../administration/data-access/agents.models';
import { HostAction, ProjectSandboxConfiguration, Sandbox } from '../data-access/project-sandbox.models';
import {
  actionDraftError,
  actionDraftFrom,
  buildSandboxView,
  formatTimeout,
  newActionDraft,
  sandboxDraftError,
  toActionRequest,
} from './project-sandbox';

const action = (id: string, name: string): HostAction => ({
  id,
  name,
  description: '',
  argsSchema: '{"type":"object"}',
  luaScript: 'function build(args, ctx) return nil end',
  permissionId: 'RUN',
  weight: 'None',
  timeoutMinutes: 1,
  timeoutSeconds: 30,
  autoCompact: false,
  interrupt: false,
  toolResponse: '',
  resultMessage: '',
});

const sandbox = (id: string, agentId: string): Sandbox => ({
  id,
  agentId,
  agentCli: 'Codex',
  repositoryPath: '/repo',
});

const agent = (id: string, displayName: string): Agent => ({
  id,
  userName: displayName.toLowerCase(),
  displayName,
  isAdministrator: false,
  permissions: [],
});

const configuration: ProjectSandboxConfiguration = {
  projectId: 'p',
  projectName: 'Project',
  autoCreateSandboxes: false,
  coordinatorAgentId: 'agent',
  repositoryPaths: ['/repo'],
  actions: [action('a1', 'build')],
  sandboxes: [sandbox('s1', 'AGENT'), sandbox('s2', 'gone')],
};

describe('buildSandboxView', () => {
  it('names permissions and agents, ignoring ID case, and keeps unknown IDs visible', () => {
    const view = buildSandboxView(configuration, [agent('agent', 'Codex')], [{ id: 'run', key: 'build.run' }]);

    expect(view.actions.map(row => [row.permissionKey, row.timeout])).toEqual([['build.run', '1 min 30 s']]);
    expect(view.sandboxes.map(row => row.agentName)).toEqual(['Codex', 'gone']);
  });
});

describe('formatTimeout', () => {
  it.each([
    [30, 0, '30 min'],
    [0, 45, '45 s'],
    [0, 0, '30 min'],
  ])('shows %i min and %i s as %s', (minutes, seconds, expected) => {
    expect(formatTimeout(minutes, seconds)).toBe(expected);
  });
});

describe('actionDraftError', () => {
  const valid = { ...newActionDraft(), name: 'test', permissionId: 'run' };

  it.each([
    [{ name: 'Build' }, 'lower-case'],
    [{ name: 'build' }, 'already has'],
    [{ permissionId: '' }, 'permission'],
    [{ argsSchema: '{' }, 'not valid JSON'],
    [{ argsSchema: '[]' }, 'JSON object'],
    [{ luaScript: 'return 1' }, 'build(args, ctx)'],
    [{ timeoutSeconds: 60 }, '0 to 59'],
    [{ timeoutMinutes: 1.5 }, 'whole minutes'],
  ])('refuses %o', (change, message) => {
    expect(actionDraftError({ ...valid, ...change }, configuration.actions, null)).toContain(message);
  });

  it('accepts a valid draft and the edited action keeping its own name', () => {
    expect(actionDraftError(valid, configuration.actions, null)).toBeNull();
    expect(actionDraftError(actionDraftFrom(configuration.actions[0]), configuration.actions, 'a1')).toBeNull();
  });
});

describe('toActionRequest', () => {
  it('trims text and turns form numbers into numbers', () => {
    const request = toActionRequest({
      ...newActionDraft(),
      name: ' test ',
      timeoutMinutes: '5' as unknown as number,
    });

    expect([request.name, request.timeoutMinutes]).toEqual(['test', 5]);
  });

  it('starts a new action without interrupt and keeps the edited choice', () => {
    expect(newActionDraft().interrupt).toBe(false);
    expect(toActionRequest({ ...newActionDraft(), interrupt: true }).interrupt).toBe(true);
    expect(actionDraftFrom({ ...action('a2', 'deploy'), interrupt: true }).interrupt).toBe(true);
  });
});

describe('sandboxDraftError', () => {
  it('refuses an agent that already has a sandbox, except the one being edited', () => {
    const draft = { agentId: 'agent', agentCli: 'Codex' as const, repositoryPath: '/repo' };

    expect(sandboxDraftError(draft, configuration.sandboxes, null)).toContain('already has');
    expect(sandboxDraftError(draft, configuration.sandboxes, 's1')).toBeNull();
    expect(sandboxDraftError({ ...draft, agentId: '' }, [], null)).toContain('Choose the agent');
  });
});
