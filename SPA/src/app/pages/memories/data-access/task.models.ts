export interface AgentTaskNote {
  readonly timestamp: string;
  readonly content: string;
}

export type ScriptTaskStatus =
  | 'Waiting'
  | 'Running'
  | 'Succeeded'
  | 'Failed'
  | 'TimedOut'
  | 'CouldNotStart'
  | 'Interrupted';

/** A script of a sequence, which runs on the host. */
export interface ScriptTask {
  readonly taskId: string;
  readonly stepNumber: number;
  readonly repositoryPath: string;
  readonly shell: string;
  readonly script: string;
  readonly timeoutMinutes: number;
  readonly status: ScriptTaskStatus;
  /** Only a script that succeeded or failed has a real exit code. */
  readonly exitCode: number;
  /** The last lines it wrote; the full log is in `outputFolder`, relative to the repository. */
  readonly output: string;
  readonly outputFolder: string;
}

/** One task of an assignment with its children; memoryId is null until its session starts. */
export interface TaskTree {
  /** The name given to a sequence; empty for other tasks. */
  readonly name?: string;
  readonly currentStepNumber?: number;
  readonly stepNumber?: number;
  /** The sequence ended because a script did not succeed; `isCompleted` is then also true. */
  readonly isFailed?: boolean;
  readonly scripts?: readonly ScriptTask[];
  readonly taskId: string;
  readonly agent: string;
  readonly isCompleted: boolean;
  readonly response: string | null;
  readonly memoryId: string | null;
  readonly notes: readonly AgentTaskNote[];
  readonly children: readonly TaskTree[];
}
