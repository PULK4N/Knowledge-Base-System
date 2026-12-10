import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, filter, ignoreElements, merge, tap } from 'rxjs';
import { EntityStore } from '../../../core/store/entity-store.service';
import { HostActionWaitSettings } from './host-action-wait-settings.models';

interface SettingsEntity extends HostActionWaitSettings {
  readonly id: string;
}

/** The Default Wait Time agents on the host wait for a host action result. */
@Injectable({ providedIn: 'root' })
export class HostActionWaitSettingsService {
  private readonly http = inject(HttpClient);
  private readonly store = inject(EntityStore);
  private readonly path = '/api/settings/host-action-wait';
  private readonly entityType = 'host-action-wait-settings';
  private readonly id = 'global';

  watch(): Observable<HostActionWaitSettings> {
    const cached$ = this.store.entity$<SettingsEntity>(this.entityType, this.id).pipe(
      filter((value): value is SettingsEntity => value !== undefined),
    );
    const refresh$ = this.http.get<HostActionWaitSettings>(this.path).pipe(
      tap(value => this.upsert(value)),
      ignoreElements(),
    );
    return merge(cached$, refresh$);
  }

  save(value: HostActionWaitSettings): Observable<HostActionWaitSettings> {
    return this.http.post<HostActionWaitSettings>(this.path, value).pipe(
      tap(result => this.upsert(result)),
    );
  }

  private upsert(value: HostActionWaitSettings): void {
    this.store.upsert<SettingsEntity>(this.entityType, { ...value, id: this.id });
  }
}
