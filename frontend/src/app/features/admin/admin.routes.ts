import { inject } from '@angular/core';
import { Router, Routes } from '@angular/router';
import { AdminShell } from './admin-shell';

export const ADMIN_ROUTES: Routes = [{
  path: '',
  component: AdminShell,
  children: [
    { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
    { path: 'dashboard', title: 'Tổng quan quản trị | VoltTech', loadComponent: () => import('./dashboard').then(m => m.AdminDashboardPage) },
    { path: 'products', title: 'Quản lý sản phẩm | VoltTech', loadComponent: () => import('./products').then(m => m.AdminProductsPage) },
    { path: 'products/new', title: 'Thêm sản phẩm | VoltTech', loadComponent: () => import('./product-editor').then(m => m.AdminProductEditorPage) },
    { path: 'products/:id/edit', title: 'Chỉnh sửa sản phẩm | VoltTech', loadComponent: () => import('./product-editor').then(m => m.AdminProductEditorPage) },
    { path: 'categories', title: 'Quản lý danh mục | VoltTech', loadComponent: () => import('./categories').then(m => m.AdminCategoriesPage) },
    { path: 'categories/new', title: 'Thêm danh mục | VoltTech', loadComponent: () => import('./category-editor').then(m => m.AdminCategoryEditorPage) },
    { path: 'categories/:id/edit', title: 'Chỉnh sửa danh mục | VoltTech', loadComponent: () => import('./category-editor').then(m => m.AdminCategoryEditorPage) },
    { path: 'orders', pathMatch: 'full', title: 'Quản lý đơn hàng | VoltTech', loadComponent: () => import('./orders').then(m => m.AdminOrdersPage),
      canActivate: [route => {
        const id = route.queryParamMap.get('id');
        return id && /^[1-9]\d*$/.test(id) ? inject(Router).createUrlTree(['/admin/orders', id]) : true;
      }] },
    { path: 'orders/:id', title: 'Chi tiết đơn hàng | VoltTech', loadComponent: () => import('./order-detail').then(m => m.AdminOrderDetailPage) },
  ],
}];
