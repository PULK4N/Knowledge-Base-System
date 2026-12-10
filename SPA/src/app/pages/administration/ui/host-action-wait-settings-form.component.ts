import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  HOST_ACTION_WAIT_MINUTES,
  HostActionWaitSettings,
} from '../data-access/host-action-wait-settings.models';

@Component({
  selector: 'app-host-action-wait-settings-form',
  imports: [ReactiveFormsModule],
  templateUrl: './host-action-wait-settings-form.component.html',
  styleUrl: './code-review-settings-form.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HostActionWaitSettingsFormComponent {
  @Input() saving = false;
  @Input({ required: true }) set settings(value: HostActionWaitSettings) {
    this.form.reset({ defaultWaitMinutes: value.defaultWaitMinutes });
  }
  @Output() readonly saveRequested = new EventEmitter<HostActionWaitSettings>();

  protected readonly limits = HOST_ACTION_WAIT_MINUTES;
  protected readonly form = new FormGroup({
    defaultWaitMinutes: new FormControl(50, {
      nonNullable: true,
      validators: [Validators.required, Validators.min(HOST_ACTION_WAIT_MINUTES.min),
        Validators.max(HOST_ACTION_WAIT_MINUTES.max),
        control => Number.isInteger(control.value) ? null : { integer: true }],
    }),
  });

  protected submit(): void {
    if (this.saving || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.saveRequested.emit(this.form.getRawValue());
  }
}
