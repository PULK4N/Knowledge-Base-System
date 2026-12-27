import { PolicyProjectSummary } from '../../policies/data-access/policy.models';
import { SandboxTarget } from '../../projects/data-access/project-sandbox.models';
import { taskProjects } from './task-project';

describe('taskProjects', () => {
  const project = (id: string, repositoryPaths: string[]) => ({ id, name: id, repositoryPaths }) as unknown as PolicyProjectSummary;
  const target = (projectId: string) =>
    ({ projectId, projectName: projectId, sandbox: { id: `b-${projectId}` } }) as SandboxTarget;

  it('offers every project where an agent or a script can run', () => {
    const projects = taskProjects([target('both'), target('unlisted')], [
      project('folder', ['/f']), project('empty', []), project('both', ['/b']),
    ]);
    expect(projects.map(item => [item.id, item.targets.length, item.repositoryPaths])).toEqual([
      ['folder', 0, ['/f']], ['both', 1, ['/b']], ['unlisted', 1, []],
    ]);
  });
});
