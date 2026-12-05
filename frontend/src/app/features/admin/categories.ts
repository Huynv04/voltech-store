import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { LucideAngularModule, Folder, Pencil, Trash2 } from 'lucide-angular';
import { finalize, startWith, Subject, switchMap } from 'rxjs';
import { AdminApi, adminError } from './admin-api';
import { loadState } from '../../shared/load-state';

@Component({
  selector: 'app-admin-categories',
  imports: [RouterLink, LucideAngularModule],
  styleUrl: './admin.scss',
  templateUrl: './categories.html',
})
export class AdminCategoriesPage {
  private readonly api = inject(AdminApi);
  private readonly destroy = inject(DestroyRef);
  protected readonly refresh = new Subject<void>();
  protected readonly removeId = signal<number | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly categoryIcon = Folder;
  protected readonly editIcon = Pencil;
  protected readonly deleteIcon = Trash2;
  protected readonly state = toSignal(this.refresh.pipe(startWith(undefined),
    switchMap(() => loadState(this.api.categories()))), { initialValue: { kind: 'loading' } as const });

  protected remove(id: number): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.api.deleteCategory(id).pipe(takeUntilDestroyed(this.destroy), finalize(() => this.busy.set(false))).subscribe({
      next: () => { this.removeId.set(null); this.refresh.next(); },
      error: (error: unknown) => this.error.set(adminError(error)),
    });
  }
}
