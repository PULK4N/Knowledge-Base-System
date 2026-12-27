import { Routes } from '@angular/router';
import { AppShellComponent } from './layout/app-shell.component';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () =>
      import('./pages/login/feature/login.page').then(module => module.LoginPage),
  },
  {
    path: '',
    component: AppShellComponent,
    children: [
      {
        path: '',
        pathMatch: 'full',
        loadComponent: () =>
          import('./pages/home/dashboard.page').then(module => module.DashboardPage),
      },
      {
        path: 'skills',
        loadChildren: () =>
          import('./pages/skills/skills.routes').then(
            module => module.SKILLS_ROUTES,
          ),
      },
      {
        path: 'policies',
        loadChildren: () =>
          import('./pages/policies/policies.routes').then(
            module => module.POLICIES_ROUTES,
          ),
      },
      {
        path: 'projects',
        loadChildren: () =>
          import('./pages/projects/projects.routes').then(
            module => module.PROJECTS_ROUTES,
          ),
      },
      {
        path: 'features',
        loadChildren: () =>
          import('./pages/features/features.routes').then(
            module => module.FEATURES_ROUTES,
          ),
      },
      {
        path: 'sessions',
        loadChildren: () =>
          import('./pages/memories/memories.routes').then(
            module => module.MEMORIES_ROUTES,
          ),
      },
      {
        path: 'tasks',
        loadChildren: () =>
          import('./pages/tasks/tasks.routes').then(
            module => module.TASKS_ROUTES,
          ),
      },
      {
        path: 'administration',
        loadChildren: () =>
          import('./pages/administration/administration.routes').then(
            module => module.ADMINISTRATION_ROUTES,
          ),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
