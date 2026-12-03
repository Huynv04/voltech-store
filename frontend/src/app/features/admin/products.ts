import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { BehaviorSubject, finalize, Observable, switchMap } from 'rxjs';
import { formatVnd } from '../../shared/format-vnd';
import { AdminApi, adminError, AdminProduct } from './admin-api';
import { loadState } from '../../shared/load-state';

@Component({
  selector: 'app-admin-products',
  imports: [ReactiveFormsModule],
  templateUrl: './products.html',
  styleUrl: './admin.scss',
})
export class AdminProductsPage {
  private readonly api = inject(AdminApi);
  private readonly fb = inject(FormBuilder).nonNullable;
  private readonly query = new BehaviorSubject({ page: 1, term: '' });
  protected readonly products = toSignal(this.query.pipe(switchMap(({ page, term }) =>
    loadState(this.api.products(page, term)))), { initialValue: { kind: 'loading' } as const });
  protected readonly categories = toSignal(loadState(this.api.categories()), { initialValue: { kind: 'loading' } as const });
  protected readonly selected = signal<AdminProduct | null>(null);
  protected readonly removing = signal<number | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly success = signal('');
  protected readonly formatVnd = formatVnd;
  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    sku: ['', [Validators.required, Validators.maxLength(64), Validators.pattern(/^[A-Z0-9-]+$/)]],
    categoryId: new FormControl<number | null>(null, [Validators.required, Validators.min(1)]),
    price: new FormControl<number | null>(null, [Validators.required, Validators.min(1000)]),
    discountPrice: new FormControl<number | null>(null, Validators.min(0.01)),
    stockQuantity: new FormControl<number | null>(0, [Validators.required, Validators.min(0), Validators.max(2147483647)]),
    description: [''],
    isActive: [true],
  });

  protected search(term: string): void { this.query.next({ page: 1, term: term.trim().slice(0, 100) }); }
  protected page(page: number): void { this.query.next({ ...this.query.value, page }); }

  protected edit(product: AdminProduct | null): void {
    if (this.busy()) return;
    this.selected.set(product);
    this.removing.set(null);
    this.error.set('');
    this.success.set('');
    this.form.reset({
      name: product?.name ?? '', sku: product?.sku ?? '', categoryId: product?.categoryId ?? null,
      price: product?.price ?? null, discountPrice: product?.discountPrice ?? null,
      stockQuantity: product?.stockQuantity ?? 0, description: product?.description ?? '', isActive: product?.isActive ?? true,
    });
  }

  protected save(): void {
    const { categoryId, price, stockQuantity, discountPrice, ...rest } = this.form.getRawValue();
    this.form.markAllAsTouched();
    if (this.form.invalid || !rest.name.trim() || categoryId === null || price === null ||
        stockQuantity === null || !Number.isInteger(stockQuantity) ||
        (discountPrice !== null && discountPrice >= price)) {
      this.error.set('Kiểm tra tên, danh mục, SKU viết hoa, giá giảm và tồn kho nguyên không âm.');
      return;
    }
    this.mutate(this.api.saveProduct(this.selected()?.id ?? null, {
      ...rest, name: rest.name.trim(), categoryId, price, stockQuantity, discountPrice,
    }), (product) => this.selected.set(product));
  }

  protected remove(product: AdminProduct): void {
    this.mutate(this.api.deleteProduct(product.id), () => {
      this.removing.set(null);
      if (this.selected()?.id === product.id) { this.selected.set(null); this.form.reset(); }
    });
  }

  protected upload(input: HTMLInputElement): void {
    const product = this.selected();
    const file = input.files?.[0];
    if (!product || !file) return;
    if (!/\.(jpe?g|png|webp)$/i.test(file.name) || file.size > 5 * 1024 * 1024 || file.size === 0) {
      this.error.set('Chọn ảnh JPEG, PNG hoặc WebP tối đa 5 MB.');
      return;
    }
    this.mutate(this.api.uploadImage(product.id, file), (updated) => {
      this.selected.set(updated);
      input.value = '';
    });
  }

  protected removeImage(product: AdminProduct, imageId: number): void {
    this.mutate(this.api.deleteImage(product.id, imageId).pipe(
      switchMap(() => this.api.product(product.id)),
    ), (updated) => this.selected.set(updated));
  }

  private mutate<T>(request: Observable<T>, apply: (result: T) => void): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.success.set('');
    request.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: (result) => { apply(result); this.success.set('Đã cập nhật sản phẩm.'); this.page(this.query.value.page); },
      error: (error: unknown) => this.error.set(adminError(error)),
    });
  }
}
