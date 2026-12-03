import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { EMPTY } from 'rxjs';
import { routes } from '../../app.routes';
import { ShipperLive } from '../../features/shipper/shipper-live';
import { ShipperOrdersComponent } from '../../features/shipper/shipper-orders';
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
    TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()] })
      .overrideComponent(ShipperOrdersComponent, { set: { providers: [{
        provide: ShipperLive, useValue: { events: EMPTY, status: signal('offline'), toast: signal(null), connect: async () => {} },
      }] } });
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
    TestBed.inject(HttpTestingController).expectOne('/api/users/me').flush({
      id: 1, email: 'user@example.test', fullName: 'VoltTech Test', phoneNumber: '0912345678',
      avatarUrl: null, role: 'Customer',
    });
    expect(router.url).toBe('/account/profile');
  });

  it('redirects signed-in staff from login to their workspace', async () => {
    startAs('Shipper');
    await RouterTestingHarness.create('/auth/login');
    TestBed.inject(HttpTestingController).expectOne('/api/shipper/orders?page=1')
      .flush({ items: [], page: 1, hasMore: false });
    expect(TestBed.inject(Router).url).toBe('/shipper/orders');
  });
});
