import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { EMPTY, Observable, Subject, catchError, map, of, startWith, switchMap } from 'rxjs';
import { LoadState, toUserMessage } from '../../core/http/load-state';
import { FeatureService } from '../features/data-access/feature.service';
import { DEFAULT_FEATURE_SEARCH_REQUEST } from '../features/feature/feature-list-state';
import { PolicyService } from '../policies/data-access/policy.service';
import { policySearchRequests } from '../policies/feature/policy-search-requests';
import { NewChatComponent } from '../projects/feature/new-chat.component';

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

  protected readonly features$ = loadWidget(
    inject(FeatureService).search({ ...DEFAULT_FEATURE_SEARCH_REQUEST, pageSize: 4 }),
  );
}
