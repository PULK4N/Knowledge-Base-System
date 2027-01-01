import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import {
  Observable, Subject, catchError, combineLatest, exhaustMap, map, merge, of, scan, shareReplay, startWith, switchMap,
} from 'rxjs';
import { LoadState, toCommandErrorMessage, toUserMessage } from '../../../core/http/load-state';
import { LuaHook, LuaHookDraft, LuaHookListItem, LuaHookTest } from '../data-access/lua-hooks.models';
import { LuaHooksService } from '../data-access/lua-hooks.service';
import { LuaHookFormComponent, LuaHookTestState } from '../ui/lua-hook-form.component';
import { LuaHookListComponent } from '../ui/lua-hook-list.component';
import { LuaHooksEvent, initialLuaHooksState, reduceLuaHooks } from './lua-hooks-state';

interface SaveRequest {
  readonly id: string | null;
  readonly draft: LuaHookDraft;
}

@Component({
  selector: 'app-lua-hooks-page',
  imports: [AsyncPipe, LuaHookFormComponent, LuaHookListComponent],
  templateUrl: './lua-hooks.page.html',
  styleUrls: ['../admin-controls.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LuaHooksPage {
  private readonly hooks = inject(LuaHooksService);
  private readonly reloadRequests = new Subject<void>();
  private readonly editorEvents = new Subject<LuaHooksEvent>();
  private readonly editRequests = new Subject<LuaHookListItem>();
  private readonly saveRequests = new Subject<SaveRequest>();
  private readonly switchRequests = new Subject<LuaHookListItem>();
  private readonly deleteRequests = new Subject<LuaHookListItem>();
  private readonly testRequests = new Subject<LuaHookTest>();

  private readonly load$ = this.reloadRequests.pipe(
    startWith(undefined),
    switchMap(() => this.hooks.watchAll().pipe(
      map(data => ({ status: 'success', data }) as LoadState<readonly LuaHookListItem[]>),
      startWith({ status: 'loading' } as LoadState<readonly LuaHookListItem[]>),
      catchError(error => of({ status: 'error', message: toUserMessage(error) } as LoadState<readonly LuaHookListItem[]>)),
    )),
  );

  /** Without the list the event name can still be typed; the API refuses an unknown one. */
  private readonly events$ = this.hooks.events().pipe(catchError(() => of([])), startWith([]));

  private readonly state$ = merge(
    this.editorEvents,
    this.editRequests.pipe(switchMap(hook => this.command(this.hooks.get(hook.id), 'edit-opened'))),
    this.saveRequests.pipe(exhaustMap(({ id, draft }) =>
      this.command(id ? this.hooks.update(id, draft) : this.hooks.create(draft), 'saved'))),
    this.switchRequests.pipe(exhaustMap(hook =>
      this.command(this.hooks.setEnabled(hook.id, !hook.isEnabled), 'switched'))),
    this.deleteRequests.pipe(exhaustMap(hook => this.command(this.hooks.delete(hook.id), 'deleted'))),
  ).pipe(scan(reduceLuaHooks, initialLuaHooksState), startWith(initialLuaHooksState));

  /** A result belongs to the script it ran, so opening or closing an editor clears it. */
  private readonly test$: Observable<LuaHookTestState> = merge(
    this.testRequests,
    merge(this.editorEvents, this.editRequests).pipe(map(() => null)),
  ).pipe(
    switchMap(request => request === null ? of<LuaHookTestState>({ status: 'idle' }) : this.hooks.test(request).pipe(
      map((result): LuaHookTestState => ({ status: 'finished', result })),
      startWith<LuaHookTestState>({ status: 'running' }),
      catchError(error => of<LuaHookTestState>({ status: 'error', message: toCommandErrorMessage(error) })),
    )),
    startWith<LuaHookTestState>({ status: 'idle' }),
  );

  protected readonly vm$ = combineLatest({
    load: this.load$, events: this.events$, state: this.state$, test: this.test$,
  }).pipe(shareReplay({ bufferSize: 1, refCount: true }));

  protected reload(): void { this.reloadRequests.next(); }
  protected openCreate(): void { this.editorEvents.next({ type: 'create-opened' }); }
  protected openEdit(hook: LuaHookListItem): void { this.editRequests.next(hook); }
  protected closeEditor(): void { this.editorEvents.next({ type: 'editor-closed' }); }
  protected save(id: string | null, draft: LuaHookDraft): void { this.saveRequests.next({ id, draft }); }
  protected switchHook(hook: LuaHookListItem): void { this.switchRequests.next(hook); }
  protected deleteHook(hook: LuaHookListItem): void { this.deleteRequests.next(hook); }
  protected runTest(request: LuaHookTest): void { this.testRequests.next(request); }

  private command(
    request$: Observable<LuaHook>, type: 'edit-opened' | 'saved' | 'switched' | 'deleted',
  ): Observable<LuaHooksEvent> {
    return request$.pipe(
      map((hook): LuaHooksEvent => ({ type, hook })),
      startWith<LuaHooksEvent>({ type: 'submitted' }),
      catchError(error => of<LuaHooksEvent>({ type: 'failed', message: toCommandErrorMessage(error) })),
    );
  }
}
