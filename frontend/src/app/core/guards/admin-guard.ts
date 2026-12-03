import { CanActivateFn } from '@angular/router';
import { requireUser } from './auth-guard';

export const adminGuard: CanActivateFn = (_route, state) => requireUser(state.url, 'Admin');
