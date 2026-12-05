import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, map, Observable, of, startWith, switchMap } from 'rxjs';
import { Catalog } from '../../core/services/catalog';
import { ProductCard } from '../../shared/components/product-card/product-card';

type LoadState<T> =
  | { status: 'loading' | 'error' }
  | { status: 'ready'; data: T };

function load<T>(source: Observable<T>): Observable<LoadState<T>> {
  return source.pipe(
    map((data): LoadState<T> => ({ status: 'ready', data })),
    startWith<LoadState<T>>({ status: 'loading' }),
    catchError(() => of<LoadState<T>>({ status: 'error' })),
  );
}

@Component({
  selector: 'app-home-page',
  imports: [ProductCard, RouterLink],
  templateUrl: './home-page.html',
  styleUrl: './home-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HomePage {
  private readonly catalog = inject(Catalog);
  private readonly categoryAttempt = signal(0);
  private readonly productRequest = signal<{ categoryId: number | null }>({ categoryId: null });
  protected readonly selectedCategory = computed(() => this.productRequest().categoryId);

  protected readonly categories = toSignal(
    toObservable(this.categoryAttempt).pipe(
      switchMap(() => load(this.catalog.getCategories())),
    ),
    { initialValue: { status: 'loading' } as const },
  );

  protected readonly products = toSignal(
    toObservable(this.productRequest).pipe(
      switchMap(({ categoryId }) => load(this.catalog.getNewestProducts(8, categoryId))),
    ),
    { initialValue: { status: 'loading' } as const },
  );

  protected selectCategory(categoryId: number | null): void {
    if (categoryId === this.selectedCategory()) return;
    this.productRequest.set({ categoryId });
  }

  protected categoryImagePosition(slug: string): string {
    if (slug.startsWith('laptop') || slug.includes('may-tinh')) return '0%';
    if (slug.includes('tai-nghe') || slug.includes('am-thanh')) return '50%';
    return '100%';
  }

  protected scrollCategories(track: HTMLElement, direction: number): void {
    track.scrollBy({ left: direction * track.clientWidth * 0.75 });
  }

  protected retryCategories(): void {
    this.categoryAttempt.update((attempt) => attempt + 1);
  }

  protected retryProducts(): void {
    this.productRequest.set({ categoryId: this.selectedCategory() });
  }
}
