import { TaskTree } from '../../memories/data-access/task.models';
import { TaskRow, taskRows } from '../../memories/feature/session-tasks';

export type StepStatus = 'Waiting' | 'Running' | 'Completed';

export interface StepProgress {
  readonly number: number;
  readonly status: StepStatus;
  /** The step's agents, each followed by the agents it delegated to. */
  readonly rows: readonly TaskRow[];
}

/** The steps of a sequence in order. A task started from a chat has no steps and is shown as one. */
export function stepProgress(tree: TaskTree): readonly StepProgress[] {
  if (!tree.currentStepNumber) {
    return [{ number: 1, status: tree.isCompleted ? 'Completed' : 'Running', rows: rowsOf([tree]) }];
  }

  const current = tree.currentStepNumber;
  const numbers = [...new Set(tree.children.map(child => child.stepNumber ?? 1))].sort(
    (first, second) => first - second,
  );
  return numbers.map(number => ({
    number,
    status:
      tree.isCompleted || number < current ? 'Completed' : number === current ? 'Running' : 'Waiting',
    rows: rowsOf(tree.children.filter(child => (child.stepNumber ?? 1) === number)),
  }));
}

function rowsOf(tasks: readonly TaskTree[]): readonly TaskRow[] {
  return tasks.flatMap(task => taskRows(task, ''));
}
