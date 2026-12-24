import { vi } from 'vitest';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideKnowledgeMarkdown } from '../../../shared/markdown/markdown.providers';
import { ToolsPolicySection } from './tools-policy.section';

describe('ToolsPolicySection', () => {
  beforeEach(() => { vi.stubGlobal('mermaid', { initialize: vi.fn(), run: vi.fn() }); });
  afterEach(() => vi.unstubAllGlobals());

  it('displays Markdown, edits the source and shows variable errors only after save', async () => {
    TestBed.configureTestingModule({
      imports: [ToolsPolicySection],
      providers: [provideHttpClient(), provideHttpClientTesting(), ...provideKnowledgeMarkdown()],
    });
    const fixture = TestBed.createComponent(ToolsPolicySection);
    const http = TestBed.inject(HttpTestingController);
    const url = '/api/settings/default-tools-policy';
    const variables = { '{{skill_scripts}}': 'skill/\n└── get.py' };
    const element: HTMLElement = fixture.nativeElement;
    const settle = async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    };
    fixture.detectChanges();
    http.expectOne(url).flush({ template: '# Tools\n{{skill_scripts}}', variables });
    await settle();
    await vi.waitFor(() => expect(element.querySelector('h1')?.textContent).toBe('Tools'));
    expect(element.querySelector('pre')?.textContent).toContain('get.py');
    expect(element.querySelector('textarea')).toBeNull();
    element.querySelector('button')!.click();
    await settle();
    expect(element.querySelector('markdown')).toBeNull();
    const editor = element.querySelector('textarea')!;
    expect(editor.value).toBe('# Tools\n{{skill_scripts}}');
    editor.value = '{{unknown}}';
    editor.dispatchEvent(new Event('input'));
    await settle();
    expect(element.querySelector('[role=alert]')).toBeNull();
    const save = element.querySelector<HTMLButtonElement>('button[type=submit]')!;
    save.click();
    save.click();
    const invalid = http.expectOne(url);
    expect(invalid.request.body).toEqual({ template: '{{unknown}}' });
    invalid.flush('Reason: Unknown tools policy variable {{unknown}}.', { status: 400, statusText: 'Bad Request' });
    await settle();
    expect(element.querySelector('[role=alert]')?.textContent).toContain('{{unknown}}');
    expect(editor.value).toBe('{{unknown}}');
    editor.select();
    element.querySelector<HTMLButtonElement>('.variables button')!.click();
    expect(editor.value).toBe('{{skill_scripts}}');
    editor.value = '';
    editor.dispatchEvent(new Event('input'));
    save.click();
    const empty = http.expectOne(url);
    expect(empty.request.body).toEqual({ template: '' });
    empty.flush({ template: '', variables });
    await settle();
    expect(element.querySelector('textarea')).toBeNull();
    expect(element.querySelector('button')?.textContent).toBe('Edit');
    expect(element.querySelector('[role=alert]')).toBeNull();
    http.verify();
  });
});
