import { AsyncPipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import {
  Observable,
  Subject,
  catchError,
  combineLatest,
  distinctUntilChanged,
  map,
  of,
  shareReplay,
  startWith,
  switchMap,
} from 'rxjs';
import { LoadState, toCommandErrorMessage, toUserMessage } from '../../../core/http/load-state';
import { AgentsService } from '../../administration/data-access/agents.service';
import { PolicyProjectDetails } from '../../policies/data-access/policy.models';
import { ProjectPermissionsService } from '../data-access/project-permissions.service';
import { HostAction, Sandbox } from '../data-access/project-sandbox.models';
import { ProjectSandboxService } from '../data-access/project-sandbox.service';
import { HostActionEditorComponent } from './host-action-editor.component';
import { MutationRequest, mutationStates } from './mutation-state';
import {
  ActionDraft,
  SandboxDraft,
  SandboxView,
  actionDraftFrom,
  buildSandboxView,
  newActionDraft,
  newSandboxDraft,
  sandboxDraftError,
  sandboxDraftFrom,
  toActionRequest,
} from './project-sandbox';
import { SandboxMessageFormComponent } from './sandbox-message-form.component';

type SandboxMutation = 'coordinator' | 'auto-create' | 'save-action' | 'remove-action' | 'save-sandbox' | 'remove-sandbox';

/** Marks the editor of a new action or sandbox. */
const NEW = 'new';

/**
 * The project's sandboxes, the host actions their agents may request, and the switch that
 * lets the host runner create the sandbox containers.
 */
@Component({
  selector: 'app-project-sandbox',
  imports: [AsyncPipe, FormsModule, HostActionEditorComponent, NgTemplateOutlet, SandboxMessageFormComponent],
  templateUrl: './project-sandbox.component.html',
  styleUrls: ['./project-pages.css', './project-sandbox.component.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectSandboxComponent {
  private readonly sandboxService = inject(ProjectSandboxService);
  private readonly permissionsService = inject(ProjectPermissionsService);
  private readonly agents = inject(AgentsService);
  private readonly mutations = new Subject<MutationRequest<SandboxMutation>>();
  private readonly reloads = new Subject<void>();

  readonly project = input.required<PolicyProjectDetails>();

  protected readonly newId = NEW;
  protected readonly editingActionId = signal<string | null>(null);
  protected readonly actionDraft = signal<ActionDraft>(newActionDraft());
  protected readonly editingSandboxId = signal<string | null>(null);
  protected readonly sandboxDraft = signal<SandboxDraft>(newSandboxDraft([]));
  protected readonly sandboxError = signal<string | null>(null);
  protected readonly confirmingId = signal<string | null>(null);
  protected readonly messagingSandboxId = signal<string | null>(null);
  protected readonly changingCoordinator = signal(false);

  protected readonly view$: Observable<LoadState<SandboxView>> = toObservable(this.project).pipe(
    map(project => project.id),
    distinctUntilChanged(),
    switchMap(projectId =>
      this.reloads.pipe(
        startWith(undefined),
        switchMap(() =>
          combineLatest([
            this.sandboxService.get(projectId),
            this.agents.watchAll(),
            this.permissionsService.get(projectId),
          ]).pipe(
            map(([configuration, agents, permissions]) => ({
              status: 'success' as const,
              data: buildSandboxView(configuration, agents, permissions.permissions),
            })),
            catchError(error => of({ status: 'error' as const, message: toUserMessage(error) })),
          ),
        ),
        startWith({ status: 'loading' as const }),
      ),
    ),
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  protected readonly mutation$ = mutationStates(this.mutations, toCommandErrorMessage);

  protected setCoordinator(coordinatorAgentId: string): void {
    this.run('coordinator', this.sandboxService.setCoordinator(this.project().id, coordinatorAgentId), () =>
      this.changingCoordinator.set(false),
    );
  }

  protected setAutoCreate(enabled: boolean): void {
    this.run('auto-create', this.sandboxService.setAutoCreate(this.project().id, enabled));
  }

  protected addAction(): void {
    this.actionDraft.set(newActionDraft());
    this.editingActionId.set(NEW);
  }

  protected editAction(action: HostAction): void {
    this.actionDraft.set(actionDraftFrom(action));
    this.editingActionId.set(action.id);
  }

  protected saveAction(draft: ActionDraft): void {
    const actionId = this.editingActionId();
    const request = toActionRequest(draft);
    this.run(
      'save-action',
      actionId === NEW || actionId === null
        ? this.sandboxService.addAction(this.project().id, request)
        : this.sandboxService.updateAction(this.project().id, actionId, request),
      () => this.editingActionId.set(null),
    );
  }

  protected removeAction(actionId: string): void {
    this.run('remove-action', this.sandboxService.removeAction(this.project().id, actionId));
  }

  protected addSandbox(view: SandboxView): void {
    this.sandboxDraft.set(newSandboxDraft(view.configuration.repositoryPaths));
    this.sandboxError.set(null);
    this.editingSandboxId.set(NEW);
  }

  protected editSandbox(sandbox: Sandbox): void {
    this.sandboxDraft.set(sandboxDraftFrom(sandbox));
    this.sandboxError.set(null);
    this.editingSandboxId.set(sandbox.id);
  }

  protected saveSandbox(): void {
    const sandboxId = this.editingSandboxId();
    const editingId = sandboxId === NEW ? null : sandboxId;
    const draft = this.sandboxDraft();
    const error = sandboxDraftError(draft);
    this.sandboxError.set(error);
    if (error) return;

    this.run(
      'save-sandbox',
      editingId === null
        ? this.sandboxService.addSandbox(this.project().id, { ...draft })
        : this.sandboxService.updateSandbox(this.project().id, editingId, { ...draft }),
      () => this.editingSandboxId.set(null),
    );
  }

  protected removeSandbox(sandboxId: string): void {
    this.run('remove-sandbox', this.sandboxService.removeSandbox(this.project().id, sandboxId));
  }

  protected toggleMessage(sandboxId: string): void {
    this.messagingSandboxId.update(current => (current === sandboxId ? null : sandboxId));
  }

  private run(kind: SandboxMutation, request: Observable<unknown>, done?: () => void): void {
    this.mutations.next({
      kind,
      request,
      done: () => {
        this.confirmingId.set(null);
        done?.();
        this.reloads.next();
      },
    });
  }
}
