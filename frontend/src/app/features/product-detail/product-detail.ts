import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, map, Observable, of, startWith, Subject, switchMap } from 'rxjs';
import { Catalog, CatalogProduct } from '../../core/services/catalog';
import { CartService, cartErrorMessage } from '../../core/stores/cart';
import { formatVnd } from '../../shared/format-vnd';

type ProductState =
  | { status: 'loading' | 'missing' | 'error' }
  | { status: 'ready'; product: CatalogProduct };

@Component({
  selector: 'app-product-detail',
  imports: [RouterLink],
  templateUrl: './product-detail.html',
  styleUrl: './product-detail.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductDetailComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly catalog = inject(Catalog);
  protected readonly cart = inject(CartService);
  private readonly retry$ = new Subject<void>();
  private readonly chosenImage = signal<string | null>(null);
  private readonly failedImages = signal<ReadonlySet<string>>(new Set());
  protected readonly draftQuantity = signal('1');
  protected readonly cartError = signal('');
  protected readonly added = signal(false);
  protected readonly formatVnd = formatVnd;

  protected readonly state = toSignal(this.route.paramMap.pipe(
    map((params) => params.get('id')),
    distinctUntilChanged(),
    switchMap((rawId) => this.retry$.pipe(
      startWith(undefined),
      switchMap(() => this.loadProduct(rawId)),
    )),
  ), { initialValue: { status: 'loading' } as ProductState });

  protected readonly product = computed(() => {
    const state = this.state();
    return state.status === 'ready' ? state.product : null;
  });
  protected readonly stock = computed(() => this.product()?.stockQuantity ?? 0);
  protected readonly quantity = computed(() => {
    const value = Number(this.draftQuantity());
    return Number.isSafeInteger(value) && value >= 1 && value <= this.stock() ? value : null;
  });
  protected readonly salePrice = computed(() => {
    const product = this.product();
    return product ? (product.discountPrice ?? product.price) : 0;
  });
  protected readonly subtotal = computed(() => {
    const quantity = this.quantity();
    return quantity === null ? null : quantity * this.salePrice();
  });
  protected readonly imageUrls = computed(() => {
    const product = this.product();
    if (!product) return [];
    const ordered = [...product.images].sort((a, b) => a.displayOrder - b.displayOrder || a.id - b.id);
    return [...new Set([product.imageUrl, ...ordered.map((image) => image.imageUrl)].map((url) => url.trim()))]
      .filter((url) => url && !this.failedImages().has(url));
  });
  protected readonly currentImage = computed(() => {
    const urls = this.imageUrls();
    const selected = this.chosenImage();
    return selected && urls.includes(selected) ? selected : urls[0];
  });

  protected selectImage(url: string): void { this.chosenImage.set(url); }
  protected omitImage(url: string): void { this.failedImages.update((urls) => new Set([...urls, url])); }
  protected retry(): void { this.retry$.next(); }

  protected addToCart(): void {
    const product = this.product();
    const quantity = this.quantity();
    if (!product || quantity === null || this.cart.busy()) return;

    this.cartError.set('');
    this.added.set(false);
    this.cart.add(product, quantity).subscribe({
      next: () => { if (this.product()?.id === product.id) this.added.set(true); },
      error: (error: unknown) => {
        if (this.product()?.id === product.id) this.cartError.set(cartErrorMessage(error));
      },
    });
  }

  protected adjustQuantity(delta = 0): void {
    const stock = this.stock();
    if (stock < 1) return;
    const parsed = Number(this.draftQuantity());
    const value = Number.isFinite(parsed) ? Math.trunc(parsed) : 1;
    this.draftQuantity.set(String(Math.max(1, Math.min(stock, value + delta))));
  }

  private loadProduct(rawId: string | null): Observable<ProductState> {
    this.draftQuantity.set('1');
    this.cartError.set('');
    this.added.set(false);
    this.chosenImage.set(null);
    this.failedImages.set(new Set());
    const id = Number(rawId);
    if (!rawId || !/^\d+$/.test(rawId) || !Number.isInteger(id) || id < 1 || id > 2_147_483_647) {
      return of({ status: 'missing' });
    }

    return this.catalog.getProduct(id).pipe(
      map((product): ProductState => ({ status: 'ready', product })),
      startWith<ProductState>({ status: 'loading' }),
      catchError((error: unknown) => of<ProductState>({
        status: error instanceof HttpErrorResponse && error.status === 404 ? 'missing' : 'error',
      })),
    );
  }
}
