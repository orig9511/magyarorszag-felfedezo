import { inject } from '@angular/core';
import { Routes, Router } from '@angular/router';
import { AdminApiService } from './admin-api.service';
import { AdminShellComponent } from './admin-shell.component';
import { DashboardComponent } from './dashboard.component';
import { LoginComponent } from './login.component';
import { RunsComponent } from './runs.component';
import { SourcesComponent } from './sources.component';

export const adminGuard = () => {
  const api = inject(AdminApiService);
  const router = inject(Router);
  return api.session().then(() => true).catch(() => router.parseUrl('/login'));
};

export const routes: Routes = [
  {
    path: 'fixtures',
    loadComponent: () => import('./data-operations.component').then(module => module.DataOperationsComponent),
    title: 'Bemutató — Momap admin',
  },
  { path: 'login', component: LoginComponent, title: 'Bejelentkezés — Momap admin' },
  {
    path: '',
    component: AdminShellComponent,
    canActivate: [adminGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', component: DashboardComponent, title: 'Áttekintés — Momap admin' },
      { path: 'sources', component: SourcesComponent, title: 'Adatforrások — Momap admin' },
      { path: 'runs', component: RunsComponent, title: 'Futtatások — Momap admin' },
    ],
  },
  { path: '**', redirectTo: '' },
];
