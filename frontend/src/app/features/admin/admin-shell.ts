import { Component, inject, OnInit } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Auth } from '../../core/services/auth';
import { AdminLive } from './admin-live';

@Component({
  selector: 'app-admin-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  providers: [AdminLive],
  styleUrl: './admin.scss',
  template: `
    <div class="admin-shell">
      <aside class="admin-sidebar">
        <strong>VoltTech Store<small>Quản trị viên</small></strong>
        <nav aria-label="Quản trị">
          <a routerLink="/admin/dashboard" routerLinkActive="current" ariaCurrentWhenActive="page">Tổng quan</a>
          <a routerLink="/admin/products" routerLinkActive="current" ariaCurrentWhenActive="page">Sản phẩm</a>
          <a routerLink="/admin/categories" routerLinkActive="current" ariaCurrentWhenActive="page">Danh mục</a>
          <a routerLink="/admin/orders" routerLinkActive="current" ariaCurrentWhenActive="page">Đơn hàng</a>
        </nav>
        <a class="store-link" routerLink="/">Về cửa hàng ↗</a>
      </aside>
      <div class="admin-content">
        <header class="toolbar admin-status">
          <span class="admin-breadcrumb">Quản trị viên</span>
          <div class="actions">
            @if (live.status() === 'online') {
              <span class="connection">Thông báo trực tiếp</span>
            } @else if (live.status() === 'connecting') {
              <span class="muted" role="status">Đang kết nối thông báo…</span>
            } @else {
              <button class="button button-outline" type="button" (click)="live.connect()">Kết nối lại thông báo</button>
            }
            @if (user(); as account) {
              <a class="admin-account" routerLink="/account/profile">
                <span aria-hidden="true">{{ account.fullName.slice(0, 1).toUpperCase() }}</span>
                {{ account.fullName }}
              </a>
            }
          </div>
        </header>
        <router-outlet />
      </div>
      @if (live.toast(); as toast) {
        <div class="toast">
          <p role="status">Đơn mới <strong>{{ toast.orderCode }}</strong></p>
          <a class="text-action" [routerLink]="['/admin/orders', toast.orderId]" (click)="live.toast.set(null)">Xem đơn</a>
          <button class="text-action" type="button" (click)="live.toast.set(null)">Đóng</button>
        </div>
      }
    </div>
  `,
})
export class AdminShell implements OnInit {
  protected readonly live = inject(AdminLive);
  protected readonly user = inject(Auth).user;
  ngOnInit(): void { void this.live.connect(); }
}
