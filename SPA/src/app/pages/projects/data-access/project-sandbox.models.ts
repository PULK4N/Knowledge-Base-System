export type ActionWeight = 'None' | 'Heavy';
export type AgentCli = 'Codex';

/** A named command a sandbox agent may ask the host runner to run. */
export interface HostAction {
  readonly id: string;
  /** Lower-case letters, digits, `_` and `-`; unique in the project. */
  readonly name: string;
  readonly description: string;
  /** JSON Schema the request's arguments must match. */
  readonly argsSchema: string;
  /** Lua defining `build(args, ctx)`, which returns `{ shell, script }` or `nil, reason`. */
  readonly luaScript: string;
  readonly permissionId: string;
  readonly weight: ActionWeight;
  readonly timeoutMinutes: number;
  readonly timeoutSeconds: number;
  readonly autoCompact: boolean;
  /** Stops the agent's turn as soon as it requests the action, unless it holds message.prevent-interrupt. */
  readonly interrupt: boolean;
  /** Returned by the tool when the request is accepted. */
  readonly toolResponse: string;
  /** Sent to the agent's thread when the action finishes. */
  readonly resultMessage: string;
}

export type HostActionRequest = Omit<HostAction, 'id'>;

export interface Sandbox {
  readonly id: string;
  readonly agentId: string;
  readonly agentCli: AgentCli;
  readonly repositoryPath: string;
}

export type SandboxRequest = Omit<Sandbox, 'id' | 'agentId'>;

export interface ProjectSandboxConfiguration {
  readonly coordinatorAgentId: string | null;
  readonly projectId: string;
  readonly projectName: string;
  readonly autoCreateSandboxes: boolean;
  readonly repositoryPaths: readonly string[];
  readonly actions: readonly HostAction[];
  readonly sandboxes: readonly Sandbox[];
}

/** Where a message goes: one sandbox of one project. */
export interface SandboxTarget {
  readonly projectId: string;
  readonly projectName: string;
  readonly sandbox: Sandbox;
}

/** One entry of the runner's list: a sandbox whose container is kept running. */
export interface RunnerSandbox {
  readonly projectId: string;
  readonly projectName: string;
  readonly sandboxId: string;
  readonly agentId: string;
  readonly agentCli: AgentCli;
  readonly repositoryPath: string;
}

/** The session a message went to; `error` says why the first text of a new session did not reach the agent. */
export interface SandboxMessageSent {
  readonly sessionId: string;
  readonly error: string | null;
}

/** The first text of a new session that did not reach the agent; its page keeps it for another try. */
export interface UnsentMessage {
  readonly sessionId: string;
  readonly text: string;
  readonly error: string;
}
