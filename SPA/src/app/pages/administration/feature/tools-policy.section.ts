import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import {
  Subject, catchError, combineLatest, exhaustMap, map, merge, of, shareReplay, startWith, switchMap,
} from 'rxjs';
import { LoadState, toCommandErrorMessage, toUserMessage } from '../../../core/http/load-state';
import { ToolsPolicy } from '../data-access/tools-policy.models';
import { ToolsPolicyService } from '../data-access/tools-policy.service';
import { MarkdownContentComponent } from '../../skills/ui/markdown-content.component';
import { ToolsPolicyFormComponent } from '../ui/tools-policy-form.component';

type SaveState =
  | { readonly status: 'view' | 'editing' | 'saving' }
  | { readonly status: 'error'; readonly message: string };

/** The Default Tools Policy section of the Settings tab; it loads and saves on its own. */
@Component({
  selector: 'app-tools-policy-section',
  imports: [AsyncPipe, MarkdownContentComponent, ToolsPolicyFormComponent],
  templateUrl: './tools-policy.section.html',
  styleUrls: ['../admin-controls.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ToolsPolicySection {
  private readonly settings = inject(ToolsPolicyService);
  private readonly reloadRequests = new Subject<void>();
  private readonly editRequests = new Subject<void>();
  private readonly saveRequests = new Subject<ToolsPolicy>();

  private readonly load$ = this.reloadRequests.pipe(
    startWith(undefined),
    switchMap(() => this.settings.watch().pipe(
      map(data => ({ status: 'success', data }) as LoadState<ToolsPolicy>),
      startWith({ status: 'loading' } as LoadState<ToolsPolicy>),
      catchError(error => of({ status: 'error', message: toUserMessage(error) } as LoadState<ToolsPolicy>)),
    )),
  );

  private readonly save$ = this.saveRequests.pipe(
    exhaustMap(value => this.settings.save(value).pipe(
      map(() => ({ status: 'view' }) as SaveState),
      startWith({ status: 'saving' } as SaveState),
      catchError(error => of({ status: 'error', message: toCommandErrorMessage(error) } as SaveState)),
    )),
  );

  private readonly mode$ = merge(
    this.editRequests.pipe(map(() => ({ status: 'editing' }) as SaveState)),
    this.save$,
  ).pipe(startWith({ status: 'view' } as SaveState));

  protected readonly vm$ = combineLatest({ load: this.load$, save: this.mode$ }).pipe(
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  protected markdown(policy: ToolsPolicy): string {
    // Keep the directory indentation intact in Markdown without changing the agent's text.
    return policy.template.replace(/\{\{[^{}]*\}\}/g, name => {
      const tree = policy.variables[name];
      return tree ? '\n\n~~~text\n' + tree + '\n~~~\n\n' : '';
    });
  }

  protected edit(): void { this.editRequests.next(); }
  protected reload(): void { this.reloadRequests.next(); }
  protected save(value: ToolsPolicy): void { this.saveRequests.next(value); }
}
