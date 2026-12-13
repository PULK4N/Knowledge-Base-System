import { Routes } from '@angular/router';

export const FEATURES_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () =>
      import('./feature/features-list.page').then(
        module => module.FeaturesListPage,
      ),
  },
  {
    path: 'new',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/feature-create.page').then(
        module => module.FeatureCreatePage,
      ),
  },
  {
    path: ':featureId/plans/:planId',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/feature-plan-details.page').then(
        module => module.FeaturePlanDetailsPage,
      ),
  },
  {
    path: ':featureId',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/feature-details.page').then(
        module => module.FeatureDetailsPage,
      ),
  },
];
