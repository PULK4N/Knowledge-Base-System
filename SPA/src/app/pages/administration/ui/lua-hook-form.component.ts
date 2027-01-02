import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors } from '@angular/forms';
import { HookEvent, LuaHook, LuaHookDraft, LuaHookRunResult, LuaHookTest, LuaHookTestData } from '../data-access/lua-hooks.models';

export type LuaHookTestState =
  | { readonly status: 'idle' | 'running' }
  | { readonly status: 'finished'; readonly result: LuaHookRunResult }
  | { readonly status: 'error'; readonly message: string };

export type TestDataSaveState =
  | { readonly status: 'idle' | 'saving' | 'saved' }
  | { readonly status: 'error'; readonly message: string };

const SCRIPT_TEMPLATE = `function run(event, state, config)
  log.info("Received " .. event.name)
end
`;
const EVENT_TEMPLATE = `{
  "id": "test:1",
  "name": "AgentTaskCompletedV1",
  "data": {}
}`;

function required(control: AbstractControl): ValidationErrors | null {
  return String(control.value).trim() ? null : { required: true };
}

function json(control: AbstractControl): ValidationErrors | null {
  try {
    JSON.parse(control.value);
    return null;
  } catch {
    return { json: true };
  }
}

/** Creates or edits a hook, and runs the script as typed, saved or not, with custom values. */
@Component({
  selector: 'app-lua-hook-form',
  imports: [ReactiveFormsModule],
  templateUrl: './lua-hook-form.component.html',
  styleUrls: ['../admin-controls.css', './lua-hook-form.component.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LuaHookFormComponent {
  @Input() saving = false;
  @Input() events: readonly HookEvent[] = [];
  @Input() test: LuaHookTestState = { status: 'idle' };
  @Input() testDataSave: TestDataSaveState = { status: 'idle' };
  @Input() set hook(value: LuaHook | null) {
    this.isNew = value === null;
    this.form.reset({
      name: value?.name ?? '',
      eventName: value?.eventName ?? '',
      script: value?.script ?? SCRIPT_TEMPLATE,
      isEnabled: value?.isEnabled ?? true,
    });
    this.testValues.reset({ event: value?.testEvent || EVENT_TEMPLATE, state: value?.testState || '{}' });
  }
  @Output() readonly saved = new EventEmitter<LuaHookDraft>();
  @Output() readonly testRequested = new EventEmitter<LuaHookTest>();
  @Output() readonly testDataSaved = new EventEmitter<LuaHookTestData>();
  @Output() readonly cancelled = new EventEmitter<void>();

  protected isNew = true;

  protected readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [required] }),
    eventName: new FormControl('', { nonNullable: true, validators: [required] }),
    script: new FormControl(SCRIPT_TEMPLATE, { nonNullable: true, validators: [required] }),
    isEnabled: new FormControl(true, { nonNullable: true }),
  });

  protected readonly testValues = new FormGroup({
    event: new FormControl(EVENT_TEMPLATE, { nonNullable: true, validators: [json] }),
    state: new FormControl('{}', { nonNullable: true, validators: [json] }),
  });

  protected submit(): void {
    if (this.saving || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    this.saved.emit({ ...value, name: value.name.trim(), eventName: value.eventName.trim() });
  }

  protected runTest(): void {
    if (this.testValues.invalid || this.test.status === 'running') return;
    const { event, state } = this.testValues.getRawValue();
    this.testRequested.emit({
      script: this.form.controls.script.value, event: JSON.parse(event), state: JSON.parse(state),
    });
  }

  /** Pristine again means: the values on screen are the ones sent to be saved. */
  protected saveTestData(): void {
    if (this.testValues.invalid || this.testDataSave.status === 'saving') return;
    const { event, state } = this.testValues.getRawValue();
    this.testValues.markAsPristine();
    this.testDataSaved.emit({ testEvent: event, testState: state });
  }
}
