import { AsyncPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';
import { Subject, tap } from 'rxjs';
import { toCommandErrorMessage } from '../../../core/http/load-state';
import { SandboxMessageSent, SandboxTarget, UnsentMessage } from '../data-access/project-sandbox.models';
import { ProjectSandboxService } from '../data-access/project-sandbox.service';
import { MutationRequest, mutationStates } from './mutation-state';

/** The key of the {@link UnsentMessage} in the state of the navigation to a new session. */
export const UNSENT_MESSAGE_STATE = 'unsentMessage';

/**
 * Sends a message to a sandbox agent through the KB. Without a thread the agent starts a new session, which
 * is then opened; with a thread the message continues it, and the running turn can be stopped. With several
 * sandboxes, the user picks one. The page does not know whether a turn runs, so the stop buttons always show
 * and the sandbox answers when there is nothing to stop.
 */
@Component({
  selector: 'app-sandbox-message-form',
  imports: [AsyncPipe],
  templateUrl: './sandbox-message-form.component.html',
  styleUrl: './project-pages.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SandboxMessageFormComponent {
  private readonly sandboxes = inject(ProjectSandboxService);
  private readonly router = inject(Router);
  private readonly requests = new Subject<MutationRequest<'send' | 'interrupt' | 'stop'>>();

  readonly targets = input.required<readonly SandboxTarget[]>();
  readonly threadId = input<string | null>(null);
  readonly hint = input('Message for the agent');
  /** Fills the form with a text that already failed to send, and shows why. */
  readonly unsent = input<UnsentMessage | null>(null);

  /** The only sandbox is chosen for the user. */
  protected readonly selectedId = linkedSignal(() =>
    this.targets().length === 1 ? this.targets()[0].sandbox.id : '',
  );
  protected readonly text = linkedSignal(() => this.unsent()?.text ?? '');
  protected readonly unsentError = linkedSignal(() => this.unsent()?.error ?? '');
  protected readonly notice = signal('');
  protected readonly selected = computed(() =>
    this.targets().find(target => target.sandbox.id === this.selectedId()) ?? null,
  );
  protected readonly canSend = computed(() => this.selected() !== null && this.text().trim().length > 0);

  protected readonly request$ = mutationStates(this.requests, toCommandErrorMessage);

  protected send(interrupt: boolean): void {
    const target = this.selected();
    const text = this.text();
    const threadId = this.threadId();
    if (!target || !text.trim()) return;

    this.clearMessages();
    this.requests.next({
      kind: interrupt ? 'interrupt' : 'send',
      request: this.sandboxes
        .sendMessage(target.projectId, target.sandbox.id, text, threadId, interrupt)
        .pipe(
          tap(sent => {
            this.text.set('');
            if (threadId === null) this.openSession(sent, text);
            else this.notice.set('Sent.');
          }),
        ),
    });
  }

  protected stop(): void {
    const target = this.selected();
    const threadId = this.threadId();
    if (!target || threadId === null) return;

    this.clearMessages();
    this.requests.next({
      kind: 'stop',
      request: this.sandboxes.stopSession(target.projectId, target.sandbox.id, threadId),
      done: () => this.notice.set('Stopped.'),
    });
  }

  private clearMessages(): void {
    this.notice.set('');
    this.unsentError.set('');
  }

  private openSession({ sessionId, error }: SandboxMessageSent, text: string): void {
    const unsent: UnsentMessage | null = error === null ? null : { sessionId, text, error };
    void this.router.navigate(['/sessions', sessionId], {
      state: unsent === null ? undefined : { [UNSENT_MESSAGE_STATE]: unsent },
    });
  }

  protected label(target: SandboxTarget): string {
    return `${target.projectName}: ${target.sandbox.repositoryPath}`;
  }
}
