import { Agent, AgentHierarchy } from '../data-access/agents.models';

/** Work backwards once from the edited agent to find every choice that would form a cycle. */
export function hierarchyChoices(graph: AgentHierarchy, id: string, agents: readonly Agent[]) {
  const parents = new Map<string, string[]>();
  for (const [parent, children] of Object.entries(graph.allowedDelegations)) {
    for (const child of children) {
      const incoming = parents.get(child) ?? [];
      incoming.push(parent);
      parents.set(child, incoming);
    }
  }

  const names = new Map(agents.map(agent => [agent.id, agent.userName]));
  const paths = new Map([[id, names.get(id) ?? id]]);
  const pending = [id];
  for (const current of pending) {
    for (const parent of parents.get(current) ?? []) {
      if (paths.has(parent)) continue;
      paths.set(parent, `${names.get(parent) ?? parent} → ${paths.get(current)}`);
      pending.push(parent);
    }
  }
  return {
    incoming: agents.filter(agent => parents.get(id)?.includes(agent.id)),
    choices: agents.filter(agent => agent.id !== id).map(agent => ({
      agent, blockedPath: paths.get(agent.id),
    })),
  };
}
