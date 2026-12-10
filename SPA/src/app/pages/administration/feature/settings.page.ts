import { ChangeDetectionStrategy, Component } from '@angular/core';
import { CodeReviewSettingsPage } from './code-review-settings.page';
import { HostActionWaitSettingsSection } from './host-action-wait-settings.section';

/** The Settings tab: each section loads and saves its own settings. */
@Component({
  selector: 'app-settings-page',
  imports: [CodeReviewSettingsPage, HostActionWaitSettingsSection],
  template: `
    <app-code-review-settings-page />
    <app-host-action-wait-settings-section />
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPage {}
