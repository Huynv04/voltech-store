import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';
import { CatalogProduct } from '../../core/services/catalog';

const product: CatalogProduct = {
  id: 7, categoryId: 1, sku: 'LAP-007', slug: 'laptop', name: 'Laptop mẫu',
  price: 3000000, discountPrice: 2000000, stockQuantity: 2, description: 'Mô tả',
  imageUrl: '/cover.jpg', images: [
    { id: 1, imageUrl: '/cover.jpg', displayOrder: 0 },
    { id: 2, imageUrl: '/detail.jpg', displayOrder: 1 },
  ],
};

describe('ProductDetail', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('selects a gallery image and clamps quantity to stock', async () => {
    const harness = await RouterTestingHarness.create('/products/7');
    http.expectOne('/api/products/7').flush(product);
    harness.detectChanges();
    const root = harness.routeNativeElement!;
    expect(root.querySelector('h1')?.textContent).toContain('Laptop mẫu');
    root.querySelector<HTMLButtonElement>('[aria-label="Xem ảnh 2"]')!.click();
    harness.detectChanges();
    expect(root.querySelector('.main-image img')?.getAttribute('src')).toBe('/detail.jpg');
    const increase = root.querySelector<HTMLButtonElement>('[aria-label="Tăng số lượng"]')!;
    increase.click();
    harness.detectChanges();
    expect(increase.disabled).toBe(true);
    const quantity = root.querySelector<HTMLInputElement>('#product-quantity')!;
    expect(quantity.value).toBe('2');
    expect(root.querySelector('.subtotal')?.textContent).toContain('4.000.000');

    quantity.value = '99';
    quantity.dispatchEvent(new Event('input', { bubbles: true }));
    harness.detectChanges();
    expect(quantity.getAttribute('aria-invalid')).toBe('true');
    expect(root.querySelector('.subtotal')).toBeNull();
    quantity.dispatchEvent(new Event('blur'));
    harness.detectChanges();
    expect(quantity.value).toBe('2');
  });

  it('hides the quantity selector for sold-out products and handles missing products', async () => {
    const harness = await RouterTestingHarness.create('/products/7');
    http.expectOne('/api/products/7').flush({ ...product, stockQuantity: 0 });
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Hết hàng');
    expect(harness.routeNativeElement?.querySelector('#product-quantity')).toBeNull();

    await harness.navigateByUrl('/products/8');
    http.expectOne('/api/products/8').flush(null, { status: 404, statusText: 'Not Found' });
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Không tìm thấy sản phẩm');
  });
});
