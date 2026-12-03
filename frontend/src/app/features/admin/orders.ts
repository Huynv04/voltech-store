import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { BehaviorSubject, distinctUntilChanged, finalize, map, merge, Observable, of, startWith, Subject, switchMap, tap } from 'rxjs';
import { Order, orderLabels, paymentLabels } from '../../core/services/orders';
import { formatVnd } from '../../shared/format-vnd';
import { AdminApi, adminError } from './admin-api';
import { AdminLive } from './admin-live';
import { loadState } from '../../shared/load-state';

@Component({
  selector: 'app-admin-orders',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './orders.html',
  styleUrl: './admin.scss',
})
export class AdminOrdersPage {
  private readonly api = inject(AdminApi);
  private readonly live = inject(AdminLive);
  private readonly route = inject(ActivatedRoute);
  private readonly query = new BehaviorSubject({ page: 1, status: '' });
  private readonly detailRefresh = new Subject<void>();
  protected readonly shipper = new FormControl<number | null>(null);
  protected readonly states = Object.keys(orderLabels) as Order['orderStatus'][];
  protected readonly orderLabels = orderLabels;
  protected readonly paymentLabels = paymentLabels;
  protected readonly formatVnd = formatVnd;
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly confirmCancel = signal<number | null>(null);
  protected readonly preview = signal<string | null>(null);
  protected readonly previewFailed = signal(false);
  protected readonly loadingProof = signal(false);
  protected readonly list = toSignal(merge(this.query, this.live.events.pipe(map(() => this.query.value))).pipe(
    switchMap(({ page, status }) => loadState(this.api.orders(page, status))),
  ), { initialValue: { kind: 'loading' } as const });
  protected readonly shipperOptions = toSignal(loadState(this.api.shippers()), { initialValue: { kind: 'loading' } as const });
  protected readonly detail = toSignal(this.route.queryParamMap.pipe(
    map(params => Number(params.get('id'))),
    distinctUntilChanged(),
    tap(() => {
      this.preview.set(null); this.previewFailed.set(false); this.confirmCancel.set(null); this.error.set('');
    }),
    switchMap((id) => Number.isInteger(id) && id > 0 && id <= 2147483647
      ? this.detailRefresh.pipe(startWith(undefined), switchMap(() => loadState(this.api.order(id).pipe(
        tap((value) => this.shipper.setValue(value.shipperId)),
      ))))
      : of({ kind: 'none' } as const)),
  ), { initialValue: { kind: 'none' } as const });

  protected filter(status: string): void { this.query.next({ page: 1, status }); }
  protected page(page: number): void { this.query.next({ ...this.query.value, page }); }
  protected reloadDetail(): void { this.detailRefresh.next(); }
  protected transition(order: Order, action: 'confirm' | 'cancel' | 'complete'): void {
    this.run(this.api.advance(order.id, action));
  }
  protected assign(id: number): void {
    if (this.shipper.value !== null) this.run(this.api.assign(id, this.shipper.value));
  }

  protected openProof(orderId: number, proofId: number): void {
    if (this.loadingProof()) return;
    this.loadingProof.set(true);
    this.error.set('');
    this.previewFailed.set(false);
    this.preview.set(null);
    this.api.proof(orderId, proofId).pipe(finalize(() => this.loadingProof.set(false))).subscribe({
      next: ({ url }) => {
        if (Number(this.route.snapshot.queryParamMap.get('id')) === orderId) this.preview.set(url);
      },
      error: (error: unknown) => this.error.set(adminError(error)),
    });
  }

  private run(request: Observable<unknown>): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.confirmCancel.set(null);
    request.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => { this.page(this.query.value.page); this.reloadDetail(); },
      error: (error: unknown) => { this.error.set(adminError(error)); this.reloadDetail(); },
    });
  }
}
