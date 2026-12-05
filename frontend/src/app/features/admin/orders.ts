import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Eye, LucideAngularModule } from 'lucide-angular';
import { BehaviorSubject, map, merge, switchMap } from 'rxjs';
import { Order, orderLabels, paymentLabels } from '../../core/services/orders';
import { formatVnd } from '../../shared/format-vnd';
import { loadState } from '../../shared/load-state';
import { AdminApi } from './admin-api';
import { AdminLive } from './admin-live';

@Component({
  selector: 'app-admin-orders',
  imports: [DatePipe, RouterLink, LucideAngularModule],
  templateUrl: './orders.html',
  styleUrl: './admin.scss',
})
export class AdminOrdersPage {
  private readonly api = inject(AdminApi);
  private readonly live = inject(AdminLive);
  private readonly query = new BehaviorSubject({ page: 1, status: '', search: '', paymentMethod: '', paymentStatus: '' });
  protected readonly states = Object.keys(orderLabels) as Order['orderStatus'][];
  protected readonly payments = Object.keys(paymentLabels) as Order['paymentStatus'][];
  protected readonly orderLabels = orderLabels;
  protected readonly paymentLabels = paymentLabels;
  protected readonly formatVnd = formatVnd;
  protected readonly viewIcon = Eye;
  protected readonly list = toSignal(merge(this.query, this.live.events.pipe(map(() => this.query.value))).pipe(
    switchMap(({ page, status, search, paymentMethod, paymentStatus }) =>
      loadState(this.api.orders(page, status, search, paymentMethod, paymentStatus))),
  ), { initialValue: { kind: 'loading' } as const });

  protected filter(search: string, status: string, paymentMethod: string, paymentStatus: string): void {
    this.query.next({ page: 1, search: search.trim(), status, paymentMethod, paymentStatus });
  }

  protected page(page: number): void { this.query.next({ ...this.query.value, page }); }
}
