import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';

const session = {
  accessToken: 'form-test-access',
  refreshToken: 'form-test-refresh',
  expiresAt: '2099-12-01T00:00:00Z',
  user: { id: 2, email: 'customer@example.test', fullName: 'Khách Hàng', role: 'Customer' },
};

describe('Auth forms', () => {
  function fill(root: HTMLElement, id: string, value: string): void {
    const input = root.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input', { bubbles: true }));
  }

  function submit(root: HTMLElement): void {
    root.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
  }

  beforeEach(() => {
    sessionStorage.removeItem('volttech.auth.session');
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    sessionStorage.removeItem('volttech.auth.session');
  });

  it('blocks mismatched passwords and submits the complete registration form after correction', async () => {
    const harness = await RouterTestingHarness.create('/auth/register');
    const root = harness.routeNativeElement!;
    const backend = TestBed.inject(HttpTestingController);
    fill(root, 'full-name', 'Khách Hàng');
    fill(root, 'email', 'customer@example.test');
    fill(root, 'phone', '0912345678');
    fill(root, 'password', 'test-password');
    fill(root, 'confirm-password', 'different');
    submit(root);
    harness.detectChanges();
    expect(root.querySelector('#confirm-error')?.textContent).toContain('không khớp');
    backend.expectNone('/api/auth/register');

    fill(root, 'confirm-password', 'test-password');
    submit(root);
    const request = backend.expectOne('/api/auth/register');
    expect(request.request.body).toEqual({
      email: 'customer@example.test', password: 'test-password', fullName: 'Khách Hàng',
      phoneNumber: '0912345678', confirmPassword: 'test-password',
    });
    request.flush(session);
    await harness.fixture.whenStable();
    expect(TestBed.inject(Router).url).toBe('/account/profile');
    backend.expectOne('/api/users/me').flush({
      id: 1, email: 'customer@example.test', fullName: 'Khách hàng', phoneNumber: '0912345678',
      avatarUrl: null, role: 'Customer',
    });
  });

  it('shows an invalid-login error and returns to the protected route on success', async () => {
    const harness = await RouterTestingHarness.create('/checkout');
    const root = harness.routeNativeElement!;
    const backend = TestBed.inject(HttpTestingController);
    fill(root, 'email', 'customer@example.test');
    fill(root, 'password', 'test-password');
    submit(root);
    backend.expectOne('/api/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });
    harness.detectChanges();
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('Email hoặc mật khẩu không đúng');

    submit(root);
    backend.expectOne('/api/auth/login').flush(session);
    await harness.fixture.whenStable();
    expect(TestBed.inject(Router).url).toBe('/checkout');
    backend.expectOne('/api/cart').flush({ items: [], subtotal: 0, totalQuantity: 0 });
  });
});
