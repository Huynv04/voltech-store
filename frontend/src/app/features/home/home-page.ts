import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { roleHome } from '../../core/guards/auth-guard';
import { Auth } from '../../core/services/auth';

@Component({
  selector: 'app-home-page',
  imports: [RouterLink],
  template: `
    <section class="hero" aria-labelledby="home-heading">
      <div>
        <h1 id="home-heading">VoltTech Store</h1>
        @if (user(); as currentUser) {
          <p>Chào {{ currentUser.fullName }}.</p>
          <a class="button button-primary" [routerLink]="accountRoute(currentUser.role)">Mở tài khoản</a>
        } @else {
          <p>Đăng nhập để lưu giỏ hàng và theo dõi đơn mua của bạn.</p>
          <div class="hero-actions">
            <a class="button button-primary" routerLink="/auth/login">Đăng nhập</a>
            <a class="button button-outline" routerLink="/auth/register">Tạo tài khoản</a>
          </div>
        }
      </div>
    </section>
  `,
  styles: `
    .hero {
      display: grid;
      align-items: center;
      width: min(100% - 2rem, 72rem);
      min-height: clamp(17rem, 44vw, 29rem);
      margin: clamp(1rem, 3vw, 2.5rem) auto;
      padding: clamp(1.4rem, 7vw, 5rem);
      border: 1px solid #f2d5c8;
      border-radius: 1.4rem;
      background: radial-gradient(ellipse at 96% 0%, #ffd1ba, transparent 57%), #fff8f2;
    }
    h1 { font-size: clamp(2.5rem, 8vw, 5.75rem); }
    p { max-width: 38ch; margin: 0.8rem 0 1.6rem; color: var(--ink-muted); font-size: 1.1rem; }
    .hero-actions { display: flex; flex-wrap: wrap; gap: 0.65rem; }
  `,
})
export class HomePage {
  readonly user = inject(Auth).user;
  readonly accountRoute = roleHome;
}
