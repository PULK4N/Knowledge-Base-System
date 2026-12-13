import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { SettingsService } from './settings.service';

describe('SettingsService', () => {
  let service: SettingsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(SettingsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.style.colorScheme = '';
    sessionStorage.removeItem('kb.theme');
    http.verify();
  });

  it('loads settings before applying the configured theme', async () => {
    const settingsPromise = firstValueFrom(service.load());
    const request = http.expectOne('/api/settings');

    expect(request.request.method).toBe('GET');
    request.flush({ id: 1, theme: 'Dark' });

    await expect(settingsPromise).resolves.toEqual({
      id: 1,
      theme: 'Dark',
    });
    expect(document.documentElement.dataset['theme']).toBe('dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');
    expect(sessionStorage.getItem('kb.theme')).toBe('dark');
  });

  it('falls back to light when settings cannot be loaded', async () => {
    const settingsPromise = firstValueFrom(service.load());
    const request = http.expectOne('/api/settings');

    request.flush('Unavailable', {
      status: 503,
      statusText: 'Service Unavailable',
    });

    await expect(settingsPromise).resolves.toEqual({
      id: 1,
      theme: 'Light',
    });
    expect(document.documentElement.dataset['theme']).toBe('light');
    expect(document.documentElement.style.colorScheme).toBe('light');
    expect(sessionStorage.getItem('kb.theme')).toBe('light');
  });

  it('applies the server theme even if storage is blocked', async () => {
    const storage = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new DOMException('Storage blocked', 'SecurityError');
    });
    try {
      const settings = firstValueFrom(service.load());
      http.expectOne('/api/settings').flush({ id: 1, theme: 'Dark' });
      await settings;
      expect(document.documentElement.dataset['theme']).toBe('dark');
    } finally {
      storage.mockRestore();
    }
  });

  it('updates the theme through the settings endpoint', async () => {
    const settingsPromise = firstValueFrom(service.update('Dark'));
    const request = http.expectOne('/api/settings');

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ theme: 'Dark' });
    request.flush({ id: 1, theme: 'Dark' });

    await expect(settingsPromise).resolves.toEqual({
      id: 1,
      theme: 'Dark',
    });
    expect(service.theme()).toBe('Dark');
    expect(document.documentElement.dataset['theme']).toBe('dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');
    expect(sessionStorage.getItem('kb.theme')).toBe('dark');
  });
});
