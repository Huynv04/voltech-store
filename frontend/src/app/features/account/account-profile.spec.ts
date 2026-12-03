import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';
import { Auth } from '../../core/services/auth';
import { AuthUser } from '../../core/services/auth.models';

const key = 'volttech.auth.session';
const user: AuthUser = {
  id: 3, fullName: 'Khách hàng', email: 'customer@example.test', phoneNumber: '0912345678',
  avatarUrl: null, role: 'Customer',
};

describe('AccountProfile', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    sessionStorage.setItem(key, JSON.stringify({
      user, accessToken: 'access', refreshToken: 'refresh', expiresAt: '2099-01-01',
    }));
    TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => { http.verify(); sessionStorage.removeItem(key); });

  async function open() {
    const harness = await RouterTestingHarness.create('/account/profile');
    http.expectOne('/api/users/me').flush(user);
    harness.detectChanges();
    return harness;
  }

  it('saves changed fields and updates the signed-in profile while preserving tokens', async () => {
    const harness = await open();
    const root = harness.routeNativeElement!;
    const input = root.querySelector<HTMLInputElement>('#profile-name')!;
    input.value = '  Khách mới  ';
    input.dispatchEvent(new Event('input', { bubbles: true }));
    root.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    const patch = http.expectOne({ method: 'PATCH', url: '/api/users/me' });
    expect(patch.request.body).toEqual({ fullName: 'Khách mới' });
    patch.flush({ ...user, fullName: 'Khách mới' });
    expect(TestBed.inject(Auth).user()?.fullName).toBe('Khách mới');
    expect(TestBed.inject(Auth).accessToken()).toBe('access');
  });

  it('rejects an oversized avatar, keeps a valid file on error and displays the uploaded avatar', async () => {
    const harness = await open();
    const root = harness.routeNativeElement!;
    const input = root.querySelector<HTMLInputElement>('#avatar-file')!;
    const button = root.querySelector<HTMLButtonElement>('.avatar-panel button')!;
    function choose(file: File): void {
      Object.defineProperty(input, 'files', { configurable: true, value: [file] });
      input.dispatchEvent(new Event('change', { bubbles: true }));
      harness.detectChanges();
    }
    choose(new File([new Uint8Array(2 * 1024 * 1024 + 1)], 'big.png', { type: 'image/png' }));
    expect(button.disabled).toBe(true);
    expect(root.querySelector('[role=alert]')?.textContent).toContain('2 MB');
    const file = new File(['avatar'], 'avatar.png', { type: 'image/png' });
    choose(file);
    button.click();
    const upload = http.expectOne({ method: 'PATCH', url: '/api/users/me/avatar' });
    expect((upload.request.body as FormData).get('file')).toEqual(file);
    upload.flush(null, { status: 502, statusText: 'Bad Gateway' });
    harness.detectChanges();
    expect(button.disabled).toBe(false);
    button.click();
    const avatarUrl = 'https://example.test/avatar.webp';
    http.expectOne('/api/users/me/avatar').flush({ ...user, avatarUrl });
    harness.detectChanges();
    expect(root.querySelector('img.avatar')?.getAttribute('src')).toBe(avatarUrl);
    expect(TestBed.inject(Auth).user()?.avatarUrl).toBe(avatarUrl);
  });
});
