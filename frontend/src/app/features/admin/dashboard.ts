import { Component, effect, ElementRef, inject, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { BarController, BarElement, CategoryScale, Chart, LinearScale, Tooltip } from 'chart.js';
import { merge, startWith, Subject, switchMap } from 'rxjs';
import { orderLabels } from '../../core/services/orders';
import { formatVnd } from '../../shared/format-vnd';
import { AdminApi } from './admin-api';
import { AdminLive } from './admin-live';
import { loadState } from '../../shared/load-state';

Chart.register(BarController, BarElement, CategoryScale, LinearScale, Tooltip);

@Component({
  selector: 'app-admin-dashboard',
  imports: [RouterLink],
  styleUrl: './admin.scss',
  template: `
    <div class="toolbar"><h1>Tổng quan</h1><button class="button button-outline" (click)="refresh.next()">Tải lại</button></div>
    @let view = state();
    @if (view.kind === 'loading') { <p class="muted" role="status">Đang tải tổng quan…</p> }
    @if (view.kind === 'error') { <p class="error" role="alert">Chưa tải được dữ liệu tổng quan.</p> }
    @if (view.kind === 'ready') {
      <dl class="kpis">
        <div class="panel"><dt>Doanh thu 30 ngày</dt><dd>{{ formatVnd(view.value.revenue) }}</dd></div>
        <div class="panel"><dt>Đơn tạo trong 30 ngày</dt><dd>{{ view.value.orders }}</dd></div>
        <div class="panel"><dt>Đơn chờ xác nhận</dt><dd>{{ view.value.pending }}</dd></div>
        <div class="panel"><dt>Sản phẩm đang bán</dt><dd>{{ view.value.activeProducts }}</dd></div>
      </dl>
      <section class="panel">
        <h2>Doanh thu theo ngày</h2>
        <p class="muted">Tổng tiền của đơn đã thanh toán, theo ngày đặt (UTC).</p>
        <div class="chart"><canvas #revenueChart role="img" aria-label="Biểu đồ doanh thu 30 ngày"></canvas></div>
      </section>
      <section class="panel">
        <div class="toolbar"><h2>Đơn mới nhất</h2><a class="text-action" routerLink="/admin/orders">Xem tất cả</a></div>
        <div class="table-scroll"><table>
          <thead><tr><th>Mã đơn</th><th>Phương thức</th><th>Trạng thái</th><th>Tổng tiền</th></tr></thead>
          <tbody>
            @for (order of view.value.recentOrders; track order.id) {
              <tr><td><a class="text-action" routerLink="/admin/orders" [queryParams]="{ id: order.id }">{{ order.orderCode }}</a></td>
                <td>{{ order.paymentMethod }}</td><td>{{ orderLabels[order.orderStatus] }}</td><td>{{ formatVnd(order.totalAmount) }}</td></tr>
            } @empty { <tr><td colspan="4">Chưa có đơn hàng.</td></tr> }
          </tbody>
        </table></div>
      </section>
    }
  `,
})
export class AdminDashboardPage {
  private readonly api = inject(AdminApi);
  private readonly live = inject(AdminLive);
  private readonly canvas = viewChild<ElementRef<HTMLCanvasElement>>('revenueChart');
  protected readonly refresh = new Subject<void>();
  protected readonly formatVnd = formatVnd;
  protected readonly orderLabels = orderLabels;
  protected readonly state = toSignal(merge(this.refresh, this.live.events).pipe(
    startWith(undefined),
    switchMap(() => loadState(this.api.dashboard())),
  ), { initialValue: { kind: 'loading' } as const });

  constructor() {
    effect((onCleanup) => {
      const view = this.state();
      const context = this.canvas()?.nativeElement.getContext('2d');
      if (view.kind !== 'ready' || !context) return;
      const chart = new Chart(context, {
        type: 'bar',
        data: {
          labels: view.value.dailyRevenue.map(({ date }) => date.slice(5, 10).split('-').reverse().join('/')),
          datasets: [{ label: 'Doanh thu', data: view.value.dailyRevenue.map(({ total }) => total), backgroundColor: '#a03916', borderRadius: 3 }],
        },
        options: {
          responsive: true, maintainAspectRatio: false,
          plugins: { tooltip: { callbacks: { label: (item) => formatVnd(item.parsed.y ?? 0) } } },
          scales: { y: { beginAtZero: true }, x: { ticks: { maxTicksLimit: 10 } } },
        },
      });
      onCleanup(() => chart.destroy());
    });
  }
}
