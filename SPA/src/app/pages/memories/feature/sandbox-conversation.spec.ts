import { MemoryConversation } from '../data-access/memory.models';
import { isSandboxConversation } from './sandbox-conversation';

const conversation = (...payloads: string[]): MemoryConversation => ({
  memoryId: 'm',
  threadId: 't',
  sessionTitle: '',
  summary: '',
  summaryTimestamp: null,
  firstPromptTimestamp: null,
  lastPromptTimestamp: null,
  toolCalls: [],
  messages: payloads.map((payloadJson, index) => ({
    id: `${index}`,
    promptId: 'p',
    hookIndex: index,
    timestamp: '2026-12-06T10:00:00Z',
    hookEventName: 'UserPromptSubmit',
    role: 'user',
    message: '',
    payloadJson,
  })),
});

describe('isSandboxConversation', () => {
  it.each([
    [['{"cwd":"/workspace"}'], true],
    [['not json', '{"cwd":"/workspace/API"}'], true],
    [['{"cwd":"/home/me/workspace"}', '{"cwd":5}', '{}', 'null'], false],
    [[], false],
  ])('reads %o as %s', (payloads, expected) => {
    expect(isSandboxConversation(conversation(...payloads))).toBe(expected);
  });
});
