import { PagedResult } from '../../../core/store/entity-store.service';

export interface SequenceAgent {
  readonly sandboxId: string;
  readonly agentId: string;
  readonly prompt: string;
  /** Adds the replies of every earlier step to the prompt. */
  readonly includeEarlierResults: boolean;
}

/** Its agents work at the same time; the next step starts when all of them have replied. */
export interface SequenceStep {
  readonly agents: readonly SequenceAgent[];
}

export interface SequenceSummary {
  readonly id: string;
  readonly projectId: string;
  readonly name: string;
  readonly currentStepNumber: number;
  readonly stepCount: number;
  readonly isCompleted: boolean;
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
