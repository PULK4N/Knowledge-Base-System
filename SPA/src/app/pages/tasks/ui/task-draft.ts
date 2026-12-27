import { Agent, AgentHierarchy } from '../../administration/data-access/agents.models';
import { SandboxTarget } from '../../projects/data-access/project-sandbox.models';
import { Schedule, ScheduleInput } from '../data-access/schedule.models';
import { SequenceStep, StartSequenceRequest } from '../data-access/sequence.models';

export type TaskTiming = 'now' | 'once' | 'recurring';

/** `key` identifies the row while it is edited; it is never sent. */
export interface AgentDraft {
  readonly key: number;
  readonly sandboxId: string;
  readonly agentId: string;
  readonly prompt: string;
  readonly includeEarlierResults: boolean;
}

export interface StepDraft {
  readonly key: number;
  readonly agents: readonly AgentDraft[];
}

export interface TaskDraft {
  readonly name: string;
  readonly projectId: string;
  readonly timing: TaskTiming;
  /** The value of a `datetime-local` input, in the browser's time zone. */
  readonly runAt: string;
  readonly cron: string;
  readonly timeZone: string;
  readonly steps: readonly StepDraft[];
}

export type TaskSubmission =
  | { readonly kind: 'start'; readonly request: StartSequenceRequest }
  | { readonly kind: 'schedule'; readonly input: ScheduleInput };

let lastKey = 0;

export function browserTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
}

/** Every time zone the browser knows, plus UTC and the given one. */
export function timeZones(selected: string): readonly string[] {
  return [...new Set([...Intl.supportedValuesOf('timeZone'), 'UTC', selected])].filter(Boolean).sort();
}

/** Starts with the sandbox's own agent, which every sandbox accepts. */
export function newAgent(targets: readonly SandboxTarget[]): AgentDraft {
  const sandbox = targets[0]?.sandbox;
  return {
    key: ++lastKey,
    sandboxId: sandbox?.id ?? '',
    agentId: sandbox?.agentId ?? '',
    prompt: '',
    includeEarlierResults: false,
  };
}

export function newStep(targets: readonly SandboxTarget[]): StepDraft {
  return { key: ++lastKey, agents: [newAgent(targets)] };
}

export function newDraft(
  projectId: string,
  timing: TaskTiming,
  targets: readonly SandboxTarget[],
): TaskDraft {
  return {
    name: '',
    projectId,
    timing,
    runAt: '',
    cron: '0 7 * * *',
    timeZone: browserTimeZone(),
    steps: [newStep(targets)],
  };
}

export function draftFrom(schedule: Schedule): TaskDraft {
  return {
    name: schedule.name,
    projectId: schedule.projectId,
    timing: schedule.cron ? 'recurring' : 'once',
    runAt: schedule.runAt ? toLocalInput(schedule.runAt) : '',
    cron: schedule.cron,
    timeZone: schedule.timeZone,
    steps: schedule.steps.map(step => ({
      key: ++lastKey,
      agents: step.agents.map(agent => ({ ...agent, key: ++lastKey })),
    })),
  };
}

/** A sandbox belongs to one project, so another project keeps only the prompts. */
export function changeProject(
  draft: TaskDraft,
  projectId: string,
  targets: readonly SandboxTarget[],
): TaskDraft {
  const { sandboxId, agentId } = newAgent(targets);
  return {
    ...draft,
    projectId,
    steps: draft.steps.map(step => ({
      ...step,
      agents: step.agents.map(agent => ({ ...agent, sandboxId, agentId })),
    })),
  };
}

/** The agents that may work in a sandbox: its own agent and everyone it can delegate to, directly or not. */
export function sandboxAgents(
  sandboxAgentId: string,
  hierarchy: AgentHierarchy,
  agents: readonly Agent[],
): readonly Agent[] {
  const reachable = new Set([sandboxAgentId]);
  for (const agentId of reachable) {
    for (const child of hierarchy.allowedDelegations[agentId] ?? []) reachable.add(child);
  }
  return agents.filter(agent => reachable.has(agent.id));
}

/** A reason the draft cannot be submitted, or null. The API checks the agents, the time zone and the cron again. */
export function draftError(draft: TaskDraft, now: Date): string | null {
  if (!draft.projectId) return 'Choose a project.';
  if (draft.timing !== 'now' && !draft.name.trim()) return 'Give the schedule a name.';
  if (draft.timing === 'once') {
    const runAt = new Date(draft.runAt);
    if (Number.isNaN(runAt.getTime()) || runAt <= now) return 'Choose a time in the future.';
  }
  if (draft.timing === 'recurring' && draft.cron.trim().split(/\s+/).length !== 5) {
    return 'The cron expression needs five fields.';
  }
  for (const [index, step] of draft.steps.entries()) {
    if (step.agents.some(agent => !agent.sandboxId || !agent.agentId || !agent.prompt.trim())) {
      return `Choose a sandbox and an agent and write a prompt for every agent of step ${index + 1}.`;
    }
  }
  return null;
}

export function toSubmission(draft: TaskDraft): TaskSubmission {
  const name = draft.name.trim();
  const { projectId } = draft;
  const steps = toSteps(draft.steps);
  if (draft.timing === 'now') return { kind: 'start', request: { projectId, name, steps } };

  const recurring = draft.timing === 'recurring';
  return {
    kind: 'schedule',
    input: {
      name,
      projectId,
      cron: recurring ? draft.cron.trim() : null,
      timeZone: recurring ? draft.timeZone : browserTimeZone(),
      runAt: recurring ? null : new Date(draft.runAt).toISOString(),
      steps,
    },
  };
}

/** The first step has no earlier replies to receive. */
function toSteps(steps: readonly StepDraft[]): readonly SequenceStep[] {
  return steps.map((step, index) => ({
    agents: step.agents.map(({ sandboxId, agentId, prompt, includeEarlierResults }) => ({
      sandboxId,
      agentId,
      prompt: prompt.trim(),
      includeEarlierResults: index > 0 && includeEarlierResults,
    })),
  }));
}

function toLocalInput(iso: string): string {
  const date = new Date(iso);
  const pad = (value: number) => String(value).padStart(2, '0');
  return (
    `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}` +
    `T${pad(date.getHours())}:${pad(date.getMinutes())}`
  );
}
