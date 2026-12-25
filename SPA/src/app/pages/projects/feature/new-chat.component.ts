import { AsyncPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Observable, catchError, combineLatest, map, of, startWith } from 'rxjs';
import { LoadState, toUserMessage } from '../../../core/http/load-state';
import { PolicyService } from '../../policies/data-access/policy.service';
import { SandboxTarget } from '../data-access/project-sandbox.models';
import { ProjectSandboxService } from '../data-access/project-sandbox.service';
import { ChatProject, chatProjects } from '../ui/project-sandbox';
import { SandboxMessageFormComponent } from '../ui/sandbox-message-form.component';

/** The most projects the API returns in one page; sandboxes of later projects come last. */
const PROJECT_ORDER_SIZE = 100;

/** Starts a chat with a sandbox of a project. The latest edited project that has one is preselected. */
@Component({
  selector: 'app-new-chat',
  imports: [AsyncPipe, SandboxMessageFormComponent],
  templateUrl: './new-chat.component.html',
  styleUrls: ['../ui/project-pages.css', './new-chat.component.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewChatComponent {
  /** Empty, or no longer in the list, means the first one. */
  protected readonly projectId = signal('');
  protected readonly sandboxId = signal('');

  /** The projects as the project list orders them; the chat works without it. */
  private readonly projectOrder$: Observable<readonly string[]> = inject(PolicyService)
    .searchProjects({ page: 1, pageSize: PROJECT_ORDER_SIZE, search: '' })
    .pipe(
      map(result => result.items.map(project => project.id)),
      catchError(() => of([])),
    );

  protected readonly state$: Observable<LoadState<readonly ChatProject[]>> = combineLatest([
    inject(ProjectSandboxService).managedTargets(),
    this.projectOrder$,
  ]).pipe(
    map(([targets, order]) => ({ status: 'success', data: chatProjects(targets, order) }) as const),
    startWith({ status: 'loading' } as const),
    catchError((error: unknown) =>
      of({
        status: 'error',
        message:
          error instanceof HttpErrorResponse && error.status === 403
            ? 'Only an administrator can chat with sandboxes.'
            : toUserMessage(error),
      } as const),
    ),
  );

  protected selectedProject(projects: readonly ChatProject[]): ChatProject {
    return projects.find(project => project.id === this.projectId()) ?? projects[0];
  }

  protected selectedTarget({ targets }: ChatProject): SandboxTarget {
    return targets.find(target => target.sandbox.id === this.sandboxId()) ?? targets[0];
  }
}
