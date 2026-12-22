import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, Input, inject } from '@angular/core';
import { ReplaySubject, Subject, catchError, combineLatest, distinctUntilChanged, exhaustMap, map, of, startWith, switchMap } from 'rxjs';
import { toCommandErrorMessage } from '../../../core/http/load-state';
import { Agent } from '../data-access/agents.models';
import { AgentsService } from '../data-access/agents.service';
import { hierarchyChoices } from './agent-hierarchy';

interface Save {
  readonly children: readonly string[];
  readonly revision: number;
}

@Component({
  selector: 'app-agent-hierarchy',
  imports: [AsyncPipe],
  templateUrl: './agent-hierarchy.component.html',
  styleUrls: ['../admin-controls.css', './agent-hierarchy.component.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AgentHierarchyComponent {
  private readonly api = inject(AgentsService);
  private readonly agentId$ = new ReplaySubject<string>(1);
  private readonly accounts$ = new ReplaySubject<readonly Agent[]>(1);
  protected readonly requests = new Subject<Save | null>();

  @Input({ required: true }) set agentId(value: string) { this.agentId$.next(value); }
  @Input({ required: true }) set accounts(value: readonly Agent[]) { this.accounts$.next(value); }

  private readonly graph$ = this.agentId$.pipe(
    distinctUntilChanged(),
    switchMap(id => this.requests.pipe(
      startWith(null),
      exhaustMap(request => (request
        ? this.api.setDelegations(id, request.children, request.revision)
        : this.api.hierarchy()
      ).pipe(
        map(graph => ({ status: 'ready' as const, graph, id, saved: !!request })),
        startWith({ status: 'busy' as const, saving: !!request }),
        catchError(error => of({ status: 'error' as const, message: toCommandErrorMessage(error) })),
      )),
    )),
  );

  protected readonly view$ = combineLatest([this.graph$, this.accounts$]).pipe(
    map(([state, agents]) => state.status === 'ready' ? {
      ...state,
      selected: state.graph.allowedDelegations[state.id] ?? [],
      ...hierarchyChoices(state.graph, state.id, agents),
    } : state),
  );

  protected save(form: HTMLFormElement, revision: number): void {
    this.requests.next({ revision, children: new FormData(form).getAll('children').map(String) });
  }
}
