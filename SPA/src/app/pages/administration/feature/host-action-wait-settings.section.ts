import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import {
  Subject, catchError, combineLatest, exhaustMap, map, of, shareReplay, startWith, switchMap,
} from 'rxjs';
import { LoadState, toUserMessage } from '../../../core/http/load-state';
import { HostActionWaitSettings } from '../data-access/host-action-wait-settings.models';
import { HostActionWaitSettingsService } from '../data-access/host-action-wait-settings.service';
import { HostActionWaitSettingsFormComponent } from '../ui/host-action-wait-settings-form.component';

type SaveState =
  | { readonly status: 'idle' | 'saving' | 'saved' }
  | { readonly status: 'error'; readonly message: string };

/** The Default Wait Time section of the Settings tab; it loads and saves on its own. */
@Component({
  selector: 'app-host-action-wait-settings-section',
  imports: [AsyncPipe, HostActionWaitSettingsFormComponent],
  templateUrl: './host-action-wait-settings.section.html',
  styleUrl: './code-review-settings.page.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HostActionWaitSettingsSection {
  private readonly settings = inject(HostActionWaitSettingsService);
  private readonly reloadRequests = new Subject<void>();
  private readonly saveRequests = new Subject<HostActionWaitSettings>();

  private readonly load$ = this.reloadRequests.pipe(
    startWith(undefined),
    switchMap(() => this.settings.watch().pipe(
      map(data => ({ status: 'success', data }) as LoadState<HostActionWaitSettings>),
      startWith({ status: 'loading' } as LoadState<HostActionWaitSettings>),
      catchError(error => of({ status: 'error', message: toUserMessage(error) } as LoadState<HostActionWaitSettings>)),
    )),
  );

  private readonly save$ = this.saveRequests.pipe(
    exhaustMap(value => this.settings.save(value).pipe(
      map(() => ({ status: 'saved' }) as SaveState),
      startWith({ status: 'saving' } as SaveState),
      catchError(() => of({ status: 'error', message: 'Could not save the wait time. Please try again.' } as SaveState)),
    )),
    startWith({ status: 'idle' } as SaveState),
  );

  protected readonly vm$ = combineLatest({ load: this.load$, save: this.save$ }).pipe(
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  protected reload(): void { this.reloadRequests.next(); }
  protected save(value: HostActionWaitSettings): void { this.saveRequests.next(value); }
}
