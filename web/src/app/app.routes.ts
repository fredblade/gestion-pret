import { Routes } from '@angular/router';
import { requireRole } from './core/auth';

export const routes: Routes = [
  { path: 'connexion', loadComponent: () => import('./pages/login').then((m) => m.LoginPage) },
  {
    path: 'demandes',
    canActivate: [requireRole('applicant', 'analyst', 'manager')],
    loadComponent: () => import('./pages/application-list').then((m) => m.ApplicationListPage),
  },
  {
    path: 'demandes/nouvelle',
    canActivate: [requireRole('applicant')],
    loadComponent: () => import('./pages/application-form').then((m) => m.ApplicationFormPage),
  },
  {
    path: 'demandes/:id/modifier',
    canActivate: [requireRole('applicant')],
    loadComponent: () => import('./pages/application-form').then((m) => m.ApplicationFormPage),
  },
  {
    path: 'demandes/:id',
    canActivate: [requireRole('applicant', 'analyst', 'manager')],
    loadComponent: () => import('./pages/application-detail').then((m) => m.ApplicationDetailPage),
  },
  {
    path: 'tableau-de-bord',
    canActivate: [requireRole('manager')],
    loadComponent: () => import('./pages/dashboard').then((m) => m.DashboardPage),
  },
  {
    path: 'politique',
    canActivate: [requireRole('analyst', 'manager', 'admin')],
    loadComponent: () => import('./pages/policy').then((m) => m.PolicyPage),
  },
  {
    path: 'utilisateurs',
    canActivate: [requireRole('admin')],
    loadComponent: () => import('./pages/users').then((m) => m.UsersPage),
  },
  { path: '**', redirectTo: 'demandes' },
];
