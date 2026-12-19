import { AsyncPipe, DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import {
  BehaviorSubject,
  Observable,
  catchError,
  combineLatest,
  distinctUntilChanged,
  map,
  of,
  shareReplay,
  switchMap,
} from 'rxjs';
import { LoadState, toUserMessage } from '../../../core/http/load-state';
import { MarkdownContentComponent } from '../../skills/ui/markdown-content.component';
import {
  MemoryLightMessage,
  MemoryLightPrompt,
  MemoryMessageRole,
} from '../data-access/memory.models';
import { MemoryService } from '../data-access/memory.service';

const ROLE_LABELS: Readonly<Record<MemoryMessageRole, string>> = {
  user: 'Prompt',
  assistant: 'Assistant',
  hook: 'Hook',
};

/**
 * The message the prompt's tool executions are listed under: its first user
 * message, otherwise its first message.
 */
export function toolOwnerHookIndex(messages: readonly MemoryLightMessage[]): number | null {
  return (messages.find(message => message.role === 'user') ?? messages[0])?.hookIndex ?? null;
}

/**
 * The message the prompt's commentaries are shown before: its first assistant
 * message, the final answer. Null while the prompt has no answer yet, so the
 * commentaries go after its last message.
 */
export function commentaryAnchorHookIndex(messages: readonly MemoryLightMessage[]): number | null {
  return messages.find(message => message.role === 'assistant')?.hookIndex ?? null;
}

/**
 * The messages of one prompt of a live session. It redraws only when its own
 * stream emits, which happens when the prompt got a tool call or a hook
 * record. Tool executions and raw payloads load when opened and load again on
 * every emit while open.
 */
@Component({
  selector: 'li[appMemoryPromptRow]',
  imports: [AsyncPipe, DatePipe, MarkdownContentComponent, NgTemplateOutlet],
  templateUrl: './memory-prompt-row.component.html',
  styleUrl: './memory-prompt-row.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'chat-prompt' },
})
export class MemoryPromptRowComponent {
  private readonly memories = inject(MemoryService);

  readonly memoryId = input.required<string>();
  readonly prompt = input.required<Observable<MemoryLightPrompt>>();

  protected readonly emptyBlocks = [];

  protected readonly prompt$: Observable<MemoryLightPrompt> = toObservable(this.prompt).pipe(
    switchMap(prompt$ => prompt$),
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  private readonly toolsOpen$ = new BehaviorSubject(false);
  private readonly openPayloads$ = new BehaviorSubject<ReadonlySet<number>>(new Set());

  protected readonly toolCalls$ = this.whileOpen(this.toolsOpen$, promptId =>
    this.memories.getPromptToolCalls(this.memoryId(), promptId),
  );

  /** Raw payloads by hook index, loaded once for all open messages of the prompt. */
  protected readonly payloads$ = this.whileOpen(
    this.openPayloads$.pipe(map(open => open.size > 0)),
    promptId =>
      this.memories
        .getPromptHooks(this.memoryId(), promptId)
        .pipe(map(hooks => new Map(hooks.map(hook => [hook.hookIndex, hook.payloadJson])))),
  );

  protected readonly toolOwnerHookIndex = toolOwnerHookIndex;
  protected readonly commentaryAnchorHookIndex = commentaryAnchorHookIndex;

  protected roleLabel(role: MemoryMessageRole): string {
    return ROLE_LABELS[role];
  }

  protected toolsToggled(event: Event): void {
    this.toolsOpen$.next((event.target as HTMLDetailsElement).open);
  }

  protected payloadToggled(hookIndex: number, event: Event): void {
    const open = new Set(this.openPayloads$.value);
    if ((event.target as HTMLDetailsElement).open) open.add(hookIndex);
    else open.delete(hookIndex);
    this.openPayloads$.next(open);
  }

  /**
   * Null while closed or before the first answer. A reload after the prompt
   * changed keeps the previous result on screen until the new one arrives.
   */
  private whileOpen<T>(
    open$: Observable<boolean>,
    load: (promptId: string) => Observable<T>,
  ): Observable<LoadState<T> | null> {
    return combineLatest([open$.pipe(distinctUntilChanged()), this.prompt$]).pipe(
      switchMap(([open, prompt]) =>
        open
          ? load(prompt.promptId).pipe(
              map(data => ({ status: 'success', data }) as const),
              catchError(error =>
                of({ status: 'error', message: toUserMessage(error) } as const),
              ),
            )
          : of(null),
      ),
      shareReplay({ bufferSize: 1, refCount: true }),
    );
  }
}
