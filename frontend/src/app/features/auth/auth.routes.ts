import { Routes } from '@angular/router';

const authPage = () => import('./auth-page').then((m) => m.AuthPage);

export const AUTH_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'login' },
  {
    path: 'login',
    title: 'Đăng nhập | VoltTech Store',
    data: { mode: 'login' },
    loadComponent: authPage,
  },
  {
    path: 'register',
    title: 'Đăng ký | VoltTech Store',
    data: { mode: 'register' },
    loadComponent: authPage,
  },
];
