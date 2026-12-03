import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';
import { authInterceptor } from '../../core/interceptors/auth-interceptor';
import { Auth } from '../../core/services/auth';
import { CartService } from '../../core/stores/cart';

const STORAGE_KEY = 'volttech.cart.guest';
const SESSION_KEY = 'volttech.auth.session';
const category = { id: 1, name: 'Laptop', slug: 'laptop', description: null };
const product = {
  id: 7, categoryId: 1, sku: 'LAP-007', slug: 'thinkpad', name: 'ThinkPad mẫu',
  price: 3000000, discountPrice: 2000000, stockQuantity: 3,
  description: 'Laptop', imageUrl: '', images: [],
};
const productPage = { items: [product], page: 1, pageSize: 12, totalCount: 1 };
const customer = {
  accessToken: 'test-access', refreshToken: 'test-refresh', expiresAt: '2099-01-01',
  user: { id: 1, role: 'Customer', email: 'customer@example.test', fullName: 'Khách hàng' },
};

function summary(quantity: number) {
  const item = {
    productId: product.id, name: product.name, imageUrl: '', quantity,
    unitPrice: 2000000, lineTotal: quantity * 2000000, availableStock: 3, canFulfill: true,
  };
  return { items: quantity ? [item] : [], totalQuantity: quantity, subtotal: item.lineTotal };
}

function fill(root: HTMLElement, id: string, value: string): void {
  const input = root.querySelector<HTMLInputElement>(`#${id}`)!;
  input.value = value;
  input.dispatchEvent(new Event('input', { bubbles: true }));
}

describe('Storefront cart flow', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.removeItem(STORAGE_KEY);
    sessionStorage.removeItem(SESSION_KEY);
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    localStorage.removeItem(STORAGE_KEY);
    sessionStorage.removeItem(SESSION_KEY);
  });

  it('navigates Home → search → detail → Guest cart → login/merge → Customer cart', async () => {
    const harness = await RouterTestingHarness.create('/');
    const root = () => harness.routeNativeElement!;
    const settle = async () => {
      await harness.fixture.whenStable();
      harness.detectChanges();
    };
    function click(selector: string): void {
      root().querySelector<HTMLElement>(selector)!.click();
    }

    http.expectOne('/api/categories').flush([category]);
    http.expectOne((r) => r.url === '/api/products').flush(productPage);
    harness.detectChanges();
    click('.hero-cta');
    await settle();
    http.expectOne('/api/categories').flush([category]);
    http.expectOne((r) => r.url === '/api/products').flush(productPage);
    fill(root(), 'catalog-search', 'ThinkPad');
    await new Promise((resolve) => setTimeout(resolve, 390));
    await settle();
    http.expectOne((r) => r.url === '/api/products' && r.params.get('searchTerm') === 'ThinkPad')
      .flush(productPage);
    harness.detectChanges();

    click('app-product-card a');
    await settle();
    http.expectOne('/api/products/7').flush(product);
    harness.detectChanges();
    click('[aria-label="Tăng số lượng"]');
    harness.detectChanges();
    click('.cart-actions button');
    harness.detectChanges();
    expect(root().textContent).toContain('Đã thêm vào giỏ');
    expect(JSON.parse(localStorage.getItem(STORAGE_KEY)!)[0].quantity).toBe(2);

    click('.cart-actions a');
    await settle();
    expect(root().textContent).toContain('ThinkPad mẫu');
    expect(root().textContent).toContain('4.000.000');
    http.expectNone('/api/cart');
    click('a[href^="/auth/login"]');
    await settle();
    fill(root(), 'email', customer.user.email);
    fill(root(), 'password', 'temporary-test');
    root().querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    http.expectOne('/api/auth/login').flush(customer);
    await settle();

    const merge = http.expectOne('/api/cart/merge');
    expect(merge.request.body).toEqual({ items: [{ productId: 7, quantity: 2 }] });
    expect(merge.request.headers.get('Authorization')).toBe('Bearer test-access');
    expect(localStorage.getItem(STORAGE_KEY)).not.toBeNull();
    merge.flush(summary(3));
    harness.detectChanges();
    expect(TestBed.inject(Router).url).toBe('/cart');
    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
    expect(root().textContent).toContain('6.000.000');

    click('[aria-label="Giảm số lượng ThinkPad mẫu"]');
    http.expectOne({ method: 'PATCH', url: '/api/cart/items/7' }).flush(summary(2));
    harness.detectChanges();
    expect(root().textContent).toContain('4.000.000');
    click('[aria-label="Xóa ThinkPad mẫu"]');
    http.expectOne({ method: 'DELETE', url: '/api/cart/items/7' }).flush(summary(0));
    harness.detectChanges();
    expect(root().textContent).toContain('Giỏ hàng đang trống');
  });

  it('restores the Guest cart from storage and retains it after an unsuccessful merge', () => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(summary(2).items));
    const cart = TestBed.inject(CartService);
    expect(cart.summary().totalQuantity).toBe(2);
    TestBed.inject(Auth).login({ email: customer.user.email, password: 'temporary-test' }).subscribe();
    http.expectOne('/api/auth/login').flush(customer);
    TestBed.tick();
    http.expectOne('/api/cart/merge').flush(null, { status: 503, statusText: 'Unavailable' });
    expect(cart.mergeFailed()).toBe(true);
    expect(localStorage.getItem(STORAGE_KEY)).not.toBeNull();
  });

  it('restores a Customer session and adds directly to the server cart', () => {
    sessionStorage.setItem(SESSION_KEY, JSON.stringify(customer));
    const cart = TestBed.inject(CartService);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/cart' }).flush(summary(1));
    cart.add(product, 2).subscribe();
    const add = http.expectOne({ method: 'POST', url: '/api/cart/items' });
    expect(add.request.body).toEqual({ productId: 7, quantity: 2 });
    add.flush(summary(3));
    expect(cart.summary().totalQuantity).toBe(3);
    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
  });
});
