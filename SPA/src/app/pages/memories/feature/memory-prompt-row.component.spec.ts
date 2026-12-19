import { MemoryLightMessage, MemoryMessageRole } from '../data-access/memory.models';
import { commentaryAnchorHookIndex } from './memory-prompt-row.component';

function message(hookIndex: number, role: MemoryMessageRole): MemoryLightMessage {
  return { id: `p:${hookIndex}`, hookIndex, hookEventName: 'Hook', role, text: 'text' };
}

describe('commentaryAnchorHookIndex', () => {
  it.each([
    [[message(0, 'user'), message(1, 'assistant'), message(2, 'assistant')], 1],
    [[message(0, 'user')], null],
    [[], null],
  ])('shows commentaries before the first assistant message, or last without one', (messages, expected) => {
    expect(commentaryAnchorHookIndex(messages)).toBe(expected);
  });
});
