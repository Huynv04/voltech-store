import { HttpParams } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, exhaustMap, map, of, startWith, Subject, switchMap, take, takeWhile, timer } from 'rxjs';
import { Order, Orders, orderLabels, paymentLabels } from '../../core/services/orders';
import { formatVnd } from '../../shared/format-vnd';

type State = { kind: 'loading' | 'error' } | { kind: 'order'; order: Order };

@Component({
  selector: 'app-payment-callback',
  imports: [RouterLink],
  styleUrl: './orders.scss',
  template: `
    <div class="order-shell narrow">
      <h1>Kết quả thanh toán VNPay</h1>
      <section class="panel summary">
        @let view = state();
        @if (view.kind === 'loading') {
          <p role="status">Đang kiểm tra giao dịch…</p>
        } @else if (view.kind === 'error') {
          <p role="alert">Chưa xác minh được giao dịch. Bạn có thể kiểm tra lại trong lịch sử đơn.</p>
        } @else if (view.kind === 'order') {
          <h2>{{ view.order.orderCode }}</h2>
          <p>{{ formatVnd(view.order.totalAmount) }} · {{ orderLabels[view.order.orderStatus] }}</p>
          <strong role="status">{{ paymentLabels[view.order.paymentStatus] }}</strong>
          @if (view.order.orderStatus === 'Pending' && view.order.paymentStatus === 'Unpaid') {
            <p>Đang chờ xác nhận từ VNPay. Bạn có thể kiểm tra lại sau.</p>
          }
        }
        <div class="actions">
          <a class="button button-primary" routerLink="/account/orders">Xem lịch sử đơn</a>
          <button type="button" class="button button-outline" (click)="refresh.next()">Kiểm tra lại</button>
        </div>
      </section>
    </div>
  `,
})
export class PaymentCallbackComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly orders = inject(Orders);
  protected readonly refresh = new Subject<void>();
  protected readonly formatVnd = formatVnd;
  protected readonly orderLabels = orderLabels;
  protected readonly paymentLabels = paymentLabels;
  protected readonly state = toSignal(this.route.queryParamMap.pipe(
    switchMap((params) => {
      let query = new HttpParams();
      for (const key of params.keys.filter((name) => name.startsWith('vnp_'))) {
        for (const value of params.getAll(key)) query = query.append(key, value);
      }
      if (!query.has('vnp_SecureHash')) return of<State>({ kind: 'error' });

      return this.refresh.pipe(
        startWith(undefined),
        switchMap(() => timer(0, 2000).pipe(
          exhaustMap(() => this.orders.paymentReturn(query)),
          take(8),
          takeWhile(order => order.orderStatus === 'Pending' && order.paymentStatus === 'Unpaid', true),
          map((order): State => ({ kind: 'order', order })),
          startWith<State>({ kind: 'loading' }),
          catchError(() => of<State>({ kind: 'error' })),
        )),
      );
    }),
  ), { initialValue: { kind: 'loading' } as State });
}
