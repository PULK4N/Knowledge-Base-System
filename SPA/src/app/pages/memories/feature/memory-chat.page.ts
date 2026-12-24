import { AsyncPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  Observable,
  catchError,
  distinctUntilChanged,
  filter,
  finalize,
  map,
  merge,
  of,
  scan,
  shareReplay,
  startWith,
  switchMap,
} from 'rxjs';
import { LoadState, toUserMessage } from '../../../core/http/load-state';
import { SandboxTarget, UnsentMessage } from '../../projects/data-access/project-sandbox.models';
import { SandboxMessageFormComponent, UNSENT_MESSAGE_STATE } from '../../projects/ui/sandbox-message-form.component';
import { MarkdownContentComponent } from '../../skills/ui/markdown-content.component';
import { MemoryLiveService } from '../data-access/memory-live.service';
import { MemoryLightConversation, MemoryTaskRoot } from '../data-access/memory.models';
import { MemoryService } from '../data-access/memory.service';
import { MemoryPromptRowComponent } from './memory-prompt-row.component';
import { memoryTitle } from './memory-title';
import { PromptMap } from './prompt-map';
import { SessionTasksComponent } from './session-tasks.component';

interface SessionHeader {
  readonly title: string;
  readonly summary: string;
  readonly threadId: string;
  /** The sandbox the session ran in, with its project; the reply box sends only there. */
  readonly sandboxTarget: SandboxTarget | null;
  /** Empty for a session that never took part in an agent task assignment. */
  readonly taskRoots: readonly MemoryTaskRoot[];
  readonly messageCount: number;
  readonly firstPromptTimestamp: string | null;
  readonly lastPromptTimestamp: string | null;
}

interface SessionView {
  readonly memoryId: string;
  readonly header: SessionHeader;
  /** The same array until a prompt is added, so existing rows are not touched. */
  readonly promptIds: readonly string[];
  readonly prompts: PromptMap;
}

function toHeader(conversation: MemoryLightConversation): SessionHeader {
  const prompts = conversation.prompts;

  return {
    title: memoryTitle(conversation),
    summary: conversation.summary,
    threadId: conversation.threadId,
    sandboxTarget: conversation.sandboxTarget,
    taskRoots: conversation.taskRoots,
    messageCount: prompts.reduce((count, prompt) => count + prompt.messages.length, 0),
    firstPromptTimestamp: prompts[0]?.promptStartTimestamp ?? null,
    lastPromptTimestamp: prompts.at(-1)?.promptStartTimestamp ?? null,
  };
}

/** Every refetch returns a new target object; only a different sandbox should rebuild the reply box. */
function sameTarget(previous: SandboxTarget | null, next: SandboxTarget | null): boolean {
  return (
    previous?.projectId === next?.projectId &&
    previous?.projectName === next?.projectName &&
    previous?.sandbox.id === next?.sandbox.id &&
    previous?.sandbox.repositoryPath === next?.sandbox.repositoryPath
  );
}

/** A failed refetch keeps the session on screen; only a failed first load shows the error. */
function keepLoaded(
  previous: LoadState<MemoryLightConversation>,
  next: LoadState<MemoryLightConversation>,
): LoadState<MemoryLightConversation> {
  return next.status === 'error' && previous.status === 'success' ? previous : next;
}

@Component({
  selector: 'app-memory-chat-page',
  imports: [
    AsyncPipe,
    DatePipe,
    MarkdownContentComponent,
    MemoryPromptRowComponent,
    RouterLink,
    SandboxMessageFormComponent,
    SessionTasksComponent,
  ],
  templateUrl: './memory-chat.page.html',
  styleUrl: './memory-chat.page.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemoryChatPage {
  private readonly route = inject(ActivatedRoute);
  private readonly memories = inject(MemoryService);
  private readonly live = inject(MemoryLiveService);

  protected readonly emptyBlocks = [];

  /** Read from the navigation, not from the browser history, so a reload does not bring the text back. */
  protected readonly unsent = (inject(Router).currentNavigation()?.extras.state?.[UNSENT_MESSAGE_STATE] ??
    null) as UnsentMessage | null;

  /**
   * Fetches the light session on open and again on every live update. Each
   * fetch is merged into the prompt map, which emits only to changed prompts.
   */
  protected readonly state$: Observable<LoadState<SessionView>> =
    this.route.paramMap.pipe(
      map(params => params.get('memoryId')),
      filter((memoryId): memoryId is string => memoryId !== null),
      distinctUntilChanged(),
      switchMap(memoryId => {
        const prompts = new PromptMap();
        const loading: LoadState<MemoryLightConversation> = { status: 'loading' };

        return merge(of(undefined), this.live.updates$(memoryId)).pipe(
          switchMap(() =>
            this.memories.getLight(memoryId).pipe(
              map(conversation => ({ status: 'success', data: conversation }) as const),
              catchError(error =>
                of({ status: 'error', message: toUserMessage(error) } as const),
              ),
            ),
          ),
          scan(keepLoaded, loading),
          startWith(loading),
          map((state): LoadState<SessionView> =>
            state.status === 'success'
              ? {
                  status: 'success',
                  data: {
                    memoryId,
                    header: toHeader(state.data),
                    promptIds: prompts.apply(state.data.prompts),
                    prompts,
                  },
                }
              : state,
          ),
          finalize(() => prompts.complete()),
        );
      }),
      shareReplay({ bufferSize: 1, refCount: true }),
    );

  /**
   * The sandbox the session ran in, as the only reply target: the reply can't go anywhere
   * else. The session brings it along, so live refetches emit only when it changes. Empty
   * when the session names no sandbox, or names one that no longer exists.
   */
  protected readonly replyTargets$: Observable<readonly SandboxTarget[]> = this.state$.pipe(
    // An API older than the sandbox target sends no field at all.
    map(state => (state.status === 'success' ? (state.data.header.sandboxTarget ?? null) : null)),
    distinctUntilChanged(sameTarget),
    map(target => (target ? [target] : [])),
    shareReplay({ bufferSize: 1, refCount: true }),
  );
}
