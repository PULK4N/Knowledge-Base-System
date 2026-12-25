import { Agent } from '../../administration/data-access/agents.models';
import { ProjectPermission } from '../data-access/project-permissions.models';
import {
  ActionWeight,
  AgentCli,
  HostAction,
  HostActionRequest,
  ProjectSandboxConfiguration,
  Sandbox,
  SandboxTarget,
} from '../data-access/project-sandbox.models';

/** The editable fields of an action; the form changes them in place. */
export interface ActionDraft {
  name: string;
  description: string;
  argsSchema: string;
  luaScript: string;
  permissionId: string;
  weight: ActionWeight;
  timeoutMinutes: number;
  timeoutSeconds: number;
  autoCompact: boolean;
  interrupt: boolean;
  toolResponse: string;
  resultMessage: string;
}

export interface SandboxDraft {
  agentCli: AgentCli;
  repositoryPath: string;
}

export interface ActionRow {
  readonly action: HostAction;
  /** The permission's key, or a note when it was deleted. */
  readonly permissionKey: string;
  readonly timeout: string;
}

export interface SandboxRow {
  readonly sandbox: Sandbox;
  readonly agentName: string;
  /** The sandbox as the message form's only choice. */
  readonly targets: readonly SandboxTarget[];
}

export interface SandboxView {
  readonly configuration: ProjectSandboxConfiguration;
  readonly coordinatorName: string | null;
  readonly actions: readonly ActionRow[];
  readonly sandboxes: readonly SandboxRow[];
  /** Sorted by key, A to Z. */
  readonly permissions: readonly ProjectPermission[];
  /** Sorted by display name. */
  readonly agents: readonly Agent[];
}

const ACTION_NAME = /^[a-z0-9_-]{1,64}$/;

export const DEFAULT_ARGS_SCHEMA = `{
  "type": "object",
  "properties": {},
  "additionalProperties": false
}`;

export const DEFAULT_LUA_SCRIPT = `function build(args, ctx)
  -- Return nil, "reason" to refuse the request.
  return { shell = "bash", script = "echo hello" }
end`;

export function buildSandboxView(
  configuration: ProjectSandboxConfiguration,
  agents: readonly Agent[],
  permissions: readonly ProjectPermission[],
): SandboxView {
  const keys = new Map(permissions.map(permission => [permission.id.toLowerCase(), permission.key]));
  const names = new Map(agents.map(agent => [agent.id.toLowerCase(), agent.displayName]));

  return {
    configuration,
    coordinatorName: configuration.coordinatorAgentId
      ? names.get(configuration.coordinatorAgentId.toLowerCase()) ?? '(unavailable agent)'
      : null,
    actions: configuration.actions.map(action => ({
      action,
      permissionKey: keys.get(action.permissionId.toLowerCase()) ?? '(deleted permission)',
      timeout: formatTimeout(action.timeoutMinutes, action.timeoutSeconds),
    })),
    sandboxes: configuration.sandboxes.map(sandbox => ({
      sandbox,
      agentName: names.get(sandbox.agentId.toLowerCase()) ?? sandbox.agentId,
      targets: [{ projectId: configuration.projectId, projectName: configuration.projectName, sandbox }],
    })),
    permissions: [...permissions].sort((first, second) => first.key.localeCompare(second.key)),
    agents: [...agents].sort((first, second) => first.displayName.localeCompare(second.displayName)),
  };
}

/** For example `30 min`, `45 s` or `1 min 30 s`. */
export function formatTimeout(minutes: number, seconds: number): string {
  const parts = [minutes > 0 ? `${minutes} min` : '', seconds > 0 ? `${seconds} s` : ''].filter(Boolean);
  return parts.length > 0 ? parts.join(' ') : '30 min';
}

export function newActionDraft(): ActionDraft {
  return {
    name: '',
    description: '',
    argsSchema: DEFAULT_ARGS_SCHEMA,
    luaScript: DEFAULT_LUA_SCRIPT,
    permissionId: '',
    weight: 'None',
    timeoutMinutes: 30,
    timeoutSeconds: 0,
    autoCompact: false,
    interrupt: false,
    toolResponse: '',
    resultMessage: '',
  };
}

export function actionDraftFrom(action: HostAction): ActionDraft {
  const { id: _id, ...fields } = action;
  return { ...fields };
}

/** A reason the draft cannot be saved, or null. The API checks the Lua script itself. */
export function actionDraftError(
  draft: ActionDraft,
  actions: readonly HostAction[],
  editingId: string | null,
): string | null {
  if (!ACTION_NAME.test(draft.name)) {
    return 'The name may use only lower-case letters, digits, _ and -, up to 64 characters.';
  }
  if (actions.some(action => action.id !== editingId && action.name === draft.name)) {
    return `The project already has an action named '${draft.name}'.`;
  }
  if (!draft.permissionId) return 'Choose the permission an agent needs to run the action.';
  if (draft.argsSchema.trim()) {
    try {
      const schema: unknown = JSON.parse(draft.argsSchema);
      if (typeof schema !== 'object' || schema === null || Array.isArray(schema)) {
        return 'The arguments schema must be a JSON object.';
      }
    } catch {
      return 'The arguments schema is not valid JSON.';
    }
  }
  if (!/\bfunction\s+build\s*\(/.test(draft.luaScript)) {
    return 'The Lua script must define build(args, ctx).';
  }
  if (!wholeNumber(draft.timeoutMinutes) || !wholeNumber(draft.timeoutSeconds) || draft.timeoutSeconds > 59) {
    return 'The timeout needs whole minutes and 0 to 59 seconds.';
  }
  return null;
}

export function toActionRequest(draft: ActionDraft): HostActionRequest {
  return {
    ...draft,
    name: draft.name.trim(),
    description: draft.description.trim(),
    timeoutMinutes: Number(draft.timeoutMinutes),
    timeoutSeconds: Number(draft.timeoutSeconds),
  };
}

export function newSandboxDraft(repositoryPaths: readonly string[]): SandboxDraft {
  return { agentCli: 'Codex', repositoryPath: repositoryPaths[0] ?? '' };
}

export function sandboxDraftFrom(sandbox: Sandbox): SandboxDraft {
  return { agentCli: sandbox.agentCli, repositoryPath: sandbox.repositoryPath };
}

export function sandboxDraftError(draft: SandboxDraft): string | null {
  return draft.repositoryPath ? null : 'Choose the repository the sandbox works in.';
}

function wholeNumber(value: number): boolean {
  return Number.isInteger(Number(value)) && Number(value) >= 0;
}

/** A project with at least one sandbox to chat with. */
export interface ChatProject {
  readonly id: string;
  readonly name: string;
  readonly targets: readonly SandboxTarget[];
}

/** Groups the targets by project, in the order of the given projects; unlisted projects come last. */
export function chatProjects(
  targets: readonly SandboxTarget[],
  projectIds: readonly string[],
): readonly ChatProject[] {
  const position = (project: ChatProject) => {
    const index = projectIds.indexOf(project.id);
    return index < 0 ? projectIds.length : index;
  };
  return [...new Set(targets.map(target => target.projectId))]
    .map(id => {
      const own = targets.filter(target => target.projectId === id);
      return { id, name: own[0].projectName, targets: own };
    })
    .sort((left, right) => position(left) - position(right));
}
