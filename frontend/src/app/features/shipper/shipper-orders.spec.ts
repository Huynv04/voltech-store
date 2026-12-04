import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject } from 'rxjs';
import { vi } from 'vitest';
import { routes } from '../../app.routes';
import { Order } from '../../core/services/orders';
import { ShipperLive } from './shipper-live';
import { ShipperOrdersComponent } from './shipper-orders';

const key = 'volttech.auth.session';
const order: Order = {
  id: 7, orderCode: 'ORD-007', orderStatus: 'Confirmed', paymentStatus: 'Unpaid',
  paymentMethod: 'COD', totalAmount: 123000, createdAt: '2026-01-01T00:00:00Z', expiresAt: null, items: [],
};

describe('ShipperOrders', () => {
  let http: HttpTestingController;
  let events: Subject<void>;
  const notice = signal<{ orderId: number; orderCode: string } | null>(null);

  beforeEach(() => {
    notice.set(null);
    events = new Subject<void>();
    sessionStorage.setItem(key, JSON.stringify({
      accessToken: 'access', refreshToken: 'refresh', expiresAt: '2099-01-01',
      user: { id: 3, role: 'Shipper', fullName: 'Shipper', email: 'shipper@example.test' },
    }));
    TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()] })
      .overrideComponent(ShipperOrdersComponent, { set: { providers: [{
        provide: ShipperLive, useValue: { events, toast: notice, status: signal('online'), connect: async () => {} },
      }] } });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => { http.verify(); sessionStorage.removeItem(key); vi.restoreAllMocks(); vi.unstubAllGlobals(); });

  function list() {
    http.expectOne('/api/shipper/orders?page=1').flush({
      items: [{ ...order, receiverName: 'Khách hàng' }], page: 1, hasMore: false,
    });
  }
  function detail(status: Order['orderStatus'], proofCount = 0) {
    http.expectOne('/api/shipper/orders/7').flush({
      order: { ...order, orderStatus: status, paymentStatus: status === 'Delivered' ? 'Paid' : 'Unpaid' },
      receiverName: 'Khách hàng', receiverPhone: '0912345678', shippingAddress: '123 Địa chỉ mẫu', proofCount,
    });
  }
  function button(root: HTMLElement, label: string) {
    return [...root.querySelectorAll<HTMLButtonElement>('button')].find(b => b.textContent?.includes(label))!;
  }
  function drop(root: HTMLElement, files: File[]) {
    const event = new Event('drop', { bubbles: true, cancelable: true });
    Object.defineProperty(event, 'dataTransfer', { value: { files } });
    root.querySelector('.dropzone')!.dispatchEvent(event);
  }

  it('starts shipping, validates dropped images and keeps them on a failed upload', async () => {
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:proof-preview');
    const releasePreview = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {});
    const decode = vi.fn<() => Promise<void>>().mockResolvedValue();
    vi.stubGlobal('Image', class {
      readonly naturalWidth = 4800;
      readonly naturalHeight = 3200;
      readonly decode = decode;
    });
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({ drawImage: vi.fn() } as unknown as CanvasRenderingContext2D);
    const sizes: [number, number][] = [];
    vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation(function (this: HTMLCanvasElement, callback, type) {
      sizes.push([this.width, this.height]);
      const bytes = this.width > 1800 ? 2 * 1024 * 1024 : 500 * 1024;
      callback(new Blob([new Uint8Array(bytes)], { type }));
    });
    const harness = await RouterTestingHarness.create('/shipper/orders?id=7');
    list(); detail('Confirmed'); harness.detectChanges();
    const root = harness.routeNativeElement!;
    expect(root.textContent).toContain('Thu hộ COD');
    button(root, 'Bắt đầu giao').click();
    http.expectOne({ method: 'PATCH', url: '/api/orders/7/start-shipping' }).flush({});
    list(); detail('Shipping'); harness.detectChanges();
    expect(button(root, 'Xác nhận đã giao').disabled).toBe(true);
    drop(root, [new File(['x'], 'wrong.txt', { type: 'text/plain' })]);
    harness.detectChanges();
    expect(root.querySelector('[role=alert]')?.textContent).toContain('JPEG');
    drop(root, [new File([new Uint8Array(12 * 1024 * 1024)], 'proof.jpg', { type: 'image/jpeg' })]);
    harness.detectChanges();
    expect(button(root, 'Xác nhận đã giao').disabled).toBe(false);
    expect(root.querySelector('.local-proof')?.getAttribute('src')).toBe('blob:proof-preview');

    decode.mockRejectedValueOnce(new Error('Invalid image'));
    button(root, 'Xác nhận đã giao').click();
    await vi.waitFor(() => {
      harness.detectChanges();
      expect(root.textContent).toContain('Không thể tối ưu ảnh proof.jpg');
    });
    http.expectNone('/api/orders/7/delivered');

    button(root, 'Xác nhận đã giao').click();
    const upload = await vi.waitFor(() => http.expectOne({ method: 'PATCH', url: '/api/orders/7/delivered' }));
    const files = (upload.request.body as FormData).getAll('files') as File[];
    expect(files).toHaveLength(1);
    expect(files[0]).toMatchObject({ name: 'proof.webp', type: 'image/webp', size: 500 * 1024 });
    expect(sizes).toEqual([[2400, 1600], [1800, 1200]]);
    upload.flush(null, { status: 502, statusText: 'Bad Gateway' });
    harness.detectChanges();
    expect(root.textContent).toContain('proof.jpg');
    button(root, 'Xác nhận đã giao').click();
    const retry = await vi.waitFor(() => http.expectOne('/api/orders/7/delivered'));
    retry.flush({});
    list(); detail('Delivered', 1); harness.detectChanges();
    const savedUrl = 'https://api.cloudinary.com/image.webP';
    http.expectOne('/api/orders/7/proofs').flush([{ id: 13, url: savedUrl }]);
    harness.detectChanges();
    expect(root.textContent).toContain('Đã thanh toán');
    expect(root.textContent).toContain('Đã lưu 1 ảnh');
    expect(root.querySelector('app-delivery-proof-gallery img')?.getAttribute('src')).toBe(savedUrl);
    expect(releasePreview).toHaveBeenCalledWith('blob:proof-preview');
  });

  it('refreshes the list on assignment and opens a deep link from the toast', async () => {
    const harness = await RouterTestingHarness.create('/shipper/orders');
    list();
    notice.set({ orderCode: 'ORD-007', orderId: 7 });
    events.next();
    list();
    harness.detectChanges();
    harness.routeNativeElement!.querySelector<HTMLAnchorElement>('.toast a')!.click();
    await harness.fixture.whenStable();
    detail('Confirmed');
    expect(TestBed.inject(Router).url).toBe('/shipper/orders?id=7');
  });
});
