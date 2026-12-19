import { MemoryLightPrompt } from '../data-access/memory.models';
import { PromptMap, promptChanged } from './prompt-map';

function prompt(
  promptId: string,
  toolCallCount = 0,
  hookRecordCount = 1,
  outputTokens: number | null = null,
  commentaryCount = 0,
): MemoryLightPrompt {
  return {
    promptId,
    promptStartTimestamp: '2026-12-13T08:00:00Z',
    model: null,
    inputTokens: null,
    cachedInputTokens: null,
    cacheWriteInputTokens: null,
    outputTokens,
    reasoningOutputTokens: null,
    messages: [],
    toolCallCount,
    hookRecordCount,
    commentaries: Array.from({ length: commentaryCount }, (_, index) => ({
      itemId: `item-${index}`,
      timestamp: '2026-12-19T10:00:00Z',
      text: 'Checking',
    })),
  };
}

describe('promptChanged', () => {
  it.each([
    [prompt('p', 1, 1), false],
    [prompt('p', 2, 1), true],
    [prompt('p', 1, 2), true],
    [prompt('p', 1, 1, 500), false],
    [prompt('p', 1, 1, null, 1), true],
  ])('compares only tool call, hook record and commentary counts', (next, changed) => {
    expect(promptChanged(prompt('p', 1, 1), next)).toBe(changed);
  });
});

describe('PromptMap', () => {
  it('adds new prompts and keeps the same ID array when none were added', () => {
    const map = new PromptMap();

    const first = map.apply([prompt('a')]);
    const second = map.apply([prompt('a', 1)]);
    const third = map.apply([prompt('a', 1), prompt('b')]);

    expect(first).toEqual(['a']);
    expect(second).toBe(first);
    expect(third).toEqual(['a', 'b']);
    expect(map.ids).toBe(third);
  });

  it('emits to a prompt only when its counts changed', () => {
    const map = new PromptMap();
    map.apply([prompt('a'), prompt('b')]);
    const emittedA: MemoryLightPrompt[] = [];
    const emittedB: MemoryLightPrompt[] = [];
    map.prompt$('a').subscribe(value => emittedA.push(value));
    map.prompt$('b').subscribe(value => emittedB.push(value));

    map.apply([prompt('a', 1), prompt('b', 0, 1, 900)]);

    expect(emittedA.map(value => value.toolCallCount)).toEqual([0, 1]);
    expect(emittedB).toHaveLength(1);
  });

  it('returns the same stream for an ID on every call', () => {
    const map = new PromptMap();
    map.apply([prompt('a')]);

    expect(map.prompt$('a')).toBe(map.prompt$('a'));
  });

  it('completes and drops prompts that are no longer listed', () => {
    const map = new PromptMap();
    map.apply([prompt('a'), prompt('b')]);
    let completed = false;
    map.prompt$('b').subscribe({ complete: () => (completed = true) });

    expect(map.apply([prompt('a')])).toEqual(['a']);
    expect(completed).toBe(true);
    expect(() => map.prompt$('b')).toThrow();
  });
});
