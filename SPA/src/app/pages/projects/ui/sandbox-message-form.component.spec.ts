import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { SandboxMessageSent, SandboxTarget } from '../data-access/project-sandbox.models';
import { ProjectSandboxService } from '../data-access/project-sandbox.service';
import { SandboxMessageFormComponent } from './sandbox-message-form.component';

describe('SandboxMessageFormComponent', () => {
  const target: SandboxTarget = {
    projectId: 'project-1',
    projectName: 'KB',
    sandbox: { id: 's1', agentId: 'agent-1', agentCli: 'Codex', repositoryPath: '/repo' },
  };
  const refused = throwError(
    () => new HttpErrorResponse({ status: 409, error: { message: 'Nothing is running.' } }),
  );
  const accepted = of<SandboxMessageSent>({ sessionId: 'memory-1', error: null });

  function render(threadId: string | null, sent: Observable<SandboxMessageSent>, stopped: Observable<void>) {
    const sandboxes = {
      sendMessage: vi.fn((..._sent: unknown[]) => sent),
      stopSession: vi.fn((..._stopped: unknown[]) => stopped),
    };
    const navigate = vi.fn((..._target: unknown[]) => Promise.resolve(true));
    TestBed.configureTestingModule({
      providers: [
        { provide: ProjectSandboxService, useValue: sandboxes },
        { provide: Router, useValue: { navigate } },
      ],
    });
    const fixture = TestBed.createComponent(SandboxMessageFormComponent);
    fixture.componentRef.setInput('targets', [target]);
    fixture.componentRef.setInput('threadId', threadId);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const textarea = element.querySelector('textarea')!;
    textarea.value = 'Build it';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const buttons = () => [...element.querySelectorAll('button')];
    const click = (label: string) => {
      buttons().find(button => button.textContent?.trim() === label)!.click();
      fixture.detectChanges();
    };
    return { element, textarea, sandboxes, navigate, click, labels: buttons().map(b => b.textContent?.trim()) };
  }

  it.each([
    ['Send', false],
    ['Stop and send', true],
  ])('%s sends the text to the session and stays on it', (label, interrupt) => {
    const form = render('thread-1', accepted, of(undefined));

    form.click(label);

    expect(form.sandboxes.sendMessage).toHaveBeenCalledWith('project-1', 's1', 'Build it', 'thread-1', interrupt);
    expect(form.navigate).not.toHaveBeenCalled();
    expect(form.textarea.value).toBe('');
    expect(form.element.querySelector('[role=status]')?.textContent).toContain('Sent.');
  });

  it('stops the turn and keeps the text', () => {
    const form = render('thread-1', accepted, of(undefined));

    form.click('Stop');

    expect(form.sandboxes.stopSession).toHaveBeenCalledWith('project-1', 's1', 'thread-1');
    expect(form.textarea.value).toBe('Build it');
    expect(form.element.querySelector('[role=status]')?.textContent).toContain('Stopped.');
  });

  it.each(['Send', 'Stop and send', 'Stop'])('%s shows why it was refused and keeps the text', label => {
    const form = render('thread-1', refused, refused);

    form.click(label);

    expect(form.element.querySelector('[role=alert]')?.textContent).toContain('Nothing is running.');
    expect(form.textarea.value).toBe('Build it');
  });

  it.each([
    ['', null, undefined],
    [
      ' with its unsent text', 'Codex failed.',
      { unsentMessage: { sessionId: 'memory-1', text: 'Build it', error: 'Codex failed.' } },
    ],
  ])('opens a new session%s', (_case, error, state) => {
    const form = render(null, of({ sessionId: 'memory-1', error }), of(undefined));
    expect(form.labels).toEqual(['Send']);

    form.click('Send');

    expect(form.navigate).toHaveBeenCalledWith(['/sessions', 'memory-1'], { state });
  });
});
