import { HttpErrorResponse } from '@angular/common/http';
import { toUserMessage } from '../../../core/http/load-state';
import { TaskTree } from '../data-access/task.models';
import { MemoryTaskRoot } from '../data-access/memory.models';

export type TaskStatus = 'Not started' | 'Running' | 'Completed' | 'Failed';

export interface TaskRow {
  readonly task: TaskTree;
  readonly depth: number;
  readonly status: TaskStatus;
  readonly isCurrent: boolean;
}

/** The chosen assignment while it is still listed, otherwise the active one, otherwise the newest archived. */
export function chooseRoot(roots: readonly MemoryTaskRoot[], chosen: string | null): string | null {
  if (chosen && roots.some(root => root.rootTaskId === chosen)) return chosen;
  const active = roots.find(root => !root.archived);
  if (active) return active.rootTaskId;
  const newest = [...roots].sort((first, second) => second.assignedAt.localeCompare(first.assignedAt))[0];
  return newest?.rootTaskId ?? null;
}

export function taskStatus(task: TaskTree): TaskStatus {
  if (task.isFailed) return 'Failed';
  if (task.isCompleted) return 'Completed';
  return task.memoryId || task.currentStepNumber ? 'Running' : 'Not started';
}

/** Parents before their children, each with its depth; the session's own task is marked. */
export function taskRows(tree: TaskTree, memoryId: string, depth = 0): TaskRow[] {
  return [
    { task: tree, depth, status: taskStatus(tree), isCurrent: tree.memoryId === memoryId },
    ...tree.children.flatMap(child => taskRows(child, memoryId, depth + 1)),
  ];
}

export function shortId(id: string): string {
  return id.slice(0, 8);
}

export function taskTreeError(error: unknown): string {
  return error instanceof HttpErrorResponse && error.status === 403
    ? 'You do not have access to this task tree.'
    : toUserMessage(error);
}
