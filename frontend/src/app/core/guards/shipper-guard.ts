import { CanActivateFn } from '@angular/router';
import { requireUser } from './auth-guard';

export const shipperGuard: CanActivateFn = (_route, state) => requireUser(state.url, 'Shipper');
