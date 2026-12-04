import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { BehaviorSubject, catchError, finalize, map, Observable, of, startWith, switchMap, tap } from 'rxjs';
import { Order, OrderPage, Orders, openSandboxPayment, orderError, orderLabels, paymentLabels } from '../../core/services/orders';
import { formatVnd } from '../../shared/format-vnd';
import { DeliveryProofGalleryComponent } from '../../shared/delivery-proof-gallery';

type State = { kind: 'loading' | 'error' } | { kind: 'ready'; page: OrderPage };
const date = new Intl.DateTimeFormat('vi-VN', { dateStyle: 'medium', timeStyle: 'short' });

@Component({
  selector: 'app-order-history',
  imports: [RouterLink, DeliveryProofGalleryComponent],
  templateUrl: './order-history.html',
  styleUrl: './orders.scss',
})
export class OrderHistoryComponent {
  private readonly orders = inject(Orders);
  private readonly destroy = inject(DestroyRef);
  private readonly page = new BehaviorSubject(1);
  protected readonly notice = inject(ActivatedRoute).snapshot.queryParamMap.get('notice');
  protected readonly busy = signal<number | null>(null);
  protected readonly confirming = signal<number | null>(null);
  protected readonly openProofOrder = signal<number | null>(null);
  protected readonly error = signal('');
  protected readonly formatVnd = formatVnd;
  protected readonly orderLabels = orderLabels;
  protected readonly paymentLabels = paymentLabels;
  protected readonly state = toSignal(this.page.pipe(
    switchMap((page) => this.orders.list(page).pipe(
      map((result): State => ({ kind: 'ready', page: result })),
      startWith<State>({ kind: 'loading' }),
      catchError(() => of<State>({ kind: 'error' })),
    )),
  ), { initialValue: { kind: 'loading' } as State });

  protected load(page = this.page.value): void { this.page.next(page); }
  protected formatDate(value: string): string { return date.format(new Date(value)); }
  protected canCancel(order: Order): boolean { return order.orderStatus === 'Pending' && order.paymentStatus !== 'Paid'; }
  protected canPay(order: Order): boolean {
    return order.paymentMethod === 'VNPay' && this.canCancel(order) &&
      order.expiresAt !== null && Date.parse(order.expiresAt) > Date.now();
  }

  protected run(order: Order, action: 'cancel' | 'complete' | 'pay'): void {
    if (this.busy() !== null) return;
    this.error.set('');
    this.confirming.set(null);
    this.busy.set(order.id);
    const request: Observable<unknown> = action === 'pay'
      ? this.orders.pay(order.id).pipe(tap(({ paymentUrl }) => openSandboxPayment(paymentUrl)))
      : action === 'cancel' ? this.orders.cancel(order.id) : this.orders.complete(order.id);

    request.pipe(
      takeUntilDestroyed(this.destroy),
      finalize(() => this.busy.set(null)),
    ).subscribe({
      next: () => { if (action !== 'pay') this.load(); },
      error: (error: unknown) => { this.error.set(orderError(error)); this.load(); },
    });
  }
}
