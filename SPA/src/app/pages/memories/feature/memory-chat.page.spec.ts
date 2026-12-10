import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { provideKnowledgeMarkdown } from '../../../shared/markdown/markdown.providers';
import { MemoryConversation } from '../data-access/memory.models';
import { SandboxTarget } from '../../projects/data-access/project-sandbox.models';
import { ProjectSandboxService } from '../../projects/data-access/project-sandbox.service';
import { MemoryService } from '../data-access/memory.service';
import { MemoryChatPage } from './memory-chat.page';

const conversation: MemoryConversation = {
  memoryId: 'memory-1',
  threadId: '33333333-3333-3333-3333-333333333333',
  sessionTitle: 'Outbox refactor',
  summary: 'The chat refactored the outbox.',
  summaryTimestamp: '2026-08-22T12:00:00Z',
  firstPromptTimestamp: '2026-08-22T10:00:00Z',
  lastPromptTimestamp: '2026-08-22T11:00:00Z',
  messages: [
    {
      id: 'prompt-1:0',
      promptId: 'prompt-1',
      hookIndex: 0,
      timestamp: '2026-08-22T10:00:00Z',
      hookEventName: 'UserPromptSubmit',
      role: 'user',
      message: 'Refactor the **outbox**',
      payloadJson: '{\n  "session_id": "019f"\n}',
    },
    {
      id: 'prompt-1:1',
      promptId: 'prompt-1',
      hookIndex: 1,
      timestamp: '2026-08-22T10:00:00Z',
      hookEventName: 'Stop',
      role: 'assistant',
      message: 'Refactored it.',
      payloadJson: '{\n  "session_id": "019f"\n}',
    },
    {
      id: 'prompt-2:0',
      promptId: 'prompt-2',
      hookIndex: 0,
      timestamp: '2026-08-22T11:00:00Z',
      hookEventName: 'SessionStart',
      role: 'hook',
      message: '',
      payloadJson: '{\n  "source": "compact"\n}',
    },
  ],
  toolCalls: [
    {
      id: 'prompt-1:0',
      promptId: 'prompt-1',
      toolCallIndex: 0,
      timestamp: '2026-08-22T10:00:00Z',
      toolName: 'Read',
      toolUseId: 'toolu_01',
      description: 'Read the entry point',
      payloadJson: '{\n  "tool_input": {\n    "file_path": "Program.cs"\n  }\n}',
    },
    {
      id: 'prompt-1:1',
      promptId: 'prompt-1',
      toolCallIndex: 1,
      timestamp: '2026-08-22T10:00:00Z',
      toolName: 'Edit',
      toolUseId: 'toolu_02',
      description: '',
      payloadJson: '{\n  "tool_input": {\n    "file_path": "Program.cs"\n  }\n}',
    },
  ],
};

describe('MemoryChatPage', () => {
  let harness: RouterTestingHarness;
  let memories: { getConversation: ReturnType<typeof vi.fn> };

  beforeEach(async () => {
    memories = { getConversation: vi.fn(() => of(conversation)) };

    await TestBed.configureTestingModule({
      imports: [MemoryChatPage],
      providers: [
        provideRouter([
          { path: 'memories/:memoryId', component: MemoryChatPage },
        ]),
        ...provideKnowledgeMarkdown(),
        { provide: MemoryService, useValue: memories },
        { provide: ProjectSandboxService, useValue: { listTargets: () => of([]) } },
      ],
    }).compileComponents();

    harness = await RouterTestingHarness.create('/memories/memory-1');
  });

  it('renders prompts and assistant messages as a Markdown chat', () => {
    const element = harness.routeNativeElement as HTMLElement;

    expect(memories.getConversation).toHaveBeenCalledWith('memory-1');
    const messages = Array.from(element.querySelectorAll('.chat-message'));
    expect(messages).toHaveLength(3);
    expect(messages[0].classList).toContain('role-user');
    expect(messages[1].classList).toContain('role-assistant');
    expect(
      messages[0].querySelector('.markdown-document strong')?.textContent,
    ).toBe('outbox');
    expect(messages[1].textContent).toContain('Refactored it.');
    expect(element.querySelector('.page-heading')?.textContent).toBe(
      'Outbox refactor',
    );
    expect(element.textContent).not.toContain('33333333');
  });

  it('keeps the raw payload collapsed until it is expanded', () => {
    const element = harness.routeNativeElement as HTMLElement;
    const payload = element.querySelector(
      '.chat-message .message-payload',
    ) as HTMLDetailsElement;

    expect(payload.open).toBe(false);
    expect(payload.textContent).toContain('Raw payload');

    payload.open = true;
    harness.detectChanges();

    expect(payload.querySelector('pre')?.textContent).toContain('session_id');
  });

  it('lists the tool executions of a prompt under its user message', () => {
    const element = harness.routeNativeElement as HTMLElement;
    const messages = Array.from(element.querySelectorAll('.chat-message'));
    const toolCalls = messages[0].querySelector(
      '.message-tool-calls',
    ) as HTMLDetailsElement;

    expect(toolCalls.open).toBe(false);
    expect(toolCalls.textContent).toContain('Tool executions (2)');
    expect(messages[1].querySelector('.message-tool-calls')).toBeNull();
    expect(messages[2].querySelector('.message-tool-calls')).toBeNull();

    toolCalls.open = true;
    harness.detectChanges();

    const names = Array.from(
      toolCalls.querySelectorAll('.tool-call .tool-name'),
    ).map(name => name.textContent?.trim());
    expect(names).toEqual(['Read', 'Edit']);
    const descriptions = Array.from(
      toolCalls.querySelectorAll('.tool-call .tool-description'),
    ).map(description => description.textContent?.trim());
    expect(descriptions).toEqual(['Read the entry point']);
    expect(toolCalls.textContent).not.toContain('toolu_01');

    const firstToolCall = toolCalls.querySelector(
      '.tool-call details',
    ) as HTMLDetailsElement;
    expect(firstToolCall.open).toBe(false);

    firstToolCall.open = true;
    harness.detectChanges();

    expect(firstToolCall.querySelector('pre')?.textContent).toContain(
      'Program.cs',
    );
  });

  it('explains a hook that carries no conversation text', () => {
    const element = harness.routeNativeElement as HTMLElement;
    const hookMessage = element.querySelectorAll('.chat-message')[2];

    expect(hookMessage.classList).toContain('role-hook');
    expect(hookMessage.textContent).toContain(
      'This hook carries no prompt or assistant message.',
    );
    expect(hookMessage.textContent).toContain('SessionStart');
  });
});

describe('MemoryChatPage reply box', () => {
  const target = (id: string, repositoryPath: string): SandboxTarget => ({
    projectId: 'project-1',
    projectName: 'KB',
    sandbox: { id, agentId: `agent-${id}`, agentCli: 'Codex', repositoryPath },
  });

  const sandboxConversation = (payloadJson: string): MemoryConversation => ({
    ...conversation,
    messages: [{ ...conversation.messages[0], payloadJson }],
    toolCalls: [],
  });

  async function render(payloadJson: string): Promise<HTMLElement> {
    await TestBed.configureTestingModule({
      imports: [MemoryChatPage],
      providers: [
        provideRouter([{ path: 'memories/:memoryId', component: MemoryChatPage }]),
        ...provideKnowledgeMarkdown(),
        { provide: MemoryService, useValue: { getConversation: () => of(sandboxConversation(payloadJson)) } },
        {
          provide: ProjectSandboxService,
          useValue: { listTargets: () => of([target('s1', '/repos/api'), target('s2', '/repos/spa')]) },
        },
      ],
    }).compileComponents();

    const harness = await RouterTestingHarness.create('/memories/memory-1');
    return harness.routeNativeElement as HTMLElement;
  }

  it('sends replies only to the sandbox the conversation ran in', async () => {
    const element = await render('{"cwd":"/workspace","kb_sandbox_id":"s2"}');

    const reply = element.querySelector('.chat-reply');
    expect(reply?.querySelector('.reply-sandbox')?.textContent).toContain('KB: /repos/spa');
    expect(reply?.querySelector('select')).toBeNull();
    expect(reply?.querySelector('textarea')).not.toBeNull();
  });

  it.each([
    ['names no sandbox', '{"cwd":"/workspace"}'],
    ['names a sandbox that no longer exists', '{"cwd":"/workspace","kb_sandbox_id":"gone"}'],
  ])('has no reply box when the conversation %s', async (_case, payloadJson) => {
    const element = await render(payloadJson);

    expect(element.querySelector('.chat-reply')).toBeNull();
  });
});
