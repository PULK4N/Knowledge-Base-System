import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject, of, throwError } from 'rxjs';
import { provideKnowledgeMarkdown } from '../../../shared/markdown/markdown.providers';
import { SandboxTarget, UnsentMessage } from '../../projects/data-access/project-sandbox.models';
import { MemoryLiveService } from '../data-access/memory-live.service';
import {
  MemoryLightConversation,
  MemoryLightPrompt,
} from '../data-access/memory.models';
import { MemoryService } from '../data-access/memory.service';
import { MemoryChatPage } from './memory-chat.page';

// The test runner does not load the Mermaid script from angular.json.
beforeEach(() => {
  vi.stubGlobal('mermaid', { initialize: vi.fn(), run: vi.fn() });
});

afterEach(() => vi.unstubAllGlobals());

function prompt(
  promptId: string,
  toolCallCount: number,
  messages: MemoryLightPrompt['messages'],
): MemoryLightPrompt {
  return {
    promptId,
    promptStartTimestamp: '2026-08-22T10:00:00Z',
    model: 'claude-opus-5-5',
    inputTokens: null,
    cachedInputTokens: null,
    cacheWriteInputTokens: null,
    outputTokens: null,
    reasoningOutputTokens: null,
    messages,
    toolCallCount,
    hookRecordCount: messages.length,
    commentaries: [],
  };
}

const userMessage = (promptId: string, text: string) => ({
  id: `${promptId}:0`,
  hookIndex: 0,
  hookEventName: 'UserPromptSubmit',
  role: 'user' as const,
  text,
});

const assistantMessage = (promptId: string, text: string) => ({
  id: `${promptId}:1`,
  hookIndex: 1,
  hookEventName: 'Stop',
  role: 'assistant' as const,
  text,
});

function session(
  prompts: readonly MemoryLightPrompt[],
  sandboxId: string | null = null,
  sandboxTarget: SandboxTarget | null = null,
): MemoryLightConversation {
  return {
    memoryId: 'memory-1',
    threadId: '33333333-3333-3333-3333-333333333333',
    sessionTitle: 'Outbox refactor',
    summary: 'The chat refactored the outbox.',
    sandboxId,
    sandboxTarget,
    taskId: null,
    rootTaskId: null,
    taskRoots: [],
    prompts,
  };
}

const hookMessage = (promptId: string, hookIndex: number) => ({
  id: `${promptId}:${hookIndex}`,
  hookIndex,
  hookEventName: 'SessionStart',
  role: 'hook' as const,
  text: '',
});

const firstPrompt = prompt('prompt-1', 2, [
  userMessage('prompt-1', 'Refactor the **outbox**'),
  assistantMessage('prompt-1', 'Refactored it.'),
  hookMessage('prompt-1', 2),
]);

describe('MemoryChatPage', () => {
  let harness: RouterTestingHarness;
  let element: HTMLElement;
  let updates: Subject<void>;
  let memories: {
    getLight: ReturnType<typeof vi.fn>;
    getPromptToolCalls: ReturnType<typeof vi.fn>;
    getPromptHooks: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    updates = new Subject<void>();
    memories = {
      getLight: vi.fn(() => of(session([firstPrompt]))),
      getPromptToolCalls: vi.fn(() =>
        of([
          {
            id: 'prompt-1:0',
            toolCallIndex: 0,
            toolName: 'Read',
            toolUseId: 'toolu_01',
            description: 'Read the entry point',
            payloadJson: '{"file":"Program.cs"}',
          },
        ]),
      ),
      getPromptHooks: vi.fn(() =>
        of([
          { id: 'prompt-1:0', hookIndex: 0, hookEventName: 'UserPromptSubmit', payloadJson: '{"session_id":"019f"}' },
          { id: 'prompt-1:1', hookIndex: 1, hookEventName: 'Stop', payloadJson: '{"last_assistant_message":"Refactored it."}' },
        ]),
      ),
    };

    await TestBed.configureTestingModule({
      imports: [MemoryChatPage],
      providers: [
        provideRouter([{ path: 'sessions/:memoryId', component: MemoryChatPage }]),
        ...provideKnowledgeMarkdown(),
        { provide: MemoryService, useValue: memories },
        { provide: MemoryLiveService, useValue: { updates$: () => updates } },
      ],
    }).compileComponents();

    harness = await RouterTestingHarness.create('/sessions/memory-1');
    element = harness.routeNativeElement as HTMLElement;
  });

  const rows = () => Array.from(element.querySelectorAll('.chat-prompt'));

  // ngx-markdown renders after a macrotask.
  async function settle(): Promise<void> {
    harness.detectChanges();
    await harness.fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve));
    harness.detectChanges();
  }

  function open(details: HTMLDetailsElement): void {
    details.open = true;
    details.dispatchEvent(new Event('toggle'));
    harness.detectChanges();
  }

  it('renders the prompts of the session as a Markdown chat', () => {
    expect(memories.getLight).toHaveBeenCalledWith('memory-1');
    expect(rows()).toHaveLength(1);
    const messages = Array.from(element.querySelectorAll('.chat-message'));
    expect(messages).toHaveLength(3);
    expect(messages[0].classList).toContain('role-user');
    expect(messages[1].classList).toContain('role-assistant');
    expect(messages[0].querySelector('.markdown-document strong')?.textContent).toBe('outbox');
    expect(element.querySelector('.page-heading')?.textContent).toBe('Outbox refactor');
    expect(element.textContent).not.toContain('33333333');
    expect(element.textContent).not.toContain('claude-opus-5-5');
  });

  it('explains a hook that carries no conversation text', () => {
    const hook = element.querySelectorAll('.chat-message')[2];

    expect(hook.classList).toContain('role-hook');
    expect(hook.textContent).toContain('This hook carries no prompt or assistant message.');
    expect(hook.textContent).toContain('SessionStart');
  });

  it('fetches again on a live update, adds new prompts and keeps unchanged rows', async () => {
    const firstRow = rows()[0];
    memories.getLight.mockReturnValue(
      of(session([firstPrompt, prompt('prompt-2', 0, [userMessage('prompt-2', 'Next step')])])),
    );

    updates.next();
    await settle();

    expect(memories.getLight).toHaveBeenCalledTimes(2);
    expect(rows()).toHaveLength(2);
    expect(rows()[0]).toBe(firstRow);
    expect(rows()[1].textContent).toContain('Next step');
  });

  it('redraws a prompt only when its tool or hook record count changed', async () => {
    memories.getLight.mockReturnValue(
      of(session([{ ...firstPrompt, messages: [userMessage('prompt-1', 'Changed text')] }])),
    );
    updates.next();
    await settle();

    expect(rows()[0].textContent).toContain('Refactored it.');

    memories.getLight.mockReturnValue(
      of(session([{ ...firstPrompt, toolCallCount: 3, hookRecordCount: 3 }])),
    );
    updates.next();
    await settle();

    expect(rows()[0].textContent).toContain('Tool executions (3)');
  });

  it('lists tool executions under the user message and loads them when opened', async () => {
    const messages = Array.from(element.querySelectorAll('.chat-message'));
    const tools = messages[0].querySelector('.message-tool-calls') as HTMLDetailsElement;
    expect(tools.textContent).toContain('Tool executions (2)');
    expect(messages[1].querySelector('.message-tool-calls')).toBeNull();
    expect(memories.getPromptToolCalls).not.toHaveBeenCalled();

    open(tools);

    expect(memories.getPromptToolCalls).toHaveBeenCalledWith('memory-1', 'prompt-1');
    expect(tools.querySelector('.tool-name')?.textContent).toBe('Read');
    expect(tools.querySelector('.tool-description')?.textContent?.trim()).toBe('Read the entry point');

    memories.getLight.mockReturnValue(of(session([{ ...firstPrompt, toolCallCount: 3 }])));
    updates.next();
    await settle();

    expect(memories.getPromptToolCalls).toHaveBeenCalledTimes(2);
  });

  it('loads the raw payload of each message once for the prompt', () => {
    const payloads = Array.from(element.querySelectorAll('.message-payload')) as HTMLDetailsElement[];
    expect(payloads[0].textContent).toContain('Raw payload');

    open(payloads[0]);
    open(payloads[1]);

    expect(memories.getPromptHooks).toHaveBeenCalledTimes(1);
    expect(memories.getPromptHooks).toHaveBeenCalledWith('memory-1', 'prompt-1');
    expect(payloads[0].querySelector('pre')?.textContent).toContain('session_id');
    expect(payloads[1].querySelector('pre')?.textContent).toContain('last_assistant_message');
  });

  it('keeps the session on screen when a refetch fails', async () => {
    memories.getLight.mockReturnValue(throwError(() => new Error('offline')));

    updates.next();
    await settle();

    expect(rows()).toHaveLength(1);
    expect(element.textContent).not.toContain('could not be loaded');
  });
});

describe('MemoryChatPage reply box', () => {
  const target = (id: string, repositoryPath: string): SandboxTarget => ({
    projectId: 'project-1',
    projectName: 'KB',
    sandbox: { id, agentId: `agent-${id}`, agentCli: 'Codex', repositoryPath },
  });

  let updates: Subject<void>;
  let harness: RouterTestingHarness;

  async function render(sandboxId: string | null, sandboxTarget: SandboxTarget | null): Promise<HTMLElement> {
    updates = new Subject<void>();
    await TestBed.configureTestingModule({
      imports: [MemoryChatPage],
      providers: [
        provideRouter([
          { path: '', pathMatch: 'full', children: [] },
          { path: 'sessions/:memoryId', component: MemoryChatPage },
        ]),
        ...provideKnowledgeMarkdown(),
        {
          provide: MemoryService,
          // A new target object on every fetch, as the API returns it.
          useValue: {
            getLight: () =>
              of(session([firstPrompt], sandboxId, sandboxTarget === null ? null : { ...sandboxTarget })),
          },
        },
        { provide: MemoryLiveService, useValue: { updates$: () => updates } },
      ],
    }).compileComponents();

    harness = await RouterTestingHarness.create('/sessions/memory-1');
    return harness.routeNativeElement as HTMLElement;
  }

  it('sends replies only to the sandbox the session ran in', async () => {
    const element = await render('s2', target('s2', '/repos/spa'));

    const reply = element.querySelector('.chat-reply');
    expect(reply?.querySelector('.reply-sandbox')?.textContent).toContain('KB: /repos/spa');
    expect(reply?.querySelector('select')).toBeNull();
    expect(reply?.querySelector('textarea')).not.toBeNull();
  });

  it.each([
    ['names no sandbox', null],
    ['names a sandbox that no longer exists', 'gone'],
  ])('has no reply box when the session %s', async (_case, sandboxId) => {
    const element = await render(sandboxId, null);

    expect(element.querySelector('.chat-reply')).toBeNull();
  });

  it('keeps a first message that did not reach the agent, only in its own session', async () => {
    await render('s2', target('s2', '/repos/spa'));
    const unsentMessage: UnsentMessage = { sessionId: 'memory-2', text: 'Build it', error: 'Codex failed.' };
    const router = TestBed.inject(Router);
    const open = async (url: string) => {
      await router.navigateByUrl(url, { state: { unsentMessage } });
      harness.detectChanges();
      await harness.fixture.whenStable();
      return harness.fixture.nativeElement.querySelector('.chat-reply') as HTMLElement;
    };

    await router.navigateByUrl('/');
    const own = await open('/sessions/memory-2');
    expect(own.querySelector('textarea')?.value).toBe('Build it');
    expect(own.querySelector('[role=alert]')?.textContent).toContain('Codex failed.');

    await router.navigateByUrl('/');
    const other = await open('/sessions/memory-3');
    expect(other.querySelector('textarea')?.value).toBe('');
    expect(other.querySelector('[role=alert]')).toBeNull();
  });

  it('shows no task panels for a session without task assignments', async () => {
    const element = await render(null, null);

    expect(element.querySelector('app-session-tasks')).toBeNull();
  });

  it('keeps the reply box, and the text typed in it, when a live refetch returns the same sandbox', async () => {
    const element = await render('s2', target('s2', '/repos/spa'));
    const textarea = element.querySelector<HTMLTextAreaElement>('.chat-reply textarea')!;
    textarea.value = 'Half-written reply';
    textarea.dispatchEvent(new Event('input'));

    updates.next();
    harness.detectChanges();
    await harness.fixture.whenStable();

    const after = element.querySelector<HTMLTextAreaElement>('.chat-reply textarea');
    expect(after).toBe(textarea);
    expect(after?.value).toBe('Half-written reply');
  });
});
