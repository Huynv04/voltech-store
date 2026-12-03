import { Routes } from '@angular/router';
import { AdminShell } from './admin-shell';

export const ADMIN_ROUTES: Routes = [{
  path: '',
  component: AdminShell,
  children: [
    { path: '', pathMatch: 'full', title: 'Tổng quan quản trị | VoltTech', loadComponent: () => import('./dashboard').then(m => m.AdminDashboardPage) },
    { path: 'products', title: 'Quản lý sản phẩm | VoltTech', loadComponent: () => import('./products').then(m => m.AdminProductsPage) },
    { path: 'categories', title: 'Quản lý danh mục | VoltTech', loadComponent: () => import('./categories').then(m => m.AdminCategoriesPage) },
    { path: 'orders', title: 'Quản lý đơn hàng | VoltTech', loadComponent: () => import('./orders').then(m => m.AdminOrdersPage) },
  ],
}];
