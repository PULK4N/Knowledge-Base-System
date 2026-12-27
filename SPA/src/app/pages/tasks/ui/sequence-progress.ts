import { ScriptTask, ScriptTaskStatus, TaskTree } from '../../memories/data-access/task.models';
import { TaskRow, taskRows } from '../../memories/feature/session-tasks';

export type StepStatus = 'Waiting' | 'Running' | 'Completed' | 'Failed' | 'Not run';

export interface ScriptRow {
  readonly script: ScriptTask;
  readonly status: string;
}

export interface StepProgress {
  readonly number: number;
  readonly status: StepStatus;
  /** The step's agents, each followed by the agents it delegated to. */
  readonly rows: readonly TaskRow[];
  readonly scripts: readonly ScriptRow[];
}

const SCRIPT_STATUSES: Record<Exclude<ScriptTaskStatus, 'Waiting' | 'Failed'>, string> = {
  Running: 'Running',
  Succeeded: 'Succeeded',
  TimedOut: 'Stopped at its time limit',
  CouldNotStart: 'Could not start',
  Interrupted: 'Interrupted: the runner stopped',
};

/** The steps of a sequence in order. A task started from a chat has no steps and is shown as one. */
export function stepProgress(tree: TaskTree): readonly StepProgress[] {
  if (!tree.currentStepNumber) {
    return [
      { number: 1, status: tree.isCompleted ? 'Completed' : 'Running', rows: rowsOf([tree]), scripts: [] },
    ];
  }

  const scripts = tree.scripts ?? [];
  const numbers = [...tree.children.map(child => child.stepNumber ?? 1), ...scripts.map(script => script.stepNumber)];
  return [...new Set(numbers)]
    .sort((first, second) => first - second)
    .map(number => {
      const status = stepStatus(tree, number);
      return {
        number,
        status,
        rows: rowsOf(tree.children.filter(child => (child.stepNumber ?? 1) === number)),
        scripts: scripts
          .filter(script => script.stepNumber === number)
          .map(script => ({ script, status: scriptStatus(script, status) })),
      };
    });
}

function stepStatus(tree: TaskTree, number: number): StepStatus {
  const current = tree.currentStepNumber ?? 0;
  if (number < current) return 'Completed';
  if (tree.isFailed) return number === current ? 'Failed' : 'Not run';
  if (tree.isCompleted) return 'Completed';
  return number === current ? 'Running' : 'Waiting';
}

/** A waiting script of a running step is already queued, so only the host runner is missing. */
function scriptStatus(script: ScriptTask, step: StepStatus): string {
  if (script.status === 'Waiting') return step === 'Running' ? 'Waiting for the host runner' : 'Not started';
  if (script.status === 'Failed') return `Failed with exit code ${script.exitCode}`;
  return SCRIPT_STATUSES[script.status];
}

function rowsOf(tasks: readonly TaskTree[]): readonly TaskRow[] {
  return tasks.flatMap(task => taskRows(task, ''));
}
