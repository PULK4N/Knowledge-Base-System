import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-administration-page',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './administration.page.html',
  styleUrls: ['../../../shared/list-state/directory.css', '../../../shared/list-state/directory-tabs.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdministrationPage {
  protected readonly tabMatch = {
    paths: 'exact', queryParams: 'ignored', matrixParams: 'ignored', fragment: 'ignored',
  } as const;
}
