import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { finalize, startWith, Subject, switchMap } from 'rxjs';
import { Category } from '../../core/services/catalog';
import { AdminApi, adminError } from './admin-api';
import { loadState } from '../../shared/load-state';

@Component({
  selector: 'app-admin-categories',
  imports: [ReactiveFormsModule],
  styleUrl: './admin.scss',
  template: `
    <div class="toolbar"><h1>Danh mục</h1><button class="button button-outline" (click)="edit()">Thêm danh mục</button></div>
    @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
    <div class="split">
      <section class="panel table-scroll">
        @let view = state();
        @if (view.kind === 'loading') { <p role="status">Đang tải danh mục…</p> }
        @if (view.kind === 'error') { <button class="button button-outline" (click)="refresh.next()">Tải lại danh mục</button> }
        @if (view.kind === 'ready') {
          <table>
            <thead><tr><th>Tên danh mục</th><th>Thao tác</th></tr></thead>
            <tbody>
              @for (category of view.value; track category.id) {
                <tr><td><strong>{{ category.name }}</strong><p class="muted">{{ category.description }}</p></td>
                  <td><div class="actions">
                    <button class="text-action" [disabled]="busy()" (click)="edit(category)">Sửa</button>
                    @if (removeId() === category.id) {
                      <button class="text-action danger" [disabled]="busy()" (click)="remove(category)">Xác nhận xóa</button>
                      <button class="text-action" (click)="removeId.set(null)">Giữ lại</button>
                    } @else {
                      <button class="text-action danger" [disabled]="busy()" (click)="removeId.set(category.id)">Xóa</button>
                    }
                  </div></td></tr>
              } @empty { <tr><td colspan="2">Chưa có danh mục.</td></tr> }
            </tbody>
          </table>
        }
      </section>
      <form class="panel fields" [formGroup]="form" (ngSubmit)="save()" novalidate>
        <h2>{{ editId() === null ? 'Danh mục mới' : 'Sửa danh mục' }}</h2>
        <label for="category-name">Tên danh mục</label>
        <input id="category-name" formControlName="name" maxlength="150" />
        <label for="category-description">Mô tả</label>
        <textarea id="category-description" formControlName="description" rows="3" maxlength="2000"></textarea>
        @if (form.touched && form.invalid) { <p class="error">Nhập tên và kiểm tra độ dài nội dung.</p> }
        <button class="button button-primary" type="submit" [disabled]="busy()">Lưu danh mục</button>
      </form>
    </div>
  `,
})
export class AdminCategoriesPage {
  private readonly api = inject(AdminApi);
  private readonly fb = inject(FormBuilder).nonNullable;
  protected readonly refresh = new Subject<void>();
  protected readonly editId = signal<number | null>(null);
  protected readonly removeId = signal<number | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
    description: ['', Validators.maxLength(2000)],
  });
  protected readonly state = toSignal(this.refresh.pipe(startWith(undefined),
    switchMap(() => loadState(this.api.categories()))), { initialValue: { kind: 'loading' } as const });

  protected edit(category?: Category): void {
    if (this.busy()) return;
    this.editId.set(category?.id ?? null);
    this.removeId.set(null);
    this.error.set('');
    this.form.reset({ name: category?.name ?? '', description: category?.description ?? '' });
  }

  protected save(): void {
    if (this.busy()) return;
    this.form.controls.name.setValue(this.form.controls.name.value.trim());
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.busy.set(true);
    this.error.set('');
    this.api.saveCategory(this.editId(), this.form.getRawValue()).pipe(finalize(() => this.busy.set(false)))
      .subscribe({ next: () => { this.refresh.next(); this.form.reset(); this.editId.set(null); },
        error: (error: unknown) => this.error.set(adminError(error)) });
  }

  protected remove(category: Category): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.api.deleteCategory(category.id).pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => {
        if (this.editId() === category.id) { this.editId.set(null); this.form.reset(); }
        this.removeId.set(null);
        this.refresh.next();
      },
      error: (error: unknown) => this.error.set(adminError(error)),
    });
  }
}
