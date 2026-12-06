import { AsyncPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  inject,
  input,
  signal,
} from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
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
import { MutationRequest, mutationStates } from './mutation-state';
import {
  PermissionsView,
  buildPermissionsView,
  grantedInOrder,
  permissionKeyError,
  togglePermission,
} from './project-permissions';

type PermissionMutation = 'add' | 'remove' | 'save';

/**
 * The project's own permissions as tags, and every agent with a checkbox per permission.
 * Edit user unlocks one row; Save replaces that agent's permissions on the project.
 */
@Component({
  selector: 'app-project-permissions',
  imports: [AsyncPipe],
  templateUrl: './project-permissions.component.html',
  styleUrls: ['./project-pages.css', './project-permissions.component.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectPermissionsComponent {
  private readonly permissionsService = inject(ProjectPermissionsService);
  private readonly agents = inject(AgentsService);
  private readonly mutations = new Subject<MutationRequest<PermissionMutation>>();
  private readonly reloads = new Subject<void>();

  readonly project = input.required<PolicyProjectDetails>();

  protected readonly keyError = signal<string | null>(null);
  protected readonly confirmingPermissionId = signal<string | null>(null);
  protected readonly editingUserId = signal<string | null>(null);
  protected readonly draft = signal<ReadonlySet<string>>(new Set());

  protected readonly view$: Observable<LoadState<PermissionsView>> = toObservable(this.project).pipe(
    map(project => project.id),
    distinctUntilChanged(),
    switchMap(projectId =>
      this.reloads.pipe(
        startWith(undefined),
        switchMap(() =>
          combineLatest([this.agents.watchAll(), this.permissionsService.get(projectId)]).pipe(
            map(([agents, permissions]) => ({
              status: 'success' as const,
              data: buildPermissionsView(agents, permissions),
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

  protected addPermission(view: PermissionsView, input: HTMLInputElement): void {
    const error = permissionKeyError(input.value, view.permissions);
    this.keyError.set(error);
    if (error) return;

    this.mutations.next({
      kind: 'add',
      request: this.permissionsService.add(this.project().id, input.value),
      done: () => {
        input.value = '';
        this.reloads.next();
      },
    });
  }

  protected removePermission(permissionId: string): void {
    this.mutations.next({
      kind: 'remove',
      request: this.permissionsService.remove(this.project().id, permissionId),
      done: () => {
        this.confirmingPermissionId.set(null);
        this.reloads.next();
      },
    });
  }

  protected editUser(userId: string, grantedIds: ReadonlySet<string>): void {
    this.editingUserId.set(userId);
    this.draft.set(grantedIds);
  }

  protected toggle(permissionId: string): void {
    this.draft.update(granted => togglePermission(granted, permissionId));
  }

  protected cancelEdit(): void {
    this.editingUserId.set(null);
  }

  protected saveUser(view: PermissionsView, userId: string): void {
    this.mutations.next({
      kind: 'save',
      request: this.permissionsService.setUserPermissions(
        this.project().id,
        userId,
        grantedInOrder(this.draft(), view.permissions),
      ),
      done: () => {
        this.editingUserId.set(null);
        this.reloads.next();
      },
    });
  }
}
