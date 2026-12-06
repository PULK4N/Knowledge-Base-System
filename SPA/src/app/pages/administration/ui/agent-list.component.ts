import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output, signal } from '@angular/core';
import { Agent } from '../data-access/agents.models';

@Component({
  selector: 'app-agent-list',
  templateUrl: './agent-list.component.html',
  styleUrl: './agent-list.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AgentListComponent {
  @Input({ required: true }) agents: readonly Agent[] = [];
  @Input() disabled = false;
  @Output() readonly editRequested = new EventEmitter<Agent>();
  @Output() readonly keyRequested = new EventEmitter<Agent>();
  @Output() readonly deleteConfirmed = new EventEmitter<Agent>();

  /** The agent whose Delete waits for a confirm; only one row asks at a time. */
  protected readonly confirmingId = signal<string | null>(null);

  protected confirmDelete(agent: Agent): void {
    this.confirmingId.set(null);
    this.deleteConfirmed.emit(agent);
  }
}
