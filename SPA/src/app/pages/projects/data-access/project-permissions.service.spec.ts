import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { ProjectPermissions } from './project-permissions.models';
import { ProjectPermissionsService } from './project-permissions.service';

const projectId = 'pppppppp-0000-0000-0000-000000000000';
const path = `/api/projects/${projectId}/permissions`;

describe('ProjectPermissionsService', () => {
  let service: ProjectPermissionsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ProjectPermissionsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the project permissions and grants', async () => {
    const permissions: ProjectPermissions = {
      permissions: [{ id: 'run', key: 'reviews.run' }],
      users: [{ userId: 'codex', permissionIds: ['run'] }],
    };
    const result = firstValueFrom(service.get(projectId));
    const request = http.expectOne(path);

    expect(request.request.method).toBe('GET');
    request.flush(permissions);

    await expect(result).resolves.toEqual(permissions);
  });

  it('adds a permission with a trimmed key and returns its ID', async () => {
    const result = firstValueFrom(service.add(projectId, ' reviews.run '));
    const request = http.expectOne(path);

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ key: 'reviews.run' });
    request.flush({ permissionId: 'run' });

    await expect(result).resolves.toBe('run');
  });

  it('removes a permission', async () => {
    const result = firstValueFrom(service.remove(projectId, 'run'), { defaultValue: undefined });
    const request = http.expectOne(`${path}/run`);

    expect(request.request.method).toBe('DELETE');
    request.flush(null, { status: 204, statusText: 'No Content' });

    await expect(result).resolves.toBeNull();
  });

  it('replaces an agent permissions', async () => {
    const result = firstValueFrom(service.setUserPermissions(projectId, 'codex', ['run', 'read']), {
      defaultValue: undefined,
    });
    const request = http.expectOne(`${path}/users/codex`);

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ permissionIds: ['run', 'read'] });
    request.flush(null, { status: 204, statusText: 'No Content' });

    await expect(result).resolves.toBeNull();
  });
});
