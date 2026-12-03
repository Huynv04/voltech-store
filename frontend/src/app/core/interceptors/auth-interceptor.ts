import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Auth, SKIP_AUTH } from '../services/auth';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const base = inject(DOCUMENT).baseURI;
  const requestUrl = new URL(request.url, base);
  const api = new URL(`${environment.apiBaseUrl}/`, base);
  if (
    request.context.get(SKIP_AUTH) ||
    request.headers.has('Authorization') ||
    requestUrl.origin !== api.origin ||
    !requestUrl.pathname.startsWith(api.pathname)
  ) {
    return next(request);
  }

  const auth = inject(Auth);
  const router = inject(Router);
  const token = auth.accessToken();
  if (!token) {
    return next(request);
  }

  const version = auth.sessionVersion;
  const authorized = (accessToken: string) =>
    request.clone({ setHeaders: { Authorization: `Bearer ${accessToken}` } });

  return next(authorized(token)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }
      const returnUrl = router.url;
      return auth.refreshAfterUnauthorized(token, version).pipe(
        catchError((refreshError: unknown) => {
          if (!auth.user()) {
            void router.navigate(['/auth/login'], { queryParams: { returnUrl } });
          }
          return throwError(() => refreshError);
        }),
        switchMap((newToken) => next(authorized(newToken)).pipe(
          catchError((retryError: unknown) => {
            if (retryError instanceof HttpErrorResponse && retryError.status === 401 &&
                auth.sessionVersion === version && auth.accessToken() === newToken) {
              auth.clearSession(version);
              void router.navigate(['/auth/login'], { queryParams: { returnUrl } });
            }
            return throwError(() => retryError);
          }),
        )),
      );
    }),
  );
};
