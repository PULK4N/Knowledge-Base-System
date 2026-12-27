import { PolicyProjectSummary } from '../../policies/data-access/policy.models';
import { SandboxTarget } from '../../projects/data-access/project-sandbox.models';
import { ChatProject, chatProjects } from '../../projects/ui/project-sandbox';

/** What a project offers a task: sandboxes for agents and repository folders for scripts. */
export interface TaskProject extends ChatProject {
  readonly repositoryPaths: readonly string[];
}

/** Every project where an agent or a script can run, in the order of the given projects. */
export function taskProjects(
  targets: readonly SandboxTarget[],
  projects: readonly PolicyProjectSummary[],
): readonly TaskProject[] {
  const listed = projects.map(({ id, name, repositoryPaths }) => ({
    id,
    name,
    repositoryPaths,
    targets: targets.filter(target => target.projectId === id),
  }));
  const unlisted = chatProjects(targets, [])
    .filter(project => projects.every(item => item.id !== project.id))
    .map(project => ({ ...project, repositoryPaths: [] }));
  return [...listed, ...unlisted].filter(
    project => project.targets.length > 0 || project.repositoryPaths.length > 0,
  );
}
