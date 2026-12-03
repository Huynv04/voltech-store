import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { vi } from 'vitest';
import { Auth } from '../services/auth';
import { AuthSession } from '../services/auth.models';
import { authInterceptor } from './auth-interceptor';

const session: AuthSession = {
  accessToken: 'old-access',
  refreshToken: 'old-refresh',
  expiresAt: '2099-12-01T00:00:00Z',
  user: {
    id: 1, email: 'customer@example.test', fullName: 'Khách hàng',
    phoneNumber: '0912345678', role: 'Customer', avatarUrl: null,
  },
};

describe('authInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let auth: Auth;

  beforeEach(() => {
    sessionStorage.removeItem('volttech.auth.session');
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(Auth);
    auth.login({ email: session.user.email, password: 'test-password' }).subscribe();
    const login = backend.expectOne('/api/auth/login');
    expect(login.request.headers.has('Authorization')).toBe(false);
    login.flush(session);
  });

  afterEach(() => {
    backend.verify();
    sessionStorage.removeItem('volttech.auth.session');
  });

  it('shares one rotation when concurrent API requests receive a 401', () => {
    const responses: string[] = [];
    http.get('/api/cart', { responseType: 'text' }).subscribe((result) => responses.push(result));
    http.get('/api/users/me', { responseType: 'text' }).subscribe((result) => responses.push(result));

    for (const url of ['/api/cart', '/api/users/me']) {
      const request = backend.expectOne(url);
      expect(request.request.headers.get('Authorization')).toBe('Bearer old-access');
      request.flush(null, { status: 401, statusText: 'Unauthorized' });
    }
    const refresh = backend.expectOne('/api/auth/refresh');
    expect(refresh.request.headers.has('Authorization')).toBe(false);
    expect(refresh.request.body).toEqual({ refreshToken: 'old-refresh' });
    refresh.flush({ ...session, accessToken: 'new-access', refreshToken: 'new-refresh' });

    for (const url of ['/api/cart', '/api/users/me']) {
      const retry = backend.expectOne(url);
      expect(retry.request.headers.get('Authorization')).toBe('Bearer new-access');
      retry.flush(url);
    }
    expect(responses).toEqual(['/api/cart', '/api/users/me']);
    expect(auth.accessToken()).toBe('new-access');
  });

  it('clears an expired session when refresh is rejected', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const onError = vi.fn();
    http.get('/api/users/me').subscribe({ error: onError });
    backend.expectOne('/api/users/me').flush(null, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne('/api/auth/refresh').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(auth.accessToken()).toBeNull();
    expect(onError).toHaveBeenCalledOnce();
    expect(navigate).toHaveBeenCalledWith(['/auth/login'], { queryParams: { returnUrl: '/' } });
  });

  it('never sends the bearer token to a third-party origin', () => {
    http.get('https://example.test/api/users/me').subscribe();
    const request = backend.expectOne('https://example.test/api/users/me');
    expect(request.request.headers.has('Authorization')).toBe(false);
    request.flush({});
  });
});
