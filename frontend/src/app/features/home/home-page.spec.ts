import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { HomePage } from './home-page';

describe('HomePage', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [HomePage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('loads categories and cancels an obsolete product request when the category changes', async () => {
    const fixture = TestBed.createComponent(HomePage);
    const http = TestBed.inject(HttpTestingController);
    const root: HTMLElement = fixture.nativeElement;
    fixture.detectChanges();
    await fixture.whenStable();

    http.expectOne('/api/categories').flush([{ id: 7, name: 'Laptop', slug: 'laptop', description: null }]);
    const allProducts = http.expectOne((r) => r.url === '/api/products' && !r.params.has('categoryId'));
    expect(allProducts.request.params.get('sort')).toBe('newest');
    fixture.detectChanges();

    root.querySelector<HTMLButtonElement>('.category-button')!.click();
    await fixture.whenStable();
    expect(allProducts.cancelled).toBe(true);
    http.expectOne((r) => r.url === '/api/products' && r.params.get('categoryId') === '7').flush({
      items: [{
        id: 1, categoryId: 7, name: 'Laptop mẫu', price: 2000000, discountPrice: 1600000,
        stockQuantity: 2, imageUrl: '', images: [],
      }],
      page: 1, pageSize: 8, totalCount: 1,
    });
    fixture.detectChanges();
    expect(root.querySelector('app-product-card h3')?.textContent).toContain('Laptop mẫu');
    expect(root.querySelector('app-product-card s')).not.toBeNull();
    expect(root.querySelector('.category-button')?.getAttribute('aria-pressed')).toBe('true');
  });
});
