import { Routes } from '@angular/router';

export const ADMINISTRATION_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./feature/administration.page').then(
        module => module.AdministrationPage,
      ),
    children: [
      {
        path: 'users',
        data: { directory: true },
        loadComponent: () =>
          import('./feature/users.page').then(module => module.UsersPage),
      },
      {
        path: 'code-reviewers',
        data: { directory: true },
        loadComponent: () =>
          import('./feature/settings.page').then(
            module => module.SettingsPage,
          ),
      },
      {
        path: 'hooks',
        data: { directory: true },
        loadComponent: () =>
          import('./feature/lua-hooks.page').then(module => module.LuaHooksPage),
      },
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'projections',
      },
      {
        path: 'projections',
        data: { directory: true },
        loadComponent: () =>
          import('./feature/projection-administration.page').then(
            module => module.ProjectionAdministrationPage,
          ),
      },
      {
        path: 'outbox',
        data: { directory: true },
        loadComponent: () =>
          import('./feature/outbox-administration.page').then(
            module => module.OutboxAdministrationPage,
          ),
      },
      {
        path: 'database',
        data: { directory: true },
        loadComponent: () =>
          import('./feature/database-administration.page').then(
            module => module.DatabaseAdministrationPage,
          ),
      },
      {
        path: 'cleanup',
        data: { directory: true },
        loadComponent: () =>
          import('./feature/tool-call-cleanup.page').then(
            module => module.ToolCallCleanupPage,
          ),
      },
      {
        path: 'queues',
        data: { directory: true },
        loadComponent: () =>
          import('./feature/queue-administration.page').then(
            module => module.QueueAdministrationPage,
          ),
      },
    ],
  },
];
