import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output, signal } from '@angular/core';
import { LuaHookListItem } from '../data-access/lua-hooks.models';

@Component({
  selector: 'app-lua-hook-list',
  imports: [DatePipe],
  templateUrl: './lua-hook-list.component.html',
  styleUrls: ['../admin-controls.css', './lua-hook-list.component.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LuaHookListComponent {
  @Input({ required: true }) hooks: readonly LuaHookListItem[] = [];
  @Input() disabled = false;
  @Output() readonly editRequested = new EventEmitter<LuaHookListItem>();
  @Output() readonly switchRequested = new EventEmitter<LuaHookListItem>();
  @Output() readonly deleteConfirmed = new EventEmitter<LuaHookListItem>();

  /** The hook whose Delete waits for a confirm; only one row asks at a time. */
  protected readonly confirmingId = signal<string | null>(null);

  protected confirmDelete(hook: LuaHookListItem): void {
    this.confirmingId.set(null);
    this.deleteConfirmed.emit(hook);
  }
}
