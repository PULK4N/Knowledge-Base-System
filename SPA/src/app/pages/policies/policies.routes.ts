import { Routes } from '@angular/router';

export const POLICIES_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./feature/policies.page').then(module => module.PoliciesPage),
    children: [
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'general',
      },
      {
        path: 'general',
        pathMatch: 'full',
        data: { policyScope: 'general', directory: true },
        loadComponent: () =>
          import('./feature/policy-list.page').then(
            module => module.PolicyListPage,
          ),
      },
      {
        path: 'general/policies/:policyId/history',
        data: { policyScope: 'general', detail: true },
        loadComponent: () =>
          import('./feature/policy-history.page').then(
            module => module.PolicyHistoryPage,
          ),
      },
      {
        path: 'general/new',
        data: { policyScope: 'general', detail: true },
        loadComponent: () =>
          import('./feature/policy-create.page').then(
            module => module.PolicyCreatePage,
          ),
      },
      {
        path: 'topics',
        pathMatch: 'full',
        data: { directoryKind: 'topics', directory: true },
        loadComponent: () =>
          import('./feature/policy-directory-list.page').then(
            module => module.PolicyDirectoryListPage,
          ),
      },
      {
        path: 'topics/new',
        data: { directoryKind: 'topics', detail: true },
        loadComponent: () =>
          import('./feature/policy-directory-create.page').then(
            module => module.PolicyDirectoryCreatePage,
          ),
      },
      {
        path: 'topics/:topicName/policies/:policyId/history',
        data: { policyScope: 'topic', detail: true },
        loadComponent: () =>
          import('./feature/policy-history.page').then(
            module => module.PolicyHistoryPage,
          ),
      },
      {
        path: 'topics/:topicName/policies/new',
        data: { policyScope: 'topic', detail: true },
        loadComponent: () =>
          import('./feature/policy-create.page').then(
            module => module.PolicyCreatePage,
          ),
      },
      {
        path: 'topics/:topicName',
        data: { policyScope: 'topic', directory: true },
        loadComponent: () =>
          import('./feature/policy-list.page').then(
            module => module.PolicyListPage,
          ),
      },
      {
        path: 'agent-families',
        pathMatch: 'full',
        data: { directoryKind: 'agent-families', directory: true },
        loadComponent: () =>
          import('./feature/policy-directory-list.page').then(
            module => module.PolicyDirectoryListPage,
          ),
      },
      {
        path: 'agent-families/new',
        data: { directoryKind: 'agent-families', detail: true },
        loadComponent: () =>
          import('./feature/policy-directory-create.page').then(
            module => module.PolicyDirectoryCreatePage,
          ),
      },
      {
        path: 'agent-families/:agentFamilyName/policies/:policyId/history',
        data: { policyScope: 'agentFamily', detail: true },
        loadComponent: () =>
          import('./feature/policy-history.page').then(
            module => module.PolicyHistoryPage,
          ),
      },
      {
        path: 'agent-families/:agentFamilyName/policies/new',
        data: { policyScope: 'agentFamily', detail: true },
        loadComponent: () =>
          import('./feature/policy-create.page').then(
            module => module.PolicyCreatePage,
          ),
      },
      {
        path: 'agent-families/:agentFamilyName',
        data: { policyScope: 'agentFamily', directory: true },
        loadComponent: () =>
          import('./feature/policy-list.page').then(
            module => module.PolicyListPage,
          ),
      },
      {
        path: 'projects',
        pathMatch: 'full',
        data: { directoryKind: 'projects', directory: true },
        loadComponent: () =>
          import('./feature/policy-directory-list.page').then(
            module => module.PolicyDirectoryListPage,
          ),
      },
      {
        path: 'projects/new',
        data: { directoryKind: 'projects', detail: true },
        loadComponent: () =>
          import('./feature/policy-directory-create.page').then(
            module => module.PolicyDirectoryCreatePage,
          ),
      },
      {
        path: 'projects/:projectId/policies/:policyId/history',
        data: { policyScope: 'project', detail: true },
        loadComponent: () =>
          import('./feature/policy-history.page').then(
            module => module.PolicyHistoryPage,
          ),
      },
      {
        path: 'projects/:projectId/policies/new',
        data: { policyScope: 'project', detail: true },
        loadComponent: () =>
          import('./feature/policy-create.page').then(
            module => module.PolicyCreatePage,
          ),
      },
      {
        path: 'projects/:projectId',
        data: { policyScope: 'project', directory: true },
        loadComponent: () =>
          import('./feature/policy-list.page').then(
            module => module.PolicyListPage,
          ),
      },
    ],
  },
];
