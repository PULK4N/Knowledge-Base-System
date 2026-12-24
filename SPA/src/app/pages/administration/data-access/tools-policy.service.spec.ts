import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { ToolsPolicyService } from './tools-policy.service';

describe('ToolsPolicyService', () => {
  it('refreshes the store and sends only the template on save', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const service = TestBed.inject(ToolsPolicyService);
    const url = '/api/settings/default-tools-policy';
    const value = { template: 'First', variables: { '{{skill_scripts}}': 'skill/' } };
    const values: string[] = [];
    const subscription = service.watch().subscribe(item => values.push(item.template));
    http.expectOne({ url, method: 'GET' }).flush(value);
    const edited = { ...value, template: '{{skill_scripts}}' };
    const saved = firstValueFrom(service.save(edited));
    const request = http.expectOne({ url, method: 'POST' });
    expect(request.request.body).toEqual({ template: edited.template });
    request.flush(edited);
    expect(await saved).toEqual(edited);
    expect(values).toEqual([value.template, edited.template]);
    subscription.unsubscribe();
    http.verify();
  });
});
