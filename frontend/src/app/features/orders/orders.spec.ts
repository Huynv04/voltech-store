import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';
import { Order } from '../../core/services/orders';

const sessionKey = 'volttech.auth.session';
const order: Order = {
  id: 7, orderCode: 'ORD-20261204-000007', orderStatus: 'Pending', paymentStatus: 'Unpaid',
  paymentMethod: 'COD', totalAmount: 2000, createdAt: '2026-12-04T08:00:00Z', expiresAt: null,
  items: [{ productId: 1, productNameSnapshot: 'Laptop mẫu', unitPriceAtPurchase: 2000, quantity: 1 }],
};

describe('Storefront orders', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    localStorage.removeItem('volttech.cart.guest');
    sessionStorage.setItem(sessionKey, JSON.stringify({
      accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01',
      user: { id: 1, role: 'Customer', fullName: 'Khách Hàng', email: 'customer@example.test', phoneNumber: '0912345678' },
    }));
    TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    http.verify();
    sessionStorage.removeItem(sessionKey);
  });

  it('submits COD without client-side pricing, refreshes the cart and opens order history', async () => {
    const harness = await RouterTestingHarness.create('/checkout');
    http.expectOne('/api/cart').flush({ totalQuantity: 1, subtotal: 2000, items: [
      { productId: 1, name: 'Laptop mẫu', quantity: 1, canFulfill: true, lineTotal: 2000 },
    ] });
    harness.detectChanges();
    const root = harness.routeNativeElement!;
    const address = root.querySelector<HTMLTextAreaElement>('#shipping-address')!;
    address.value = '123 Nguyễn Trãi, Quận 5';
    address.dispatchEvent(new Event('input', { bubbles: true }));
    root.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    const create = http.expectOne({ method: 'POST', url: '/api/orders' });
    expect(create.request.body).toEqual({
      receiverName: 'Khách Hàng', receiverPhone: '0912345678', shippingAddress: address.value,
      orderNote: '', paymentMethod: 'COD',
    });
    create.flush(order);
    http.expectOne('/api/cart').flush({ items: [], totalQuantity: 0, subtotal: 0 });
    await harness.fixture.whenStable();
    http.expectOne('/api/orders?page=1').flush({ items: [order], page: 1, hasMore: false });
    expect(TestBed.inject(Router).url).toBe('/account/orders?notice=created');
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain(order.orderCode);
  });

  it('only reports the payment state returned by the API', async () => {
    const harness = await RouterTestingHarness.create(
      '/payment/vnpay/return?vnp_SecureHash=fixture&vnp_ResponseCode=00&vnp_TxnRef=fixture',
    );
    await new Promise((resolve) => setTimeout(resolve, 10));
    const result = http.expectOne((req) => req.url === '/api/payments/vnpay/return');
    expect(result.request.method).toBe('GET');
    result.flush({ ...order, paymentMethod: 'VNPay', orderStatus: 'Cancelled' });
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Chưa thanh toán');
    expect(harness.routeNativeElement?.textContent).not.toContain('Đã thanh toán');
  });

  it('shows delivery photos for a completed order on request', async () => {
    const harness = await RouterTestingHarness.create('/account/orders');
    http.expectOne('/api/orders?page=1').flush({
      items: [{ ...order, orderStatus: 'Completed', paymentStatus: 'Paid' }], page: 1, hasMore: false,
    });
    harness.detectChanges();
    http.expectNone('/api/orders/7/proofs');
    const root = harness.routeNativeElement!;
    const open = [...root.querySelectorAll('button')].find(button => button.textContent?.includes('Xem ảnh giao hàng'))!;
    open.click();
    harness.detectChanges();
    const url = 'https://api.cloudinary.com/proof.webp';
    http.expectOne('/api/orders/7/proofs').flush([{ id: 3, url }, { id: 4, url: null }]);
    harness.detectChanges();
    expect(root.querySelector('app-delivery-proof-gallery img')?.getAttribute('src')).toBe(url);
    expect(root.textContent).toContain('Chưa mở được ảnh 2');
  });
});
