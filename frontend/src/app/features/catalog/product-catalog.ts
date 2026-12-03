import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, ValidatorFn } from '@angular/forms';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import {
  catchError, debounceTime, distinctUntilChanged, filter, map, Observable, of,
  shareReplay, startWith, Subject, switchMap,
} from 'rxjs';
import { Catalog, ProductQuery, ProductSort } from '../../core/services/catalog';
import { Pagination } from '../../shared/components/pagination/pagination';
import { ProductCard } from '../../shared/components/product-card/product-card';

const DEFAULT_QUERY: ProductQuery = { page: 1, pageSize: 12, sort: 'newest' };
const SEARCH_DELAY_MS = 350;
type StockFilter = 'all' | 'in' | 'out';
type Result<T> = { status: 'loading' | 'error' } | { status: 'ready'; data: T };

function requestState<T>(request: Observable<T>): Observable<Result<T>> {
  return request.pipe(
    map((data): Result<T> => ({ status: 'ready', data })),
    startWith<Result<T>>({ status: 'loading' }),
    catchError(() => of<Result<T>>({ status: 'error' })),
  );
}

function parseInteger(value: string | null, min: number, max = Number.MAX_SAFE_INTEGER) {
  if (value === null || !/^\d+$/.test(value)) return undefined;
  const number = Number(value);
  return Number.isSafeInteger(number) && number >= min && number <= max ? number : undefined;
}

function readSort(value: string | null): ProductSort {
  return value === 'priceAsc' || value === 'priceDesc' ? value : 'newest';
}

function readQuery(params: ParamMap): ProductQuery {
  const minPrice = parseInteger(params.get('minPrice'), 0);
  const maxPrice = parseInteger(params.get('maxPrice'), 0);
  const reversed = minPrice !== undefined && maxPrice !== undefined && minPrice > maxPrice;
  const inStock = params.get('inStock');
  return {
    ...DEFAULT_QUERY,
    page: parseInteger(params.get('page'), 1, 1_000_000) ?? 1,
    sort: readSort(params.get('sort')),
    searchTerm: params.get('searchTerm')?.trim().slice(0, 100) || undefined,
    categoryId: parseInteger(params.get('categoryId'), 1, 2_147_483_647),
    minPrice: reversed ? undefined : minPrice,
    maxPrice: reversed ? undefined : maxPrice,
    inStock: inStock === 'true' ? true : inStock === 'false' ? false : undefined,
  };
}

function equalQueries(left: ProductQuery, right: ProductQuery): boolean {
  return left.page === right.page && left.pageSize === right.pageSize &&
    left.sort === right.sort && left.searchTerm === right.searchTerm &&
    left.categoryId === right.categoryId && left.minPrice === right.minPrice &&
    left.maxPrice === right.maxPrice && left.inStock === right.inStock;
}

const priceRange: ValidatorFn = (form) => {
  const min: number | null = form.get('minPrice')?.value ?? null;
  const max: number | null = form.get('maxPrice')?.value ?? null;
  if ([min, max].some((value) => value !== null && (!Number.isSafeInteger(value) || value < 0))) {
    return { invalidPrice: true };
  }
  return min !== null && max !== null && min > max ? { reversedPrice: true } : null;
};

@Component({
  selector: 'app-product-catalog',
  imports: [ReactiveFormsModule, ProductCard, Pagination],
  templateUrl: './product-catalog.html',
  styleUrl: './product-catalog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductCatalogComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly catalog = inject(Catalog);
  private readonly retryProducts$ = new Subject<void>();
  private readonly retryCategories$ = new Subject<void>();
  private readonly query$ = this.route.queryParamMap.pipe(
    map(readQuery),
    distinctUntilChanged(equalQueries),
    shareReplay({ bufferSize: 1, refCount: true }),
  );

  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly filters = new FormGroup({
    categoryId: new FormControl<number | null>(null),
    minPrice: new FormControl<number | null>(null),
    maxPrice: new FormControl<number | null>(null),
    stock: new FormControl<StockFilter>('all', { nonNullable: true }),
  }, { validators: priceRange });
  protected readonly query = toSignal(this.query$, {
    initialValue: readQuery(this.route.snapshot.queryParamMap),
  });
  protected readonly products = toSignal(this.query$.pipe(
    switchMap((query) => this.retryProducts$.pipe(
      startWith(undefined),
      switchMap(() => requestState(this.catalog.getProducts(query))),
    )),
  ), { initialValue: { status: 'loading' } as const });
  protected readonly categories = toSignal(this.retryCategories$.pipe(
    startWith(undefined),
    switchMap(() => requestState(this.catalog.getCategories())),
  ), { initialValue: { status: 'loading' } as const });
  protected readonly pageCount = computed(() => {
    const state = this.products();
    return state.status === 'ready' ? Math.ceil(state.data.totalCount / state.data.pageSize) : 0;
  });

  constructor() {
    this.query$.pipe(
      map((query) => query.searchTerm ?? ''),
      distinctUntilChanged(),
      takeUntilDestroyed(),
    ).subscribe((term) => this.search.setValue(term, { emitEvent: false }));

    this.query$.pipe(
      distinctUntilChanged((left, right) => left.categoryId === right.categoryId &&
        left.minPrice === right.minPrice && left.maxPrice === right.maxPrice &&
        left.inStock === right.inStock),
      takeUntilDestroyed(),
    ).subscribe((query) => this.filters.reset({
      categoryId: query.categoryId ?? null,
      minPrice: query.minPrice ?? null,
      maxPrice: query.maxPrice ?? null,
      stock: query.inStock === undefined ? 'all' : query.inStock ? 'in' : 'out',
    }, { emitEvent: false }));

    this.query$.pipe(
      switchMap((query) => this.search.valueChanges.pipe(
        map((value) => value.trim().slice(0, 100) || undefined),
        debounceTime(SEARCH_DELAY_MS),
        distinctUntilChanged(),
        filter((term) => term !== query.searchTerm),
      )),
      takeUntilDestroyed(),
    ).subscribe((searchTerm) => this.navigate({ ...this.query(), searchTerm, page: 1 }, true));
  }

  protected applyFilters(): void {
    this.filters.markAllAsTouched();
    if (this.filters.invalid) return;

    const { categoryId, minPrice, maxPrice, stock } = this.filters.getRawValue();
    this.navigate({
      ...this.query(),
      searchTerm: this.typedTerm(),
      categoryId: categoryId ?? undefined,
      minPrice: minPrice ?? undefined,
      maxPrice: maxPrice ?? undefined,
      inStock: stock === 'all' ? undefined : stock === 'in',
      page: 1,
    });
  }

  protected reset(): void {
    this.search.setValue('');
    this.filters.reset();
    this.navigate(DEFAULT_QUERY);
  }

  protected changeSort(value: string): void {
    this.navigate({ ...this.query(), sort: readSort(value), searchTerm: this.typedTerm(), page: 1 });
  }

  protected changePage(page: number): void {
    const searchTerm = this.typedTerm();
    this.navigate({ ...this.query(), searchTerm, page: searchTerm === this.query().searchTerm ? page : 1 });
  }

  protected retryProducts(): void { this.retryProducts$.next(); }
  protected retryCategories(): void { this.retryCategories$.next(); }

  private typedTerm(): string | undefined {
    return this.search.value.trim().slice(0, 100) || undefined;
  }

  private navigate(query: ProductQuery, replaceUrl = false): void {
    if (equalQueries(query, this.query())) return;

    void this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl,
      queryParams: {
        page: query.page > 1 ? query.page : null,
        sort: query.sort !== 'newest' ? query.sort : null,
        searchTerm: query.searchTerm,
        categoryId: query.categoryId,
        minPrice: query.minPrice,
        maxPrice: query.maxPrice,
        inStock: query.inStock,
      },
    });
  }
}
