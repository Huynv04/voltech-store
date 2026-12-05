import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject } from 'rxjs';
import { vi } from 'vitest';
import { routes } from '../../app.routes';
import { AdminLive } from './admin-live';
import { AdminShell } from './admin-shell';

const sessionKey = 'volttech.auth.session';
const category = { id: 3, name: 'Laptop', description: null, slug: 'laptop' };

describe('Admin Portal', () => {
  let http: HttpTestingController;
  let events: Subject<void>;
  let toast: ReturnType<typeof signal<{ orderId: number; orderCode: string } | null>>;

  beforeEach(() => {
    sessionStorage.setItem(sessionKey, JSON.stringify({
      accessToken: 'admin-test-token', refreshToken: 'admin-test-refresh', expiresAt: '2099-01-01',
      user: { id: 1, role: 'Admin', fullName: 'Admin', email: 'admin@example.test' },
    }));
    events = new Subject<void>();
    toast = signal(null);
    TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()] })
      .overrideComponent(AdminShell, { set: { providers: [
        { provide: AdminLive, useValue: { events, toast, status: signal('online'), connect: vi.fn() } },
      ] } });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    sessionStorage.removeItem(sessionKey);
  });

  it('refreshes dashboard data on a new order notification and shows the toast', async () => {
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    const harness = await RouterTestingHarness.create('/admin');
    const data = {
      revenue: 0, orders: 0, pending: 0, activeProducts: 2, dailyRevenue: [], recentOrders: [],
      totalRevenue: 500000, ordersThisMonth: 2, lowStockProducts: 1, revenueYear: 2026,
      revenueYears: [2026, 2025],
      monthlyRevenue: [{ month: 1, total: 500000 }],
      bestSellingProducts: [{ name: 'Laptop', quantity: 2 }],
    };
    http.expectOne('/api/admin/dashboard').flush(data);
    harness.detectChanges();
    expect(harness.routeNativeElement?.querySelector('.admin-sidebar [aria-current="page"]')
      ?.getAttribute('href')).toBe('/admin/dashboard');
    expect(harness.routeNativeElement?.textContent).toContain('Tổng doanh thu');
    expect(harness.routeNativeElement?.textContent).toContain('Laptop');
    toast.set({ orderId: 7, orderCode: 'ORD-DEMO-007' });
    events.next();
    http.expectOne('/api/admin/dashboard').flush({ ...data, orders: 1, pending: 1 });
    harness.detectChanges();
    expect(harness.routeNativeElement?.querySelector('.toast')?.textContent).toContain('ORD-DEMO-007');

    const years = harness.routeNativeElement!.querySelector<HTMLInputElement>('input[aria-label="Năm doanh thu"]')!;
    years.dispatchEvent(new Event('focus'));
    harness.detectChanges();
    const yearOptions = () => [...harness.routeNativeElement!.querySelectorAll<HTMLButtonElement>('#revenue-year-filter button')];
    expect(yearOptions().map(option => option.textContent?.trim())).toEqual(['Năm 2026', 'Năm 2025']);
    years.value = '2025';
    years.dispatchEvent(new Event('input'));
    harness.detectChanges();
    expect(yearOptions().map(option => option.textContent?.trim())).toEqual(['Năm 2025']);
    yearOptions()[0].click();
    http.expectOne('/api/admin/dashboard?year=2025').flush({ ...data, revenueYear: 2025 });
    harness.detectChanges();
    expect(harness.routeNativeElement!.querySelector<HTMLInputElement>('input[aria-label="Năm doanh thu"]')?.value)
      .toBe('Năm 2025');
    events.next();
    http.expectOne('/api/admin/dashboard?year=2025').flush({ ...data, revenueYear: 2025 });
  });

  it('submits a new category and reloads the table after the response', async () => {
    const harness = await RouterTestingHarness.create('/admin/categories');
    http.expectOne('/api/categories').flush([]);
    harness.detectChanges();
    const root = harness.routeNativeElement!;
    expect(root.querySelector('.admin-sidebar [aria-current="page"]')?.getAttribute('href'))
      .toBe('/admin/categories');
    expect(root.querySelector('form')).toBeNull();
    root.querySelector<HTMLAnchorElement>('a[href="/admin/categories/new"]')!.click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    const name = root.querySelector<HTMLInputElement>('#category-name')!;
    name.value = 'Laptop';
    name.dispatchEvent(new Event('input', { bubbles: true }));
    root.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    const request = http.expectOne({ method: 'POST', url: '/api/categories' });
    expect(request.request.body).toEqual({ name: 'Laptop', description: '' });
    request.flush(category);
    await harness.fixture.whenStable();
    http.expectOne('/api/categories').flush([category]);
    harness.detectChanges();
    expect(root.querySelector('tbody')?.textContent).toContain('Laptop');
  });

  it('requests a PoD preview only when the Admin opens a proof', async () => {
    const harness = await RouterTestingHarness.create('/admin/orders');
    http.expectOne('/api/admin/orders?page=1').flush({ items: [{
      id: 7, orderCode: 'ORD-DEMO-007', orderStatus: 'Delivered', paymentStatus: 'Paid',
      paymentMethod: 'COD', receiverName: 'Khách hàng', totalAmount: 1000, createdAt: '2026-12-04T00:00:00Z',
    }], page: 1, hasMore: false });
    harness.detectChanges();
    http.expectNone('/api/admin/orders/7');
    http.expectNone('/api/admin/shippers');
    harness.routeNativeElement!.querySelector<HTMLAnchorElement>('a[aria-label="Xem đơn ORD-DEMO-007"]')!.click();
    await harness.fixture.whenStable();
    http.expectOne('/api/admin/shippers').flush([]);
    http.expectOne('/api/admin/orders/7').flush({
      order: { id: 7, orderCode: 'ORD-DEMO-007', orderStatus: 'Delivered', paymentStatus: 'Paid', paymentMethod: 'COD', items: [] },
      receiverName: 'Khách hàng', receiverPhone: '0912345678', shippingAddress: '123 Đường Mẫu',
      shipperName: 'Shipper', proofs: [{ id: 2, uploadedAt: '2026-12-04T00:00:00Z' }],
    });
    harness.detectChanges();
    const root = harness.routeNativeElement!;
    http.expectNone('/api/admin/orders/7/proofs/2');
    const openProof = [...root.querySelectorAll<HTMLButtonElement>('button')].find(b => b.textContent?.includes('Xem ảnh'))!;
    openProof.click();
    const imageUrl = 'https://api.cloudinary.com/v1_1/demo/image/download?signature=test';
    http.expectOne('/api/admin/orders/7/proofs/2').flush({ url: imageUrl });
    harness.detectChanges();
    expect(root.querySelector('.proof')?.getAttribute('src')).toBe(imageUrl);
  });

  it('updates visibility from the product list and opens the editor on its own route', async () => {
    const harness = await RouterTestingHarness.create('/admin/products');
    const product = { id: 4, name: 'Laptop mẫu', sku: 'LAPTOP-4', categoryId: 3,
      price: 10000, discountPrice: null, stockQuantity: 3, isActive: true, images: [] };
    const list = { page: 1, pageSize: 12, totalCount: 1 };
    const expectList = () => http.expectOne(request => request.url === '/api/products/admin');
    http.expectOne('/api/categories').flush([category]);
    expectList().flush({ ...list, items: [product] });
    harness.detectChanges();
    harness.routeNativeElement!.querySelector<HTMLButtonElement>('[role="switch"]')!.click();
    const visibility = http.expectOne({ method: 'PATCH', url: '/api/products/4/visibility' });
    expect(visibility.request.body).toEqual({ isActive: false });
    visibility.flush(null, { status: 204, statusText: 'No Content' });
    expectList().flush({ ...list, items: [{ ...product, isActive: false }] });
    harness.detectChanges();
    expect(harness.routeNativeElement!.querySelector('[role="switch"]')?.getAttribute('aria-checked')).toBe('false');
    harness.routeNativeElement!.querySelector<HTMLAnchorElement>('a[href="/admin/products/4/edit"]')!.click();
    await harness.fixture.whenStable();
    http.expectOne('/api/categories').flush([category]);
    http.expectOne('/api/products/admin/4').flush(product);
    harness.detectChanges();
    expect(harness.routeNativeElement!.querySelector<HTMLInputElement>('#product-name')?.value).toBe(product.name);
  });
});
