import { ChangeDetectionStrategy, Component, input, linkedSignal, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ProjectPermission } from '../data-access/project-permissions.models';
import { HostAction } from '../data-access/project-sandbox.models';
import { ActionDraft, actionDraftError } from './project-sandbox';

/** The form for one host action; it checks the draft and emits it, the parent saves it. */
@Component({
  selector: 'app-host-action-editor',
  imports: [FormsModule],
  templateUrl: './host-action-editor.component.html',
  styleUrls: ['./project-pages.css', './project-sandbox.component.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HostActionEditorComponent {
  readonly initial = input.required<ActionDraft>();
  readonly actions = input.required<readonly HostAction[]>();
  readonly permissions = input.required<readonly ProjectPermission[]>();
  /** The edited action, or null for a new one. */
  readonly editingId = input<string | null>(null);
  readonly saving = input(false);

  readonly saved = output<ActionDraft>();
  readonly cancelled = output<void>();

  /** A copy the form changes in place; a new initial draft starts over. */
  protected readonly draft = linkedSignal(() => ({ ...this.initial() }));
  protected readonly error = signal<string | null>(null);

  protected save(): void {
    const draft = this.draft();
    const error = actionDraftError(draft, this.actions(), this.editingId());
    this.error.set(error);
    if (!error) this.saved.emit({ ...draft });
  }
}
