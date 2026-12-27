import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

/** Switches between the task lists and keeps the selected project. */
@Component({
  selector: 'app-tasks-tabs',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="tabs" role="tablist" aria-label="Tasks">
      @for (tab of tabs; track tab.path) {
        <a
          role="tab"
          [routerLink]="tab.path"
          [queryParams]="{ projectId: projectId() || null }"
          routerLinkActive="active"
          [routerLinkActiveOptions]="exactMatch"
          #link="routerLinkActive"
          [attr.aria-selected]="link.isActive"
          >{{ tab.label }}</a
        >
      }
    </nav>
  `,
  styleUrl: '../../../shared/list-state/directory-tabs.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TasksTabsComponent {
  readonly projectId = input('');

  protected readonly tabs = [
    { path: '/tasks/executions', label: 'Executions' },
    { path: '/tasks/schedules', label: 'Schedules' },
    { path: '/tasks/history', label: 'History' },
  ] as const;
  protected readonly exactMatch = {
    paths: 'exact',
    queryParams: 'ignored',
    matrixParams: 'ignored',
    fragment: 'ignored',
  } as const;
}
