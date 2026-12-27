import { Routes } from '@angular/router';

const loadExecutions = () =>
  import('./feature/executions.page').then(module => module.ExecutionsPage);
const loadEditor = () =>
  import('./feature/task-editor.page').then(module => module.TaskEditorPage);

export const TASKS_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'executions' },
  {
    path: 'executions',
    pathMatch: 'full',
    data: { directory: true, completed: false },
    loadComponent: loadExecutions,
  },
  {
    path: 'history',
    data: { directory: true, completed: true },
    loadComponent: loadExecutions,
  },
  {
    path: 'schedules',
    pathMatch: 'full',
    data: { directory: true },
    loadComponent: () =>
      import('./feature/schedules.page').then(module => module.SchedulesPage),
  },
  { path: 'new', data: { detail: true }, loadComponent: loadEditor },
  {
    path: 'executions/:taskId',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/execution-details.page').then(module => module.ExecutionDetailsPage),
  },
  { path: 'schedules/:scheduleId/edit', data: { detail: true }, loadComponent: loadEditor },
  {
    path: 'schedules/:scheduleId',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/schedule-details.page').then(module => module.ScheduleDetailsPage),
  },
];
