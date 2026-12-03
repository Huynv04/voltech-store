import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Auth } from '../services/auth';
import { UserRole } from '../services/auth.models';

export const authGuard: CanActivateFn = (_route, state) => requireUser(state.url);

export function requireUser(returnUrl: string, role?: UserRole) {
  const user = inject(Auth).user();
  const router = inject(Router);
  if (!user) {
    return router.createUrlTree(['/auth/login'], { queryParams: { returnUrl } });
  }
  return role && user.role !== role ? router.createUrlTree(['/forbidden']) : true;
}

export const guestGuard: CanActivateFn = () => {
  const user = inject(Auth).user();
  return user ? inject(Router).parseUrl(roleHome(user.role)) : true;
};

export function roleHome(role: UserRole): string {
  switch (role) {
    case 'Admin':
      return '/admin';
    case 'Shipper':
      return '/shipper';
    case 'Customer':
      return '/account';
  }
}
