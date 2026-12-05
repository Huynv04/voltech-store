import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize, Observable, of, switchMap, tap } from 'rxjs';
import { AdminApi, adminError, AdminProduct } from './admin-api';
import { loadState } from '../../shared/load-state';

@Component({
  selector: 'app-admin-product-editor',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './product-editor.html',
  styleUrl: './admin.scss',
})
export class AdminProductEditorPage {
  private readonly api = inject(AdminApi);
  private readonly destroy = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder).nonNullable;
  protected readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id');
  protected readonly categories = toSignal(loadState(this.api.categories()), { initialValue: { kind: 'loading' } as const });
  protected readonly selected = signal<AdminProduct | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly success = signal('');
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

  protected readonly detail = toSignal(loadState(this.id === null ? of(null) : this.api.product(Number(this.id)).pipe(
    tap(product => {
      this.selected.set(product);
      this.form.reset(product);
    }),
  )), { initialValue: { kind: 'loading' } as const });
  protected save(): void {
    const { categoryId, price, stockQuantity, discountPrice, ...rest } = this.form.getRawValue();
    this.form.markAllAsTouched();
    if (this.form.invalid || !rest.name.trim() || categoryId === null || price === null ||
        stockQuantity === null || !Number.isInteger(stockQuantity) ||
        (discountPrice !== null && discountPrice >= price)) {
      this.error.set('Kiểm tra tên, danh mục, SKU viết hoa, giá giảm và tồn kho nguyên không âm.');
      return;
    }
    this.mutate(this.api.saveProduct(this.id === null ? null : Number(this.id), {
      ...rest, name: rest.name.trim(), categoryId, price, stockQuantity, discountPrice,
    }), (product) => { if (this.id === null) void this.router.navigate(['/admin/products', product.id, 'edit']); else this.selected.set(product); });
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
    request.pipe(takeUntilDestroyed(this.destroy), finalize(() => this.busy.set(false))).subscribe({
      next: (result) => { apply(result); this.success.set('Đã cập nhật sản phẩm.'); },
      error: (error: unknown) => this.error.set(adminError(error)),
    });
  }
}

