import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize, of, tap } from 'rxjs';
import { loadState } from '../../shared/load-state';
import { AdminApi, adminError } from './admin-api';

@Component({
  selector: 'app-admin-category-editor',
  imports: [ReactiveFormsModule, RouterLink],
  styleUrl: './admin.scss',
  template: `
    <div class="management-heading"><div><a class="back-link" routerLink="/admin/categories">← Danh sách danh mục</a>
      <h1>{{ id === null ? 'Thêm danh mục' : 'Chỉnh sửa danh mục' }}</h1></div></div>
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    @if (detail().kind === 'loading') { <p role="status">Đang tải danh mục…</p> }
    @if (detail().kind === 'error') { <p class="error" role="alert">Không tải được danh mục.</p> }
    @if (detail().kind === 'ready') {
      <form class="panel fields editor-panel" [formGroup]="form" (ngSubmit)="save()" novalidate>
        <label for="category-name">Tên danh mục</label>
        <input id="category-name" formControlName="name" maxlength="150" />
        <label for="category-description">Mô tả</label>
        <textarea id="category-description" formControlName="description" rows="4" maxlength="2000"></textarea>
        @if (form.touched && form.invalid) { <p class="error">Nhập tên và kiểm tra độ dài nội dung.</p> }
        <div class="actions">
          <button class="button button-primary" type="submit" [disabled]="busy()">Lưu danh mục</button>
          <a class="button button-outline" routerLink="/admin/categories">Quay lại</a>
        </div>
      </form>
    }
  `,
})
export class AdminCategoryEditorPage {
  private readonly api = inject(AdminApi);
  private readonly destroy = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder).nonNullable;
  protected readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id');
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
    description: ['', Validators.maxLength(2000)],
  });
  protected readonly detail = toSignal(loadState(this.id === null ? of(null) : this.api.category(Number(this.id)).pipe(
    tap(category => this.form.reset({ name: category.name, description: category.description ?? '' })),
  )), { initialValue: { kind: 'loading' } as const });

  protected save(): void {
    if (this.busy()) return;
    this.form.controls.name.setValue(this.form.controls.name.value.trim());
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.busy.set(true);
    this.error.set('');
    this.api.saveCategory(this.id === null ? null : Number(this.id), this.form.getRawValue())
      .pipe(takeUntilDestroyed(this.destroy), finalize(() => this.busy.set(false))).subscribe({
        next: () => void this.router.navigate(['/admin/categories']),
        error: (error: unknown) => this.error.set(adminError(error)),
      });
  }
}
