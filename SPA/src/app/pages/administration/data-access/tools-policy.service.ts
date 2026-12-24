import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, filter, ignoreElements, merge, tap } from 'rxjs';
import { EntityStore } from '../../../core/store/entity-store.service';
import { ToolsPolicy } from './tools-policy.models';

interface SettingsEntity extends ToolsPolicy {
  readonly id: string;
}

@Injectable({ providedIn: 'root' })
export class ToolsPolicyService {
  private readonly http = inject(HttpClient);
  private readonly store = inject(EntityStore);
  private readonly path = '/api/settings/default-tools-policy';
  private readonly entityType = 'tools-policy';
  private readonly id = 'global';

  watch(): Observable<ToolsPolicy> {
    const cached$ = this.store.entity$<SettingsEntity>(this.entityType, this.id).pipe(
      filter((value): value is SettingsEntity => value !== undefined),
    );
    const refresh$ = this.http.get<ToolsPolicy>(this.path).pipe(
      tap(value => this.upsert(value)),
      ignoreElements(),
    );
    return merge(cached$, refresh$);
  }

  save(value: ToolsPolicy): Observable<ToolsPolicy> {
    return this.http.post<ToolsPolicy>(this.path, { template: value.template }).pipe(
      tap(result => this.upsert(result)),
    );
  }

  private upsert(value: ToolsPolicy): void {
    this.store.upsert<SettingsEntity>(this.entityType, { ...value, id: this.id });
  }
}
