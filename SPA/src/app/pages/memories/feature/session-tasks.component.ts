import { AsyncPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import {
  Observable,
  catchError,
  combineLatest,
  distinctUntilChanged,
  map,
  of,
  scan,
  shareReplay,
  startWith,
  switchMap,
} from 'rxjs';
import { LoadState } from '../../../core/http/load-state';
import { AgentTaskTree } from '../data-access/agent-task.models';
import { AgentTaskService } from '../data-access/agent-task.service';
import { MemoryTaskRoot } from '../data-access/memory.models';
import { TaskRow, chooseRoot, shortId, taskRows, taskTreeError } from './session-tasks';

interface TaskTreeView {
  readonly rows: readonly TaskRow[];
  /** The session's own task in the selected assignment. */
  readonly current: TaskRow | null;
}

/** A failed refresh keeps the tree on screen; only a failed first load shows the error. */
function keepLoaded(previous: LoadState<AgentTaskTree>, next: LoadState<AgentTaskTree>): LoadState<AgentTaskTree> {
  return next.status === 'error' && previous.status === 'success' ? previous : next;
}

/**
 * The task hierarchy and task notes of a session that took part in agent task assignments. Nothing is
 * requested until one of the two panels is opened; the tree is fetched again whenever the session updates.
 */
@Component({
  selector: 'app-session-tasks',
  imports: [AsyncPipe, DatePipe, RouterLink],
  templateUrl: './session-tasks.component.html',
  styleUrl: './session-tasks.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SessionTasksComponent {
  private readonly tasks = inject(AgentTaskService);

  readonly memoryId = input.required<string>();
  /** A new array on every session update, which refreshes an open tree. */
  readonly roots = input.required<readonly MemoryTaskRoot[]>();

  protected readonly hierarchyOpen = signal(false);
  protected readonly notesOpen = signal(false);
  private readonly chosenRoot = signal<string | null>(null);
  protected readonly rootId = computed(() => chooseRoot(this.roots(), this.chosenRoot()));
  protected readonly shortId = shortId;

  private readonly wanted$ = toObservable(computed(() => this.hierarchyOpen() || this.notesOpen()));
  private readonly roots$ = toObservable(this.roots);

  protected readonly view$: Observable<LoadState<TaskTreeView> | null> = combineLatest([
    this.wanted$,
    toObservable(this.rootId),
    toObservable(this.memoryId),
  ]).pipe(
    distinctUntilChanged(
      ([wanted, rootId, memoryId], [nextWanted, nextRootId, nextMemoryId]) =>
        wanted === nextWanted && rootId === nextRootId && memoryId === nextMemoryId,
    ),
    // switchMap drops a late answer for an assignment that is no longer selected.
    switchMap(([wanted, rootId, memoryId]) => {
      if (!wanted || !rootId) return of(null);
      const loading: LoadState<AgentTaskTree> = { status: 'loading' };
      return this.roots$.pipe(
        switchMap(() =>
          this.tasks.getTree(rootId).pipe(
            map(tree => ({ status: 'success', data: tree }) as const),
            catchError(error => of({ status: 'error', message: taskTreeError(error) } as const)),
          ),
        ),
        scan(keepLoaded, loading),
        startWith(loading),
        map((state): LoadState<TaskTreeView> => {
          if (state.status !== 'success') return state;
          const rows = taskRows(state.data, memoryId);
          return { status: 'success', data: { rows, current: rows.find(row => row.isCurrent) ?? null } };
        }),
      );
    }),
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  protected chooseRoot(rootId: string): void {
    this.chosenRoot.set(rootId);
  }
}
