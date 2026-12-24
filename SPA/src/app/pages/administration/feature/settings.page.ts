import { ToolsPolicySection } from './tools-policy.section';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { CodeReviewSettingsPage } from './code-review-settings.page';
import { HostActionWaitSettingsSection } from './host-action-wait-settings.section';

/** The Settings tab: each section loads and saves its own settings. */
@Component({
  selector: 'app-settings-page',
  imports: [CodeReviewSettingsPage, HostActionWaitSettingsSection, ToolsPolicySection],
  template: `
    <app-code-review-settings-page />
    <app-host-action-wait-settings-section />
    <app-tools-policy-section />
  `,
  styles: [`
    app-tools-policy-section { grid-column: 1 / -1; }
    :host {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(100%, 400px), 1fr));
      gap: 20px;
    }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPage {}
