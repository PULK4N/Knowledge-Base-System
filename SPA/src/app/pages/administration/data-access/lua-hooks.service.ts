import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, filter, ignoreElements, map, merge, switchMap, take, tap } from 'rxjs';
import { EntityStore, PagedResult } from '../../../core/store/entity-store.service';
import { HookEvent, LuaHook, LuaHookDraft, LuaHookListItem, LuaHookRunResult, LuaHookTest, LuaHookTestData } from './lua-hooks.models';

const ENTITY_TYPE = 'lua-hook';
const QUERY_KEY = 'lua-hooks';

@Injectable({ providedIn: 'root' })
export class LuaHooksService {
  private readonly http = inject(HttpClient);
  private readonly store = inject(EntityStore);
  private readonly path = '/api/lua-hooks';

  /** Cached hooks first, then the list from the API, last changed first. */
  watchAll(): Observable<readonly LuaHookListItem[]> {
    const refresh$ = this.http.get<LuaHookListItem[]>(this.path).pipe(
      tap(hooks => this.replaceList(hooks)),
      ignoreElements(),
    );
    return merge(this.cached$(), refresh$);
  }

  events(): Observable<readonly HookEvent[]> {
    return this.http.get<HookEvent[]>(`${this.path}/events`);
  }

  get(id: string): Observable<LuaHook> {
    return this.http.get<LuaHook>(this.url(id)).pipe(tap(hook => this.store.upsert(ENTITY_TYPE, hook)));
  }

  /** Puts the new hook in the list itself, because the API's list is updated a moment later. */
  create(draft: LuaHookDraft): Observable<LuaHook> {
    return this.http.post<LuaHook>(this.path, draft).pipe(
      switchMap(hook => this.cached$().pipe(
        take(1),
        tap(hooks => this.replaceList([hook, ...hooks])),
        map(() => hook),
      )),
    );
  }

  update(id: string, draft: LuaHookDraft): Observable<LuaHook> {
    const { name, eventName, script } = draft;
    return this.http.put<LuaHook>(this.url(id), { name, eventName, script }).pipe(
      tap(hook => this.store.upsert(ENTITY_TYPE, hook)),
    );
  }

  setEnabled(id: string, isEnabled: boolean): Observable<LuaHook> {
    return this.http.post<LuaHook>(`${this.url(id)}/${isEnabled ? 'enable' : 'disable'}`, null).pipe(
      tap(hook => this.store.upsert(ENTITY_TYPE, hook)),
    );
  }

  delete(id: string): Observable<LuaHook> {
    return this.http.delete<LuaHook>(this.url(id)).pipe(tap(() => this.store.remove(ENTITY_TYPE, id)));
  }

  /** Runs the script once without saving it; its HTTP requests are really sent. */
  test(request: LuaHookTest): Observable<LuaHookRunResult> {
    return this.http.post<LuaHookRunResult>(`${this.path}/test`, request);
  }

  saveTestData(id: string, data: LuaHookTestData): Observable<LuaHook> {
    return this.http.put<LuaHook>(`${this.url(id)}/test-data`, data).pipe(
      tap(hook => this.store.upsert(ENTITY_TYPE, hook)),
    );
  }

  private cached$(): Observable<readonly LuaHookListItem[]> {
    return this.store.search$<LuaHookListItem>(QUERY_KEY).pipe(
      filter((result): result is PagedResult<LuaHookListItem> => result !== undefined),
      map(result => result.items),
    );
  }

  private replaceList(items: readonly LuaHookListItem[]): void {
    this.store.replaceSearch(QUERY_KEY, ENTITY_TYPE, {
      items,
      page: 1,
      pageSize: items.length,
      totalCount: items.length,
      totalPages: items.length === 0 ? 0 : 1,
      hasPreviousPage: false,
      hasNextPage: false,
    });
  }

  private url(id: string): string { return `${this.path}/${encodeURIComponent(id)}`; }
}
