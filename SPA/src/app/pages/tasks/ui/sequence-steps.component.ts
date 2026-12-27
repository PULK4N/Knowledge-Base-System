import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Agent, AgentHierarchy } from '../../administration/data-access/agents.models';
import { SandboxTarget } from '../../projects/data-access/project-sandbox.models';
import { AgentDraft, ScriptDraft, StepDraft, newAgent, newScript, newStep, sandboxAgents } from './task-draft';

/** Edits the steps of a sequence and the agents and scripts that run together in each step. */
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
  /** The folders of the selected project where scripts can run. */
  readonly repositoryPaths = input.required<readonly string[]>();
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
    this.stepsChanged.emit([...this.steps(), newStep({ targets: this.targets(), repositoryPaths: this.repositoryPaths() })]);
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
    this.replace(step, { agents: [...step.agents, newAgent(this.targets())] });
  }

  protected removeAgent(step: StepDraft, agent: AgentDraft): void {
    this.replace(step, { agents: step.agents.filter(item => item !== agent) });
  }

  protected changeAgent(step: StepDraft, agent: AgentDraft, change: Partial<AgentDraft>): void {
    this.replace(step, {
      agents: step.agents.map(item => (item === agent ? { ...item, ...change } : item)),
    });
  }

  /** Another sandbox may not accept the chosen agent, so its own agent is selected. */
  protected changeSandbox(step: StepDraft, agent: AgentDraft, sandboxId: string): void {
    const target = this.targets().find(item => item.sandbox.id === sandboxId);
    this.changeAgent(step, agent, { sandboxId, agentId: target?.sandbox.agentId ?? '' });
  }

  protected addScript(step: StepDraft): void {
    this.replace(step, { scripts: [...step.scripts, newScript(this.repositoryPaths())] });
  }

  protected removeScript(step: StepDraft, script: ScriptDraft): void {
    this.replace(step, { scripts: step.scripts.filter(item => item !== script) });
  }

  protected changeScript(step: StepDraft, script: ScriptDraft, change: Partial<ScriptDraft>): void {
    this.replace(step, {
      scripts: step.scripts.map(item => (item === script ? { ...item, ...change } : item)),
    });
  }

  private replace(step: StepDraft, change: Partial<StepDraft>): void {
    this.stepsChanged.emit(this.steps().map(item => (item === step ? { ...item, ...change } : item)));
  }
}
