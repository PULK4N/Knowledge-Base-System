import { AsyncPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  Observable,
  catchError,
  distinctUntilChanged,
  filter,
  map,
  of,
  startWith,
  switchMap,
  takeWhile,
} from 'rxjs';
import { LoadState } from '../../../core/http/load-state';
import { TaskTree } from '../../memories/data-access/task.models';
import { TaskService } from '../../memories/data-access/task.service';
import { TaskStatus, taskStatus } from '../../memories/feature/session-tasks';
import { MarkdownContentComponent } from '../../skills/ui/markdown-content.component';
import { poll } from '../data-access/poll';
import { taskErrorMessage } from '../data-access/task-error';
import { StepProgress, stepProgress } from '../ui/sequence-progress';

const EXECUTION_REFRESH_MS = 5_000;

interface ExecutionView {
  readonly tree: TaskTree;
  readonly status: TaskStatus;
  readonly steps: readonly StepProgress[];
}

/** Follows one sequence: its steps, agents, scripts, replies and sessions. It refreshes until the sequence ends. */
@Component({
  selector: 'app-execution-details-page',
  imports: [AsyncPipe, DatePipe, MarkdownContentComponent, RouterLink],
  templateUrl: './execution-details.page.html',
  styleUrls: ['../../projects/ui/project-pages.css', '../ui/task-details.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExecutionDetailsPage {
  private readonly tasks = inject(TaskService);

  protected readonly emptyBlocks = [];

  protected readonly state$: Observable<LoadState<ExecutionView>> = inject(ActivatedRoute).paramMap.pipe(
    map(params => params.get('taskId')),
    filter((taskId): taskId is string => taskId !== null),
    distinctUntilChanged(),
    switchMap(taskId =>
      poll(() => this.tasks.getTree(taskId), EXECUTION_REFRESH_MS).pipe(
        takeWhile(tree => !tree.isCompleted, true),
        map(tree => ({ status: 'success', data: { tree, status: taskStatus(tree), steps: stepProgress(tree) } }) as const),
        startWith({ status: 'loading' } as const),
        catchError(error => of({ status: 'error', message: taskErrorMessage(error) } as const)),
      ),
    ),
  );
}
