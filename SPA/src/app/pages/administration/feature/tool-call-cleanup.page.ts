import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import {
  Observable,
  Subject,
  catchError,
  combineLatest,
  distinctUntilChanged,
  exhaustMap,
  filter,
  map,
  of,
  shareReplay,
  startWith,
  switchMap,
  tap,
  withLatestFrom,
} from 'rxjs';
import { toUserMessage } from '../../../core/http/load-state';
import { BrowserFileSaver } from '../data-access/browser-file-saver.service';
import {
  ToolCallCleanupResult,
  ToolCallCutoff,
} from '../data-access/tool-call-cleanup.models';
import { ToolCallCleanupService } from '../data-access/tool-call-cleanup.service';
import { formatBytes, parseToolCallCutoff } from '../data-access/tool-call-cutoff';

type ExportState =
  | { readonly status: 'idle' }
  | { readonly status: 'exporting' }
  | { readonly status: 'exported' }
  | { readonly status: 'error'; readonly message: string };

type DeleteState =
  | { readonly status: 'idle' }
  | { readonly status: 'confirming'; readonly cutoff: ToolCallCutoff }
  | { readonly status: 'deleting'; readonly cutoff: ToolCallCutoff }
  | {
      readonly status: 'done';
      readonly cutoff: ToolCallCutoff;
      readonly result: ToolCallCleanupResult;
    }
  | { readonly status: 'error'; readonly message: string };

type DeleteIntent = 'ask' | 'cancel' | 'confirm';

interface ToolCallCleanupVm {
  readonly cutoff: ToolCallCutoff | null;
  readonly export: ExportState;
  readonly delete: DeleteState;
  readonly canDelete: boolean;
}

/**
 * Exports tool call events before a chosen day and then deletes them.
 * Delete is enabled only after the export for the same day downloaded;
 * changing the day turns it off again.
 */
@Component({
  selector: 'app-tool-call-cleanup-page',
  imports: [AsyncPipe, ReactiveFormsModule],
  templateUrl: './tool-call-cleanup.page.html',
  styleUrls: ['../admin-controls.css', './tool-call-cleanup.page.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ToolCallCleanupPage {
  private readonly cleanup = inject(ToolCallCleanupService);
  private readonly fileSaver = inject(BrowserFileSaver);
  private readonly exportRequests = new Subject<void>();
  private readonly deleteIntents = new Subject<DeleteIntent>();

  protected readonly formatBytes = formatBytes;
  protected readonly date = new FormControl('', { nonNullable: true });

  private readonly cutoff$: Observable<ToolCallCutoff | null> =
    this.date.valueChanges.pipe(
      startWith(this.date.value),
      map(parseToolCallCutoff),
      distinctUntilChanged((a, b) => a?.before === b?.before),
      shareReplay({ bufferSize: 1, refCount: true }),
    );

  // Restarts for every new day, so an export for another day never enables Delete.
  private readonly export$: Observable<ExportState> = this.cutoff$.pipe(
    switchMap(cutoff =>
      this.exportRequests.pipe(
        filter(() => cutoff !== null),
        exhaustMap(() =>
          this.cleanup.export(cutoff!).pipe(
            tap(file =>
              this.fileSaver.save(file, ToolCallCleanupService.fileName(cutoff!)),
            ),
            map(() => ({ status: 'exported' }) as const),
            startWith({ status: 'exporting' } as const),
            catchError(error =>
              of({ status: 'error', message: toUserMessage(error) } as const),
            ),
          ),
        ),
        startWith({ status: 'idle' } as const),
      ),
    ),
  );

  // Not tied to the day, so a running delete is never cancelled by typing.
  private readonly delete$: Observable<DeleteState> = this.deleteIntents.pipe(
    withLatestFrom(this.cutoff$),
    exhaustMap(([intent, cutoff]): Observable<DeleteState> => {
      if (intent === 'cancel' || cutoff === null) return of({ status: 'idle' });
      if (intent === 'ask') return of({ status: 'confirming', cutoff });

      return this.cleanup.delete(cutoff).pipe(
        map(result => ({ status: 'done', cutoff, result }) as const),
        startWith({ status: 'deleting', cutoff } as const),
        catchError(error =>
          of({ status: 'error', message: toUserMessage(error) } as const),
        ),
      );
    }),
    startWith({ status: 'idle' } as const),
  );

  protected readonly vm$: Observable<ToolCallCleanupVm> = combineLatest({
    cutoff: this.cutoff$,
    export: this.export$,
    delete: this.delete$,
  }).pipe(
    map(vm => ({
      ...vm,
      canDelete:
        vm.export.status === 'exported' && vm.delete.status !== 'deleting',
    })),
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  protected exportEvents(): void {
    this.exportRequests.next();
  }

  protected askToDelete(): void {
    this.deleteIntents.next('ask');
  }

  protected cancelDelete(): void {
    this.deleteIntents.next('cancel');
  }

  protected confirmDelete(): void {
    this.deleteIntents.next('confirm');
  }
}
