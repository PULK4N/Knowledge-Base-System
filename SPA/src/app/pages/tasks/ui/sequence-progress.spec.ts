import { TaskTree } from '../../memories/data-access/task.models';
import { stepProgress } from './sequence-progress';

const task = (taskId: string, stepNumber: number, children: TaskTree[] = []): TaskTree => ({
  taskId, stepNumber, agent: taskId, isCompleted: false, response: null, memoryId: null, notes: [], children,
});

describe('stepProgress', () => {
  const agents = [task('a', 1, [task('helper', 0)]), task('b', 1), task('c', 2), task('d', 3)];

  it.each([
    [{ currentStepNumber: 2 }, ['Completed', 'Running', 'Waiting']],
    [{ currentStepNumber: 3, isCompleted: true }, ['Completed', 'Completed', 'Completed']],
  ])('groups agents by step for %o', (change, statuses) => {
    const steps = stepProgress({ ...task('root', 0, agents), ...change });
    expect(steps.map(step => step.status)).toEqual(statuses);
    expect(steps[0].rows.map(row => [row.task.taskId, row.depth])).toEqual([['a', 0], ['helper', 1], ['b', 0]]);
  });

  it('shows a task that was started from a chat as one step', () => {
    expect(stepProgress(task('chat', 0)).map(step => step.rows.length)).toEqual([1]);
  });
});
