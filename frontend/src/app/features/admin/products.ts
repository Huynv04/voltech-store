import { AdminFilterInput, FilterOption } from './filter-input';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { LucideAngularModule, Pencil, Trash2 } from 'lucide-angular';
import { BehaviorSubject, finalize, Observable, switchMap } from 'rxjs';
import { formatVnd } from '../../shared/format-vnd';
import { loadState } from '../../shared/load-state';
import { AdminApi, adminError, AdminProduct } from './admin-api';

@Component({
  selector: 'app-admin-products',
  imports: [AdminFilterInput, RouterLink, LucideAngularModule],
  templateUrl: './products.html',
  styleUrl: './admin.scss',
})
export class AdminProductsPage {
  private readonly api = inject(AdminApi);
  private readonly destroy = inject(DestroyRef);
  private readonly query = new BehaviorSubject({ page: 1, term: '', category: '', stock: '' });
  protected readonly products = toSignal(this.query.pipe(switchMap(({ page, term, category, stock }) =>
    loadState(this.api.products(page, term, category, stock)))), { initialValue: { kind: 'loading' } as const });
  protected readonly categories = toSignal(loadState(this.api.categories()), { initialValue: { kind: 'loading' } as const });
  protected readonly category = signal('');
  protected readonly stock = signal('');
  protected readonly categoryOptions = computed<FilterOption[]>(() => {
    const state = this.categories();
    return [
      { value: '', label: 'Tất cả danh mục' },
      ...(state.kind === 'ready' ? state.value.map(item => ({ value: String(item.id), label: item.name })) : []),
    ];
  });
  protected readonly stockOptions: FilterOption[] = [
    { value: '', label: 'Mọi mức tồn kho' },
    { value: 'available', label: 'Còn hàng' },
    { value: 'low', label: 'Sắp hết (1–5)' },
    { value: 'out', label: 'Hết hàng' },
  ];
  protected readonly removing = signal<number | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly formatVnd = formatVnd;
  protected readonly editIcon = Pencil;
  protected readonly deleteIcon = Trash2;

  protected filter(term: string, category: string, stock: string): void {
    this.removing.set(null);
    this.category.set(category);
    this.stock.set(stock);
    this.query.next({ page: 1, term: term.trim(), category, stock });
  }

  protected page(page: number): void {
    this.removing.set(null);
    this.query.next({ ...this.query.value, page });
  }

  protected categoryName(id: number): string {
    const categories = this.categories();
    return categories.kind === 'ready' ? categories.value.find(category => category.id === id)?.name ?? '—' : '—';
  }

  protected toggle(product: AdminProduct): void {
    this.mutate(this.api.setProductVisibility(product.id, !product.isActive));
  }

  protected remove(product: AdminProduct): void {
    const view = this.products();
    const page = this.query.value.page;
    this.mutate(this.api.deleteProduct(product.id), view.kind === 'ready' && view.value.items.length === 1 ? Math.max(1, page - 1) : page);
  }

  private mutate(request: Observable<void>, page = this.query.value.page): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    request.pipe(takeUntilDestroyed(this.destroy), finalize(() => this.busy.set(false))).subscribe({
      next: () => this.page(page),
      error: (error: unknown) => this.error.set(adminError(error)),
    });
  }
}
