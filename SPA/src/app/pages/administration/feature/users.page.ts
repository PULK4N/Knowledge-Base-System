import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import {
  Observable,
  Subject,
  catchError,
  combineLatest,
  exhaustMap,
  map,
  merge,
  of,
  scan,
  shareReplay,
  startWith,
  switchMap,
} from 'rxjs';
import { LoadState, toCommandErrorMessage, toUserMessage } from '../../../core/http/load-state';
import { Agent, AgentDraft } from '../data-access/agents.models';
import { AgentsService } from '../data-access/agents.service';
import { AgentFormComponent } from '../ui/agent-form.component';
import { AgentListComponent } from '../ui/agent-list.component';
import { SessionKeyDialogComponent } from '../ui/session-key-dialog.component';
import { ChangePasswordDialogComponent } from './change-password-dialog.component';
import { AgentHierarchyComponent } from './agent-hierarchy.component';
import { AgentsEvent, initialAgentsState, reduceAgents } from './agents-state';
import { SessionKeyEvent, closedSessionKey, reduceSessionKey } from './session-key-state';

interface SaveRequest {
  readonly agent: Agent | null;
  readonly draft: AgentDraft;
}

@Component({
  selector: 'app-users-page',
  imports: [
    AsyncPipe,
    AgentHierarchyComponent,
    AgentFormComponent,
    AgentListComponent,
    ChangePasswordDialogComponent,
    SessionKeyDialogComponent,
  ],
  templateUrl: './users.page.html',
  styleUrls: ['../admin-controls.css', './agent-editor.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UsersPage {
  protected showHierarchy = false;
  private readonly agents = inject(AgentsService);
  private readonly reloadRequests = new Subject<void>();
  private readonly editorEvents = new Subject<AgentsEvent>();
  private readonly saveRequests = new Subject<SaveRequest>();
  private readonly keyRequests = new Subject<Agent>();
  private readonly deleteRequests = new Subject<Agent>();
  private readonly keyDialogClosed = new Subject<void>();

  private readonly load$ = this.reloadRequests.pipe(
    startWith(undefined),
    switchMap(() => this.agents.watchAll().pipe(
      map(data => ({ status: 'success', data }) as LoadState<readonly Agent[]>),
      startWith({ status: 'loading' } as LoadState<readonly Agent[]>),
      catchError(error => of({ status: 'error', message: toUserMessage(error) } as LoadState<readonly Agent[]>)),
    )),
  );

  private readonly save$: Observable<AgentsEvent> = this.saveRequests.pipe(
    exhaustMap(({ agent, draft }) => {
      const save$: Observable<AgentsEvent> = agent
        ? this.agents.update(agent.id, draft).pipe(
            map(saved => ({ type: 'updated', agent: saved }) as AgentsEvent),
          )
        : this.agents.create(draft).pipe(
            map(created => ({ type: 'created', agent: created }) as AgentsEvent),
          );
      return save$.pipe(
        startWith({ type: 'submitted' } as AgentsEvent),
        catchError(() => of({
          type: 'failed',
          message: agent
            ? 'The agent could not be saved. The username may already be taken.'
            : 'The agent could not be created. The username may already be taken.',
        } as AgentsEvent)),
      );
    }),
  );

  private readonly delete$: Observable<AgentsEvent> = this.deleteRequests.pipe(
    exhaustMap(agent => this.agents.delete(agent.id).pipe(
      map(() => ({ type: 'deleted', agent }) as AgentsEvent),
      startWith({ type: 'submitted' } as AgentsEvent),
      catchError(error => of({
        type: 'failed',
        message: `Agent ${agent.userName} could not be deleted. ${toCommandErrorMessage(error)}`,
      } as AgentsEvent)),
    )),
  );

  private readonly state$ = merge(this.editorEvents, this.save$, this.delete$).pipe(
    scan(reduceAgents, initialAgentsState),
    startWith(initialAgentsState),
  );

  private readonly sessionKey$ = merge(
    this.keyRequests.pipe(
      exhaustMap(agent => this.agents.generateSessionKey(agent.id).pipe(
        map(sessionKey => ({ type: 'generated', sessionKey }) as SessionKeyEvent),
        startWith({ type: 'requested', agent } as SessionKeyEvent),
        catchError(() => of({
          type: 'failed',
          message: 'The session key could not be generated. Please try again.',
        } as SessionKeyEvent)),
      )),
    ),
    this.keyDialogClosed.pipe(map(() => ({ type: 'closed' }) as SessionKeyEvent)),
  ).pipe(
    scan(reduceSessionKey, closedSessionKey),
    startWith(closedSessionKey),
  );

  protected readonly vm$ = combineLatest({
    load: this.load$,
    state: this.state$,
    sessionKey: this.sessionKey$,
  }).pipe(
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  protected reload(): void { this.reloadRequests.next(); }
  protected openCreate(): void { this.editorEvents.next({ type: 'create-opened' }); }
  protected openEdit(agent: Agent): void {
    this.showHierarchy = false;
    this.editorEvents.next({ type: 'edit-opened', agent });
  }
  protected closeEditor(): void { this.editorEvents.next({ type: 'editor-closed' }); }
  protected save(agent: Agent | null, draft: AgentDraft): void { this.saveRequests.next({ agent, draft }); }
  protected generateKey(agent: Agent): void { this.keyRequests.next(agent); }
  protected deleteAgent(agent: Agent): void { this.deleteRequests.next(agent); }
  protected closeKeyDialog(): void { this.keyDialogClosed.next(); }
}
