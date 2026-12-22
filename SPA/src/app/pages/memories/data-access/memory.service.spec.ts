import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { MemoryService, memorySearchKeywords } from './memory.service';

describe('MemoryService', () => {
  let service: MemoryService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(MemoryService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists memories with the model filter and maps the API identity', async () => {
    const resultPromise = firstValueFrom(
      service.search({
        page: 2,
        pageSize: 5,
        search: '',
        semanticSearch: '',
        model: 'claude-opus-5-5',
        hasSummary: true,
        minimumPromptCount: 3,
        sortBy: 'PromptCount',
        sortDirection: 'Ascending',
      }),
    );
    const request = http.expectOne(
      candidate =>
        candidate.url === '/api/memories' &&
        candidate.params.get('page') === '2' &&
        candidate.params.get('pageSize') === '5' &&
        !candidate.params.has('search') &&
        candidate.params.get('model') === 'claude-opus-5-5' &&
        candidate.params.get('hasSummary') === 'true' &&
        candidate.params.get('minimumPromptCount') === '3' &&
        candidate.params.get('sortBy') === 'PromptCount' &&
        candidate.params.get('sortDirection') === 'Ascending',
    );

    request.flush({
      items: [
        {
          memoryId: 'memory-1',
          threadId: 'thread-1',
          sessionTitle: 'Replay-safe payloads',
          summary: 'Implemented replay-safe event payloads.',
          promptCount: 8,
          firstPromptTimestamp: '2026-08-01T08:00:00Z',
          lastPromptTimestamp: '2026-08-01T09:00:00Z',
          summaryTimestamp: '2026-08-01T09:05:00Z',
          lastActivityTimestamp: '2026-08-01T09:05:00Z',
          models: ['claude-opus-5-5'],
        },
      ],
      page: 2,
      pageSize: 5,
      totalCount: 6,
      totalPages: 2,
      hasPreviousPage: true,
      hasNextPage: false,
    });

    const result = await resultPromise;
    expect(result.items[0]).toEqual({
      id: 'memory-1',
      threadId: 'thread-1',
      sessionTitle: 'Replay-safe payloads',
      summary: 'Implemented replay-safe event payloads.',
      promptCount: 8,
      firstPromptTimestamp: '2026-08-01T08:00:00Z',
      lastPromptTimestamp: '2026-08-01T09:00:00Z',
      summaryTimestamp: '2026-08-01T09:05:00Z',
      lastActivityTimestamp: '2026-08-01T09:05:00Z',
      models: ['claude-opus-5-5'],
    });
  });

  it.each([
    ['  outbox   retry ', '', null, ['outbox', 'retry']],
    ['', ' what did we decide? ', 'what did we decide?', []],
    ['outbox', 'what did we decide?', 'what did we decide?', ['outbox']],
  ])(
    'sends text search %j and vector search %j to the hybrid endpoint',
    async (search, semanticSearch, expectedQuery, expectedKeywords) => {
      const resultPromise = firstValueFrom(
        service.search({
          page: 1,
          pageSize: 10,
          search,
          semanticSearch,
          model: '',
          hasSummary: null,
          minimumPromptCount: null,
          sortBy: 'Relevance',
          sortDirection: 'Descending',
        }),
      );
      const request = http.expectOne(
        candidate => candidate.url === '/api/memories/hybrid-search',
      );

      expect(request.request.params.get('query')).toBe(expectedQuery);
      expect(request.request.params.getAll('keywords') ?? []).toEqual(
        expectedKeywords,
      );
      expect(request.request.params.has('model')).toBe(false);
      expect(request.request.params.get('sortBy')).toBe('Relevance');
      request.flush({
        items: [],
        page: 1,
        pageSize: 10,
        totalCount: 0,
        totalPages: 0,
        hasPreviousPage: false,
        hasNextPage: false,
      });

      expect((await resultPromise).items).toEqual([]);
    },
  );

  it('limits the text search to the API keyword limits', () => {
    const keywords = memorySearchKeywords(
      [...Array.from({ length: 25 }, (_, index) => `w${index}`), 'x'.repeat(150)]
        .join(' '),
    );

    expect(keywords).toHaveLength(20);
    expect(keywords[0]).toBe('w0');
    expect(memorySearchKeywords('x'.repeat(150))).toEqual(['x'.repeat(100)]);
  });

  it('reads the model list once per session', async () => {
    const first = firstValueFrom(service.models());
    http.expectOne('/api/memories/models').flush(['claude-opus-5-5']);

    expect(await first).toEqual(['claude-opus-5-5']);
    expect(await firstValueFrom(service.models())).toEqual([
      'claude-opus-5-5',
    ]);
    http.expectNone('/api/memories/models');
  });

  it('loads a conversation and normalizes message roles and payloads', async () => {
    const resultPromise = firstValueFrom(
      service.getConversation('memory-1'),
    );
    const request = http.expectOne(
      '/api/memories/memory-1/conversation',
    );

    expect(request.request.method).toBe('GET');
    request.flush({
      memoryId: 'memory-1',
      threadId: '33333333-3333-3333-3333-333333333333',
      sessionTitle: '',
      summary: 'The chat refactored the outbox.',
      summaryTimestamp: '2026-08-22T12:00:00Z',
      firstPromptTimestamp: '2026-08-22T10:00:00Z',
      lastPromptTimestamp: '2026-08-22T11:00:00Z',
      messages: [
        {
          promptId: 'prompt-1',
          hookIndex: 0,
          timestamp: '2026-08-22T10:00:00Z',
          hookEventName: 'UserPromptSubmit',
          role: 'user',
          message: 'Refactor the outbox',
          payloadJson: '{"session_id":"019f"}',
        },
        {
          promptId: 'prompt-2',
          hookIndex: 0,
          timestamp: '2026-08-22T11:00:00Z',
          hookEventName: 'SessionStart',
          role: 'unknown-role',
          message: '',
          payloadJson: 'not json',
        },
      ],
      toolCalls: [
        {
          promptId: 'prompt-1',
          toolCallIndex: 0,
          timestamp: '2026-08-22T10:00:00Z',
          toolName: 'Read',
          toolUseId: 'toolu_01',
          description: 'Read the entry point',
          payloadJson: '{"tool_input":{"file_path":"Program.cs"}}',
        },
      ],
    });

    const conversation = await resultPromise;
    expect(conversation.messages[0].id).toBe('prompt-1:0');
    expect(conversation.messages[0].role).toBe('user');
    expect(conversation.messages[0].payloadJson).toBe(
      '{\n  "session_id": "019f"\n}',
    );
    expect(conversation.messages[1].role).toBe('hook');
    expect(conversation.messages[1].payloadJson).toBe('not json');
    expect(conversation.toolCalls[0].id).toBe('prompt-1:0');
    expect(conversation.toolCalls[0].toolName).toBe('Read');
    expect(conversation.toolCalls[0].description).toBe('Read the entry point');
    expect(conversation.toolCalls[0].payloadJson).toBe(
      '{\n  "tool_input": {\n    "file_path": "Program.cs"\n  }\n}',
    );
  });

  it('searches tool-call content and filters by tool name', async () => {
    const resultPromise = firstValueFrom(
      service.searchToolCalls({
        page: 1,
        pageSize: 25,
        search: '  command ls  ',
        toolName: 'Bash',
        sortBy: 'ToolName',
        sortDirection: 'Ascending',
      }),
    );
    const request = http.expectOne(
      candidate =>
        candidate.url === '/api/memories/tool-calls' &&
        candidate.params.get('page') === '1' &&
        candidate.params.get('pageSize') === '25' &&
        candidate.params.get('search') === 'command ls' &&
        candidate.params.get('toolName') === 'Bash' &&
        candidate.params.get('sortBy') === 'ToolName' &&
        candidate.params.get('sortDirection') === 'Ascending',
    );

    request.flush({
      items: [
        {
          memoryId: 'memory-1',
          threadId: 'thread-1',
          promptId: 'prompt-1',
          toolCallIndex: 2,
          timestamp: '2026-08-01T09:00:00Z',
          toolName: 'Bash',
          toolUseId: 'tool-use-1',
          description: 'List files',
          payloadJson: '{"command":"ls"}',
        },
      ],
      page: 1,
      pageSize: 25,
      totalCount: 1,
      totalPages: 1,
      hasPreviousPage: false,
      hasNextPage: false,
    });

    const result = await resultPromise;
    const toolCall = result.items[0];
    expect(toolCall.id).toBe('memory-1:prompt-1:2');
    expect(toolCall.toolName).toBe('Bash');
    expect(toolCall.payloadJson).toBe('{\n  "command": "ls"\n}');
  });

  it('omits an empty tool search from the request', async () => {
    const resultPromise = firstValueFrom(
      service.searchToolCalls({
        page: 1,
        pageSize: 25,
        search: '   ',
        toolName: '   ',
        sortBy: 'Timestamp',
        sortDirection: 'Descending',
      }),
    );
    const request = http.expectOne(
      candidate =>
        candidate.url === '/api/memories/tool-calls' &&
        !candidate.params.has('search'),
    );

    request.flush({
      items: [],
      page: 1,
      pageSize: 25,
      totalCount: 0,
      totalPages: 0,
      hasPreviousPage: false,
      hasNextPage: false,
    });

    expect((await resultPromise).items).toEqual([]);
  });

  it('reads the light conversation, keys messages by prompt and hook and keeps commentaries apart', async () => {
    const resultPromise = firstValueFrom(service.getLight('memory 1'));

    http.expectOne('/api/memories/memory%201/prompts/light').flush({
      memoryId: 'memory 1',
      threadId: 'thread-1',
      sessionTitle: 'Title',
      summary: 'Summary',
      sandboxId: 'sandbox-1',
      sandboxTarget: {
        projectId: 'project-1',
        projectName: 'KB',
        sandbox: { id: 'sandbox-1', agentId: 'agent-1', agentCli: 'Codex', repositoryPath: '/repos/kb' },
      },
      prompts: [
        {
          promptId: 'prompt-1',
          promptStartTimestamp: '2026-12-13T08:00:00Z',
          model: null,
          inputTokens: null,
          cachedInputTokens: null,
          cacheWriteInputTokens: null,
          outputTokens: null,
          reasoningOutputTokens: null,
          messages: [
            { hookIndex: 0, hookEventName: 'UserPromptSubmit', role: 'user', text: 'Go' },
            { hookIndex: 2, hookEventName: 'Stop', role: 'unknown', text: 'Done' },
          ],
          commentaries: [{ itemId: 'item-1', timestamp: '2026-12-13T08:00:05Z', text: 'Checking' }],
          toolCallCount: 3,
          hookRecordCount: 4,
        },
      ],
    });

    const result = await resultPromise;
    expect(result.sandboxId).toBe('sandbox-1');
    expect(result.sandboxTarget?.sandbox.repositoryPath).toBe('/repos/kb');
    // An API older than agent tasks sends no task fields.
    expect([result.taskId, result.rootTaskId, result.taskRoots]).toEqual([null, null, []]);
    expect(result.prompts[0].toolCallCount).toBe(3);
    expect(result.prompts[0].messages.map(message => [message.id, message.role])).toEqual([
      ['prompt-1:0', 'user'],
      ['prompt-1:2', 'hook'],
    ]);
    expect(result.prompts[0].commentaries).toEqual([
      { itemId: 'item-1', timestamp: '2026-12-13T08:00:05Z', text: 'Checking' },
    ]);
  });

  it('reads the tool calls of one prompt', async () => {
    const resultPromise = firstValueFrom(
      service.getPromptToolCalls('memory-1', 'prompt-1'),
    );

    http.expectOne('/api/memories/memory-1/prompts/prompt-1/tools').flush([
      { toolCallIndex: 0, toolName: 'Read', toolUseId: 'toolu_1', description: 'Read it', payloadJson: '{}' },
    ]);

    expect(await resultPromise).toEqual([
      {
        id: 'prompt-1:0',
        toolCallIndex: 0,
        toolName: 'Read',
        toolUseId: 'toolu_1',
        description: 'Read it',
        payloadJson: '{}',
      },
    ]);
  });

  it('reads the raw hooks of one prompt', async () => {
    const resultPromise = firstValueFrom(
      service.getPromptHooks('memory-1', 'prompt-1'),
    );

    http.expectOne('/api/memories/memory-1/prompts/prompt-1/hooks').flush([
      { hookIndex: 1, hookEventName: 'Stop', payloadJson: '{}' },
    ]);

    expect(await resultPromise).toEqual([
      { id: 'prompt-1:1', hookIndex: 1, hookEventName: 'Stop', payloadJson: '{}' },
    ]);
  });
});
