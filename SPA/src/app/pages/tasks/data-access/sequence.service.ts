import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, filter, ignoreElements, merge, tap } from 'rxjs';
import { EntityStore } from '../../../core/store/entity-store.service';
import { poll } from './poll';
import {
  SequenceSearchRequest,
  SequenceSearchResult,
  SequenceSummary,
  StartSequenceRequest,
} from './sequence.models';

const SEQUENCE_ENTITY_TYPE = 'task-sequence';
const SEQUENCE_REFRESH_MS = 10_000;

/** Lists and starts agent sequences; the API allows only the administrator. */
@Injectable({ providedIn: 'root' })
export class SequenceService {
  private readonly http = inject(HttpClient);
  private readonly store = inject(EntityStore);
  private readonly path = '/api/agent-tasks/sequences';

  /** The cached page first, then the page from the API, refreshed while it is watched. */
  watchSearch(request: SequenceSearchRequest): Observable<SequenceSearchResult> {
    const queryKey = JSON.stringify({ entityType: SEQUENCE_ENTITY_TYPE, ...request });
    let params = new HttpParams()
      .set('page', request.page)
      .set('pageSize', request.pageSize)
      .set('completed', request.completed);
    if (request.search) params = params.set('search', request.search);
    if (request.projectId) params = params.set('projectId', request.projectId);

    const cached$ = this.store
      .search$<SequenceSummary>(queryKey)
      .pipe(filter((result): result is SequenceSearchResult => result !== undefined));
    const refresh = () =>
      this.http
        .get<SequenceSearchResult>(this.path, { params })
        .pipe(tap(result => this.store.replaceSearch(queryKey, SEQUENCE_ENTITY_TYPE, result)));
    return merge(cached$, poll(refresh, SEQUENCE_REFRESH_MS).pipe(ignoreElements()));
  }

  /** Starts the sequence now and returns its task ID. */
  start(request: StartSequenceRequest): Observable<string> {
    return this.http.post<string>(this.path, request);
  }
}
