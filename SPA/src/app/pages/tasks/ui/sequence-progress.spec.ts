import { ScriptTask, ScriptTaskStatus, TaskTree } from '../../memories/data-access/task.models';
import { stepProgress } from './sequence-progress';

const task = (taskId: string, stepNumber: number, children: TaskTree[] = []): TaskTree => ({
  taskId, stepNumber, agent: taskId, isCompleted: false, response: null, memoryId: null, notes: [], children,
});

const script = (stepNumber: number, status: ScriptTaskStatus): ScriptTask => ({
  taskId: `s${stepNumber}`, stepNumber, status, repositoryPath: '/r', shell: 'bash', script: 'make',
  timeoutMinutes: 60, exitCode: 2, output: '', outputFolder: '.sandbox/s',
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

  it('puts scripts in their step and says when only the runner is missing', () => {
    const steps = stepProgress({
      ...task('root', 0, [task('a', 1)]), currentStepNumber: 2,
      scripts: [script(1, 'Succeeded'), script(2, 'Waiting'), script(3, 'Waiting')],
    });
    expect(steps.map(step => step.scripts.map(row => row.status))).toEqual([
      ['Succeeded'], ['Waiting for the host runner'], ['Not started'],
    ]);
  });

  it('shows where a failed sequence stopped', () => {
    const steps = stepProgress({
      ...task('root', 0), currentStepNumber: 2, isCompleted: true, isFailed: true,
      scripts: [script(1, 'Succeeded'), script(2, 'Failed'), script(3, 'Waiting')],
    });
    expect(steps.map(step => step.status)).toEqual(['Completed', 'Failed', 'Not run']);
    expect(steps[1].scripts[0].status).toBe('Failed with exit code 2');
    expect(steps[2].scripts[0].status).toBe('Not started');
  });

  it('shows a task that was started from a chat as one step', () => {
    expect(stepProgress(task('chat', 0)).map(step => step.rows.length)).toEqual([1]);
  });
});
