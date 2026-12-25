import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { EMPTY, Observable, Subject, of, throwError } from 'rxjs';
import { PolicyService } from '../../policies/data-access/policy.service';
import { SandboxTarget } from '../data-access/project-sandbox.models';
import { ProjectSandboxService } from '../data-access/project-sandbox.service';
import { NewChatComponent } from './new-chat.component';

describe('NewChatComponent', () => {
  const target = (projectId: string, name = '1'): SandboxTarget => ({
    projectId,
    projectName: `Project ${projectId}`,
    sandbox: { id: `${projectId}${name}`, agentId: 'agent', agentCli: 'Codex', repositoryPath: `/${projectId}${name}` },
  });
  const projects = (...ids: string[]) => ({ items: ids.map(id => ({ id, name: id, repositoryPaths: [] })) });
  const failure = (status: number) => throwError(() => new HttpErrorResponse({ status }));

  function render(targets: Observable<readonly SandboxTarget[]>, order: Observable<unknown>) {
    const sendMessage = vi.fn((..._sent: unknown[]) => EMPTY);
    TestBed.configureTestingModule({
      providers: [
        { provide: ProjectSandboxService, useValue: { managedTargets: () => targets, sendMessage } },
        { provide: PolicyService, useValue: { searchProjects: () => order } },
        { provide: Router, useValue: {} },
      ],
    });
    const fixture = TestBed.createComponent(NewChatComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const select = (name: string) => element.querySelector<HTMLSelectElement>(`select[name=${name}]`)!;
    const choose = (name: string, value: string) => {
      select(name).value = value;
      select(name).dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    const send = () => {
      const textarea = element.querySelector('textarea')!;
      textarea.value = 'Hi';
      textarea.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      element.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    };
    return { fixture, element, select, choose, send, sendMessage };
  }
  const options = (select: HTMLSelectElement) => [...select.options].map(option => option.value);

  it.each([
    ['the latest edited project first', of(projects('b', 'none', 'a')), ['b', 'a', 'c']],
    ['the given order when the projects cannot be read', failure(500), ['a', 'b', 'c']],
  ])('lists %s and preselects it with its sandbox', (_case, order, expected) => {
    const { select } = render(of([target('a'), target('b'), target('c')]), order);

    expect(options(select('project'))).toEqual(expected);
    expect([select('project').value, select('sandbox').value]).toEqual([expected[0], `${expected[0]}1`]);
  });

  it('shows the project and sandbox even when there is only one', () => {
    const { select } = render(of([target('a')]), of(projects('a')));

    expect([options(select('project')), options(select('sandbox'))]).toEqual([['a'], ['a1']]);
  });

  it('offers the sandboxes of the chosen project and sends to the chosen one', () => {
    const { select, choose, send, sendMessage } = render(
      of([target('a'), target('b', '1'), target('b', '2')]), of(projects('a', 'b')));

    choose('project', 'b');
    expect(options(select('sandbox'))).toEqual(['b1', 'b2']);
    expect(select('sandbox').value).toBe('b1');
    choose('sandbox', 'b2');
    send();

    expect(sendMessage).toHaveBeenCalledWith('b', 'b2', 'Hi', null, false);
  });

  it('keeps the choice when the project order is refreshed', () => {
    const order = new Subject<unknown>();
    const { fixture, select, choose } = render(of([target('a'), target('b')]), order);
    order.next(projects('a', 'b'));
    fixture.detectChanges();
    choose('project', 'b');

    order.next(projects('a', 'b'));
    fixture.detectChanges();

    expect([select('project').value, select('sandbox').value]).toEqual(['b', 'b1']);
  });

  it.each([
    ['no sandbox exists', of([]), 'No sandbox to chat with yet'],
    ['the user is no administrator', failure(403), 'Only an administrator'],
    ['the sandboxes cannot be read', failure(0), 'could not be reached'],
  ])('shows no message box when %s', (_case, targets, message) => {
    const { element } = render(targets, of(projects()));

    expect(element.querySelector('textarea')).toBeNull();
    expect(element.textContent).toContain(message);
  });
});
