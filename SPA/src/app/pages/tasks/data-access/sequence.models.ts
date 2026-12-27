import { PagedResult } from '../../../core/store/entity-store.service';

export interface SequenceAgent {
  readonly sandboxId: string;
  readonly agentId: string;
  readonly prompt: string;
  /** Adds the replies of every earlier step to the prompt. */
  readonly includeEarlierResults: boolean;
}

export type ScriptShell = 'bash' | 'pwsh';

/** Runs on the host, in one of the project's repository folders. */
export interface SequenceScript {
  readonly repositoryPath: string;
  readonly shell: ScriptShell;
  readonly script: string;
  readonly timeoutMinutes: number;
}

/** Everything in it runs at the same time; the next step starts when all agents replied and all scripts succeeded. */
export interface SequenceStep {
  readonly agents: readonly SequenceAgent[];
  readonly scripts: readonly SequenceScript[];
}

export interface SequenceSummary {
  readonly id: string;
  readonly projectId: string;
  readonly name: string;
  readonly currentStepNumber: number;
  readonly stepCount: number;
  /** The sequence has ended, successfully or not. */
  readonly isCompleted: boolean;
  readonly isFailed: boolean;
  readonly createdAt: string;
  readonly updatedAt: string;
}

export interface SequenceSearchRequest {
  readonly page: number;
  readonly pageSize: number;
  readonly search: string;
  readonly projectId: string;
  readonly completed: boolean;
}

export type SequenceSearchResult = PagedResult<SequenceSummary>;

export interface StartSequenceRequest {
  readonly projectId: string;
  readonly name: string;
  readonly steps: readonly SequenceStep[];
}
