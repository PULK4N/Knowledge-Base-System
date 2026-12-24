import { vi } from 'vitest';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { EntityStore } from '../../../core/store/entity-store.service';
import { HostActionWaitSettingsSection } from './host-action-wait-settings.section';
import { provideKnowledgeMarkdown } from '../../../shared/markdown/markdown.providers';
import { SettingsPage } from './settings.page';

const endpoint = '/api/settings/host-action-wait';

describe('HostActionWaitSettingsSection', () => {
  let fixture: ComponentFixture<HostActionWaitSettingsSection>;
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [HostActionWaitSettingsSection],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    fixture = TestBed.createComponent(HostActionWaitSettingsSection);
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  async function settle(): Promise<void> {
    await fixture.whenStable();
    fixture.detectChanges();
  }

  async function load(): Promise<void> {
    http.expectOne(endpoint).flush({ defaultWaitMinutes: 50 });
    await settle();
  }

  function minutes(value: string): void {
    const element = fixture.nativeElement.querySelector('input') as HTMLInputElement;
    element.value = value;
    element.dispatchEvent(new Event('input', { bubbles: true }));
    fixture.detectChanges();
  }

  function saveButton(): HTMLButtonElement {
    return fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement;
  }

  it('loads the wait time, allows only whole minutes from 1 to 1440 and saves once', async () => {
    await load();
    expect(fixture.nativeElement.querySelector('h2').textContent).toContain('Default Wait Time');
    expect((fixture.nativeElement.querySelector('input') as HTMLInputElement).value).toBe('50');
    for (const invalid of ['0', '1441', '2.5']) {
      minutes(invalid);
      expect(saveButton().disabled).toBe(true);
    }
    minutes('1440');
    expect(saveButton().disabled).toBe(false);
    minutes('30');
    saveButton().click();
    saveButton().click();
    fixture.detectChanges();
    expect(saveButton().disabled).toBe(true);
    const request = http.expectOne(endpoint);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ defaultWaitMinutes: 30 });
    request.flush(request.request.body);
    await settle();
    expect(fixture.nativeElement.textContent).toContain('Settings saved');
    expect(await firstValueFrom(TestBed.inject(EntityStore).entity$('host-action-wait-settings', 'global')))
      .toEqual({ id: 'global', defaultWaitMinutes: 30 });
  });

  it('shows a load error and can try again', async () => {
    http.expectOne(endpoint).flush({}, { status: 503, statusText: 'Unavailable' });
    await settle();
    expect(fixture.nativeElement.textContent).toContain('The wait time could not be loaded');
    (fixture.nativeElement.querySelector('.retry-button') as HTMLButtonElement).click();
    await load();
    expect((fixture.nativeElement.querySelector('input') as HTMLInputElement).value).toBe('50');
  });

  it('keeps the edit after a failed save and allows another attempt', async () => {
    await load();
    minutes('20');
    saveButton().click();
    http.expectOne(endpoint).flush({}, { status: 500, statusText: 'Failed' });
    await settle();
    expect(fixture.nativeElement.textContent).toContain('Could not save the wait time');
    expect((fixture.nativeElement.querySelector('input') as HTMLInputElement).value).toBe('20');
    saveButton().click();
    http.expectOne(endpoint).flush({ defaultWaitMinutes: 20 });
    await settle();
    expect(fixture.nativeElement.textContent).toContain('Settings saved');
  });
});

describe('SettingsPage', () => {
  beforeEach(() => { vi.stubGlobal('mermaid', { initialize: vi.fn(), run: vi.fn() }); });
  afterEach(() => vi.unstubAllGlobals());

  it('shows the code reviewer settings and the Default Wait Time below them', async () => {
    await TestBed.configureTestingModule({
      imports: [SettingsPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), ...provideKnowledgeMarkdown()],
    }).compileComponents();
    const fixture = TestBed.createComponent(SettingsPage);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    http.expectOne('/api/settings/default-tools-policy').flush({ template: '# Tools', variables: {} });
    http.expectOne('/api/settings/code-review').flush({ batchSize: 5, taskMessage: 'Review' });
    http.expectOne(endpoint).flush({ defaultWaitMinutes: 50 });
    await fixture.whenStable();
    fixture.detectChanges();

    const headings = Array.from(fixture.nativeElement.querySelectorAll('h2') as NodeListOf<HTMLElement>)
      .map(heading => heading.textContent?.trim());
    expect(headings).toEqual(['Code reviewers', 'Default Wait Time', 'Default Tools Policy']);
    http.verify();
  });
});
