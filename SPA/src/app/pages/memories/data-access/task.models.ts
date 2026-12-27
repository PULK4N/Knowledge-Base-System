export interface AgentTaskNote {
  readonly timestamp: string;
  readonly content: string;
}

/** One task of an assignment with its children; memoryId is null until its session starts. */
export interface TaskTree {
  /** The name given to a sequence; empty for other tasks. */
  readonly name?: string;
  readonly currentStepNumber?: number;
  readonly stepNumber?: number;
  readonly taskId: string;
  readonly agent: string;
  readonly isCompleted: boolean;
  readonly response: string | null;
  readonly memoryId: string | null;
  readonly notes: readonly AgentTaskNote[];
  readonly children: readonly TaskTree[];
}
