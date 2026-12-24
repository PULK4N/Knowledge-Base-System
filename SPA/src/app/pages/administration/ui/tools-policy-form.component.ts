import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { ToolsPolicy } from '../data-access/tools-policy.models';

@Component({
  selector: 'app-tools-policy-form',
  imports: [ReactiveFormsModule],
  templateUrl: './tools-policy-form.component.html',
  styleUrls: ['../admin-controls.css'],
  styles: [`
    .variables { display: flex; flex-wrap: wrap; gap: 6px; }
    .variables button { min-height: 32px; padding: 4px 8px; }
    textarea, .variables button { font: 13px/1.55 monospace; }
    fieldset { display: grid; gap: 14px; }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ToolsPolicyFormComponent {
  private variables: ToolsPolicy['variables'] = {};
  protected names: string[] = [];
  protected readonly template = new FormControl('', { nonNullable: true });
  protected readonly form = new FormGroup({ template: this.template });

  @Input() saving = false;
  @Input({ required: true }) set settings(value: ToolsPolicy) {
    this.variables = value.variables;
    this.names = Object.keys(this.variables);
    this.template.reset(value.template);
  }
  @Output() readonly saveRequested = new EventEmitter<ToolsPolicy>();

  protected insert(editor: HTMLTextAreaElement, name: string): void {
    const cursor = editor.selectionStart + name.length;
    editor.setRangeText(name);
    this.template.setValue(editor.value);
    this.template.markAsDirty();
    editor.focus();
    editor.setSelectionRange(cursor, cursor);
  }

  protected submit(): void {
    if (!this.saving) {
      this.saveRequested.emit({ template: this.template.value, variables: this.variables });
    }
  }
}
