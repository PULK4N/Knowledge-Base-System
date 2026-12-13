import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { PolicyDirectoryState } from './policy-directory-state';
import { ActivatedRoute, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-policies-page',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './policies.page.html',
  providers: [PolicyDirectoryState],
  styleUrls: ['./policies.page.css', '../../../shared/list-state/directory-tabs.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PoliciesPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly count = inject(PolicyDirectoryState).count;
  protected readonly directory = computed(() => {
    this.router.lastSuccessfulNavigation();
    return this.route.snapshot.firstChild?.data['directory'] === true;
  });
}
