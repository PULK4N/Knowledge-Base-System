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
import { Subject } from 'rxjs';
import { toCommandErrorMessage } from '../../../core/http/load-state';
import { SandboxTarget } from '../data-access/project-sandbox.models';
import { ProjectSandboxService } from '../data-access/project-sandbox.service';
import { MutationRequest, mutationStates } from './mutation-state';

/**
 * Sends a message to a sandbox agent through the KB. Without a thread the agent starts a new
 * one; with a thread the message continues it. With several sandboxes, the user picks one.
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
  private readonly sends = new Subject<MutationRequest<'send'>>();

  readonly targets = input.required<readonly SandboxTarget[]>();
  readonly threadId = input<string | null>(null);
  readonly hint = input('Message for the agent');

  /** The only sandbox is chosen for the user. */
  protected readonly selectedId = linkedSignal(() =>
    this.targets().length === 1 ? this.targets()[0].sandbox.id : '',
  );
  protected readonly text = signal('');
  protected readonly sentCount = signal(0);
  protected readonly selected = computed(() =>
    this.targets().find(target => target.sandbox.id === this.selectedId()) ?? null,
  );
  protected readonly canSend = computed(() => this.selected() !== null && this.text().trim().length > 0);

  protected readonly send$ = mutationStates(this.sends, toCommandErrorMessage);

  protected send(): void {
    const target = this.selected();
    if (!target || !this.text().trim()) return;

    this.sends.next({
      kind: 'send',
      request: this.sandboxes.sendMessage(target.projectId, target.sandbox.id, this.text(), this.threadId()),
      done: () => {
        this.text.set('');
        this.sentCount.update(count => count + 1);
      },
    });
  }

  protected label(target: SandboxTarget): string {
    return `${target.projectName}: ${target.sandbox.repositoryPath}`;
  }
}
