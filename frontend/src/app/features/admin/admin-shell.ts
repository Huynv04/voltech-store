import { Component, inject, OnInit } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AdminLive } from './admin-live';

@Component({
  selector: 'app-admin-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  providers: [AdminLive],
  styleUrl: './admin.scss',
  template: `
    <div class="admin-shell">
      <header class="toolbar">
        <strong>Quản trị VoltTech</strong>
        @if (live.status() === 'online') {
          <span class="connection">Thông báo trực tiếp</span>
        } @else if (live.status() === 'connecting') {
          <span class="muted" role="status">Đang kết nối thông báo…</span>
        } @else {
          <button class="button button-outline" type="button" (click)="live.connect()">Kết nối lại thông báo</button>
        }
      </header>
      <nav class="tabs" aria-label="Quản trị">
        <a routerLink="/admin" routerLinkActive="current" [routerLinkActiveOptions]="{ exact: true }" ariaCurrentWhenActive="page">Tổng quan</a>
        <a routerLink="/admin/products" routerLinkActive="current" ariaCurrentWhenActive="page">Sản phẩm</a>
        <a routerLink="/admin/categories" routerLinkActive="current" ariaCurrentWhenActive="page">Danh mục</a>
        <a routerLink="/admin/orders" routerLinkActive="current" ariaCurrentWhenActive="page">Đơn hàng</a>
      </nav>
      @if (live.toast(); as toast) {
        <div class="toast">
          <p role="status">Đơn mới <strong>{{ toast.orderCode }}</strong></p>
          <a class="text-action" routerLink="/admin/orders" [queryParams]="{ id: toast.orderId }" (click)="live.toast.set(null)">Xem đơn</a>
          <button class="text-action" type="button" (click)="live.toast.set(null)">Đóng</button>
        </div>
      }
      <router-outlet />
    </div>
  `,
})
export class AdminShell implements OnInit {
  protected readonly live = inject(AdminLive);
  ngOnInit(): void { void this.live.connect(); }
}
