export interface AgentHierarchy {
  readonly revision: number;
  readonly allowedDelegations: Readonly<Record<string, readonly string[]>>;
}

export interface Agent {
  readonly id: string;
  readonly userName: string;
  readonly displayName: string;
  readonly isAdministrator: boolean;
  readonly permissions: readonly string[];
  /** The model the agent's sandbox process runs on; empty means the runner's configured model. */
  readonly model: string;
  /** The reasoning effort of each sandbox turn; empty means Codex's default. */
  readonly reasoning: string;
}

export interface AgentPermissions {
  readonly isAdministrator: boolean;
  readonly permissions: readonly string[];
}

export interface AgentDraft extends AgentPermissions {
  readonly userName: string;
  readonly displayName: string;
  readonly model: string;
  readonly reasoning: string;
}
