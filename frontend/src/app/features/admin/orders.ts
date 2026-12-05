import { AdminFilterInput } from './filter-input';
import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Eye, LucideAngularModule } from 'lucide-angular';
import { BehaviorSubject, map, merge, switchMap } from 'rxjs';
import { orderLabels, paymentLabels } from '../../core/services/orders';
import { formatVnd } from '../../shared/format-vnd';
import { loadState } from '../../shared/load-state';
import { AdminApi } from './admin-api';
import { AdminLive } from './admin-live';

type FilterKey = 'status' | 'paymentMethod' | 'paymentStatus';

@Component({
  selector: 'app-admin-orders',
  imports: [AdminFilterInput, DatePipe, RouterLink, LucideAngularModule],
  templateUrl: './orders.html',
  styleUrl: './admin.scss',
})
export class AdminOrdersPage {
  private readonly api = inject(AdminApi);
  private readonly live = inject(AdminLive);
  private readonly query = new BehaviorSubject({ page: 1, status: '', search: '', paymentMethod: '', paymentStatus: '' });
  protected readonly filters: { key: FilterKey; label: string; options: Record<string, string> }[] = [
    { key: 'status', label: 'Trạng thái đơn', options: { '': 'Mọi trạng thái đơn', ...orderLabels } },
    { key: 'paymentMethod', label: 'Phương thức thanh toán', options: { '': 'Mọi phương thức', COD: 'COD', VNPay: 'VNPay' } },
    { key: 'paymentStatus', label: 'Trạng thái thanh toán', options: { '': 'Mọi trạng thái thanh toán', ...paymentLabels } },
  ];
  protected options(group: (typeof this.filters)[number]) {
    return Object.entries(group.options).map(([value, label]) => ({ value, label }));
  }

  protected readonly selected = signal<Record<FilterKey, string>>({ status: '', paymentMethod: '', paymentStatus: '' });
  protected readonly orderLabels = orderLabels;
  protected readonly paymentLabels = paymentLabels;
  protected readonly formatVnd = formatVnd;
  protected readonly viewIcon = Eye;
  protected readonly list = toSignal(merge(this.query, this.live.events.pipe(map(() => this.query.value))).pipe(
    switchMap(({ page, status, search, paymentMethod, paymentStatus }) =>
      loadState(this.api.orders(page, status, search, paymentMethod, paymentStatus))),
  ), { initialValue: { kind: 'loading' } as const });

  protected filter(search: string): void {
    this.query.next({ page: 1, search: search.trim(), ...this.selected() });
  }

  protected choose(key: FilterKey, value: string, search: string): void {
    this.selected.update(selected => ({ ...selected, [key]: value }));
    this.filter(search);
  }

  protected page(page: number): void { this.query.next({ ...this.query.value, page }); }
}
