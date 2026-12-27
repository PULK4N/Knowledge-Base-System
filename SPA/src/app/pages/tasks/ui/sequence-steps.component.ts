import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Agent, AgentHierarchy } from '../../administration/data-access/agents.models';
import { SandboxTarget } from '../../projects/data-access/project-sandbox.models';
import { AgentDraft, StepDraft, newAgent, newStep, sandboxAgents } from './task-draft';

/** Edits the steps of a sequence and the agents that work together in each step. */
@Component({
  selector: 'app-sequence-steps',
  templateUrl: './sequence-steps.component.html',
  styleUrls: ['../../projects/ui/project-pages.css', './sequence-steps.component.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SequenceStepsComponent {
  readonly steps = input.required<readonly StepDraft[]>();
  /** The sandboxes of the selected project. */
  readonly targets = input.required<readonly SandboxTarget[]>();
  readonly agents = input.required<readonly Agent[]>();
  readonly hierarchy = input.required<AgentHierarchy>();
  readonly stepsChanged = output<readonly StepDraft[]>();

  protected hasTarget(sandboxId: string): boolean {
    return this.targets().some(target => target.sandbox.id === sandboxId);
  }

  protected agentsIn(sandboxId: string): readonly Agent[] {
    const target = this.targets().find(item => item.sandbox.id === sandboxId);
    return target ? sandboxAgents(target.sandbox.agentId, this.hierarchy(), this.agents()) : [];
  }

  protected isListed(agents: readonly Agent[], agentId: string): boolean {
    return agents.some(agent => agent.id === agentId);
  }

  protected addStep(): void {
    this.stepsChanged.emit([...this.steps(), newStep(this.targets())]);
  }

  protected removeStep(step: StepDraft): void {
    this.stepsChanged.emit(this.steps().filter(item => item !== step));
  }

  /** Swaps the step with the one before it. */
  protected moveUp(index: number): void {
    const steps = [...this.steps()];
    [steps[index - 1], steps[index]] = [steps[index], steps[index - 1]];
    this.stepsChanged.emit(steps);
  }

  protected addAgent(step: StepDraft): void {
    this.replaceAgents(step, [...step.agents, newAgent(this.targets())]);
  }

  protected removeAgent(step: StepDraft, agent: AgentDraft): void {
    this.replaceAgents(step, step.agents.filter(item => item !== agent));
  }

  protected changeAgent(step: StepDraft, agent: AgentDraft, change: Partial<AgentDraft>): void {
    this.replaceAgents(
      step,
      step.agents.map(item => (item === agent ? { ...item, ...change } : item)),
    );
  }

  /** Another sandbox may not accept the chosen agent, so its own agent is selected. */
  protected changeSandbox(step: StepDraft, agent: AgentDraft, sandboxId: string): void {
    const target = this.targets().find(item => item.sandbox.id === sandboxId);
    this.changeAgent(step, agent, { sandboxId, agentId: target?.sandbox.agentId ?? '' });
  }

  private replaceAgents(step: StepDraft, agents: readonly AgentDraft[]): void {
    this.stepsChanged.emit(this.steps().map(item => (item === step ? { ...item, agents } : item)));
  }
}
