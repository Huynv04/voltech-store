import { Routes } from '@angular/router';
import { adminGuard } from './core/guards/admin-guard';
import { authGuard, guestGuard, requireUser } from './core/guards/auth-guard';
import { shipperGuard } from './core/guards/shipper-guard';

const workspace = () => import('./features/workspace/workspace-page').then((m) => m.WorkspacePage);

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: 'VoltTech Store',
    loadComponent: () => import('./features/home/home-page').then((m) => m.HomePage),
  },
  {
    path: 'products',
    pathMatch: 'full',
    title: 'Sản phẩm | VoltTech Store',
    loadComponent: () =>
      import('./features/catalog/product-catalog').then((m) => m.ProductCatalogComponent),
  },
  {
    path: 'products/:id',
    title: 'Chi tiết sản phẩm | VoltTech Store',
    loadComponent: () =>
      import('./features/product-detail/product-detail').then((m) => m.ProductDetailComponent),
  },
  {
    path: 'cart',
    title: 'Giỏ hàng | VoltTech Store',
    loadComponent: () => import('./features/cart/cart-page').then((m) => m.CartComponent),
  },
  {
    path: 'auth',
    canActivateChild: [guestGuard],
    loadChildren: () => import('./features/auth/auth.routes').then((m) => m.AUTH_ROUTES),
  },
  { path: 'login', redirectTo: 'auth/login', pathMatch: 'full' },
  { path: 'register', redirectTo: 'auth/register', pathMatch: 'full' },
  {
    path: 'account',
    canActivate: [authGuard],
    canActivateChild: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'profile' },
      {
        path: 'profile',
        title: 'Tài khoản | VoltTech Store',
        loadComponent: () => import('./features/account/account-profile').then(m => m.AccountProfileComponent),
      },
      {
        path: 'orders',
        canActivate: [(_route, state) => requireUser(state.url, 'Customer')],
        title: 'Đơn hàng | VoltTech Store',
        loadComponent: () => import('./features/orders/order-history').then((m) => m.OrderHistoryComponent),
      },
    ],
  },
  {
    path: 'checkout',
    canActivate: [(_route, state) => requireUser(state.url, 'Customer')],
    title: 'Đặt hàng | VoltTech Store',
    loadComponent: () => import('./features/orders/checkout').then((m) => m.CheckoutComponent),
  },
  {
    path: 'payment/vnpay/return',
    canActivate: [(_route, state) => requireUser(state.url, 'Customer')],
    title: 'Kết quả thanh toán | VoltTech Store',
    loadComponent: () => import('./features/orders/payment-callback').then((m) => m.PaymentCallbackComponent),
  },
  {
    path: 'admin',
    canActivate: [adminGuard],
    canActivateChild: [adminGuard],
    loadChildren: () => import('./features/admin/admin.routes').then((m) => m.ADMIN_ROUTES),
  },
  {
    path: 'shipper',
    canActivate: [shipperGuard],
    canActivateChild: [shipperGuard],
    children: [
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'orders',
      },
      {
        path: 'orders',
        title: 'Đơn được phân công | VoltTech Store',
        loadComponent: () => import('./features/shipper/shipper-orders').then(m => m.ShipperOrdersComponent),
      },
    ],
  },
  {
    path: 'forbidden',
    title: 'Không có quyền truy cập | VoltTech Store',
    data: { heading: 'Không có quyền truy cập', message: 'Vai trò hiện tại không có quyền mở trang này.' },
    loadComponent: workspace,
  },
  {
    path: '**',
    title: 'Không tìm thấy trang | VoltTech Store',
    data: { heading: 'Không tìm thấy trang', message: 'Kiểm tra lại đường dẫn hoặc quay về trang chủ.' },
    loadComponent: workspace,
  },
];
