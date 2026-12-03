import { HttpClient, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';

describe('ProductCatalog', () => {
  let http: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
    TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });
  afterEach(() => http.verify());

  function fill(root: HTMLElement, id: string, value: string): void {
    const input = root.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input', { bubbles: true }));
  }

  async function open(url: string): Promise<RouterTestingHarness> {
    const harness = await RouterTestingHarness.create(url);
    http.expectOne('/api/categories').flush([{ id: 7, name: 'Laptop', slug: 'laptop', description: null }]);
    harness.detectChanges();
    return harness;
  }

  it('debounces search, ignores the same trimmed term, and cancels the old request', async () => {
    const harness = await open('/products?page=2');
    const initialRequest = http.expectOne((r) => r.url === '/api/products' && r.params.get('page') === '2');
    const root = harness.routeNativeElement!;
    fill(root, 'catalog-search', 'T');
    fill(root, 'catalog-search', 'ThinkPad');
    http.expectNone((r) => r.url === '/api/products');

    await new Promise((resolve) => setTimeout(resolve, 390));
    await harness.fixture.whenStable();
    expect(initialRequest.cancelled).toBe(true);
    const result = http.expectOne((r) => r.url === '/api/products' && r.params.get('searchTerm') === 'ThinkPad');
    expect(result.request.params.get('page')).toBe('1');
    expect(router.parseUrl(router.url).queryParams['page']).toBeUndefined();
    result.flush({ items: [], page: 1, pageSize: 12, totalCount: 0 });

    fill(root, 'catalog-search', ' ThinkPad ');
    await new Promise((resolve) => setTimeout(resolve, 390));
    http.expectNone((r) => r.url === '/api/products');
  });

  it('loads filters from the URL and keeps them while paging', async () => {
    const harness = await open('/products?categoryId=7&minPrice=100&maxPrice=2000000&inStock=false&sort=priceAsc');
    const initial = http.expectOne((r) => r.url === '/api/products');
    expect(initial.request.params.get('categoryId')).toBe('7');
    expect(initial.request.params.get('maxPrice')).toBe('2000000');
    expect(initial.request.params.get('inStock')).toBe('false');
    expect(initial.request.params.get('sort')).toBe('priceAsc');
    initial.flush({
      items: [{ id: 1, name: 'Laptop mẫu', price: 1000000, discountPrice: null, stockQuantity: 0, imageUrl: '', images: [] }],
      page: 1, pageSize: 12, totalCount: 24,
    });
    harness.detectChanges();
    const buttons = harness.routeNativeElement!.querySelectorAll<HTMLButtonElement>('app-pagination button');
    expect(buttons[0].disabled).toBe(true);
    buttons[1].click();
    await harness.fixture.whenStable();
    const next = http.expectOne((r) => r.url === '/api/products' && r.params.get('page') === '2');
    expect(next.request.params.get('minPrice')).toBe('100');
    expect(next.request.params.get('inStock')).toBe('false');
    next.flush({ items: [], page: 2, pageSize: 12, totalCount: 24 });
  });

  it('rejects a reversed price range and retries after a request error', async () => {
    const harness = await open('/products');
    http.expectOne((r) => r.url === '/api/products').flush(null, { status: 503, statusText: 'Unavailable' });
    harness.detectChanges();
    const root = harness.routeNativeElement!;
    fill(root, 'min-price', '1000');
    fill(root, 'max-price', '500');
    root.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    harness.detectChanges();
    expect(root.querySelector('[role=alert]')?.textContent).toContain('Giá tối đa');
    http.expectNone((r) => r.url === '/api/products');

    root.querySelector<HTMLButtonElement>('.notice button')!.click();
    http.expectOne((r) => r.url === '/api/products').flush({ items: [], page: 1, pageSize: 12, totalCount: 0 });
    harness.detectChanges();
    expect(root.textContent).toContain('Không tìm thấy sản phẩm phù hợp');
  });
});
