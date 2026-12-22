import { hierarchyChoices } from './agent-hierarchy';

describe('hierarchyChoices', () => {
  const agents = ['lead', 'dev', 'review', 'test', 'docs'].map(id => ({
    id, userName: id, displayName: id, permissions: [], isAdministrator: false, model: '', reasoning: '',
  }));

  it('shows direct parents and explains both direct and indirect cycles', () => {
    const view = hierarchyChoices({
      revision: 1, allowedDelegations: { lead: ['dev'], dev: ['review'], review: ['test'] },
    }, 'review', agents);
    expect(view.incoming.map(agent => agent.id)).toEqual(['dev']);
    expect(view.choices.map(choice => [choice.agent.id, choice.blockedPath])).toEqual([
      ['lead', 'lead → dev → review'], ['dev', 'dev → review'],
      ['test', undefined], ['docs', undefined],
    ]);
  });

  it('allows a second parent for a shared child', () => {
    const view = hierarchyChoices({ revision: 2, allowedDelegations: { dev: ['test'] } }, 'docs', agents);
    expect(view.incoming).toEqual([]);
    expect(view.choices.every(choice => !choice.blockedPath)).toBe(true);
  });
});
