import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { finalize } from 'rxjs';
import { roleHome } from '../../../core/guards/auth-guard';
import { Auth } from '../../../core/services/auth';
import { CartService } from '../../../core/stores/cart';

@Component({
  selector: 'app-navbar',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './navbar.html',
  styleUrl: './navbar.scss',
})
export class Navbar {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);
  readonly cart = inject(CartService);
  readonly user = this.auth.user;
  readonly accountRoute = roleHome;
  readonly signingOut = signal(false);
  readonly logoutError = signal(false);

  logout(): void {
    if (this.signingOut()) return;

    this.signingOut.set(true);
    this.logoutError.set(false);
    this.auth.logout().pipe(finalize(() => this.signingOut.set(false))).subscribe({
      next: () => void this.router.navigateByUrl('/', { replaceUrl: true }),
      error: () => {
        this.logoutError.set(true);
        void this.router.navigateByUrl('/auth/login', { replaceUrl: true });
      },
    });
  }
}
