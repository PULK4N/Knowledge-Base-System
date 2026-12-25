import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { EMPTY, Observable, Subject, catchError, map, of, startWith, switchMap } from 'rxjs';
import { LoadState, toUserMessage } from '../../core/http/load-state';
import { PolicyService } from '../policies/data-access/policy.service';
import { policySearchRequests } from '../policies/feature/policy-search-requests';
import { NewChatComponent } from '../projects/feature/new-chat.component';
import { SkillService } from '../skills/data-access/skill.service';

function loadWidget<T>(source: Observable<T>): Observable<LoadState<T>> {
  return source.pipe(
    map(data => ({ status: 'success', data }) as const),
    startWith({ status: 'loading' } as const),
    catchError(error => of({ status: 'error', message: toUserMessage(error) } as const)),
  );
}

@Component({
  selector: 'app-dashboard-page',
  imports: [AsyncPipe, NewChatComponent, RouterLink],
  templateUrl: './dashboard.page.html',
  styleUrl: './dashboard.page.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardPage {
  private readonly policies = inject(PolicyService);
  protected readonly search = new Subject<string>();

  protected readonly projects$ = policySearchRequests(this.search, EMPTY).pipe(
    switchMap(request =>
      loadWidget(this.policies.searchProjects({ ...request, pageSize: 8 })),
    ),
  );

  protected readonly skills$ = loadWidget(inject(SkillService).search({
    page: 1,
    pageSize: 4,
    search: '',
    tag: '',
    hasReferences: null,
    hasAttachments: null,
    sortBy: 'Name',
    sortDirection: 'Ascending',
  }));
}
