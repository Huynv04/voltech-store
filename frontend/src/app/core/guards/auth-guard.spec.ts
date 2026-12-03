import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';
import { UserRole } from '../services/auth.models';

describe('Auth routes', () => {
  function startAs(role?: UserRole): void {
    if (role) {
      sessionStorage.setItem('volttech.auth.session', JSON.stringify({
        accessToken: 'access',
        refreshToken: 'refresh',
        expiresAt: '2099-12-01T00:00:00Z',
        user: { id: 1, fullName: 'VoltTech Test', email: 'user@example.test', role },
      }));
    } else {
      sessionStorage.removeItem('volttech.auth.session');
    }
    TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient()] });
  }

  afterEach(() => sessionStorage.removeItem('volttech.auth.session'));

  it('brings guests to login and keeps the checkout URL', async () => {
    startAs();
    await RouterTestingHarness.create('/checkout');
    const router = TestBed.inject(Router);
    expect(router.url).toContain('/auth/login');
    expect(router.parseUrl(router.url).queryParams['returnUrl']).toBe('/checkout');
  });

  it('blocks a Customer from the Admin and Shipper areas', async () => {
    startAs('Customer');
    const harness = await RouterTestingHarness.create('/admin');
    const router = TestBed.inject(Router);
    expect(router.url).toBe('/forbidden');
    await harness.navigateByUrl('/shipper');
    expect(router.url).toBe('/forbidden');
    await harness.navigateByUrl('/account/profile');
    expect(router.url).toBe('/account/profile');
  });

  it('redirects signed-in staff from login to their workspace', async () => {
    startAs('Shipper');
    await RouterTestingHarness.create('/auth/login');
    expect(TestBed.inject(Router).url).toBe('/shipper');
  });
});
