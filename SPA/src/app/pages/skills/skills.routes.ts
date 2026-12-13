import { Routes } from '@angular/router';

export const SKILLS_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () =>
      import('./feature/skills-list.page').then(
        module => module.SkillsListPage,
      ),
  },
  {
    path: 'new',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/skill-create.page').then(
        module => module.SkillCreatePage,
      ),
  },
  {
    path: ':skillId/references/new',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/skill-reference-create.page').then(
        module => module.SkillReferenceCreatePage,
      ),
  },
  {
    path: ':skillId/attachments/new',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/skill-attachments-add.page').then(
        module => module.SkillAttachmentsAddPage,
      ),
  },
  {
    path: ':skillId/edit',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/skill-edit.page').then(
        module => module.SkillEditPage,
      ),
  },
  {
    path: ':skillId/references/edit',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/skill-reference-edit.page').then(
        module => module.SkillReferenceEditPage,
      ),
  },
  {
    path: ':skillId/references',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/skill-reference.page').then(
        module => module.SkillReferencePage,
      ),
  },
  {
    path: ':skillId',
    data: { detail: true },
    loadComponent: () =>
      import('./feature/skill-details.page').then(
        module => module.SkillDetailsPage,
      ),
  },
];
