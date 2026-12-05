import { AdminFilterInput, FilterOption } from './filter-input';
import { DatePipe, DecimalPipe, registerLocaleData } from '@angular/common';
import localeVi from '@angular/common/locales/vi';
import { Component, effect, ElementRef, inject, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ArcElement, CategoryScale, Chart, DoughnutController, Filler, LinearScale, LineController, LineElement, PointElement, Tooltip } from 'chart.js';
import { BehaviorSubject, merge, startWith, Subject, switchMap } from 'rxjs';
import { orderLabels, paymentLabels } from '../../core/services/orders';
import { formatVnd } from '../../shared/format-vnd';
import { loadState } from '../../shared/load-state';
import { AdminApi } from './admin-api';
import { AdminLive } from './admin-live';

Chart.register(ArcElement, CategoryScale, DoughnutController, Filler, LinearScale, LineController, LineElement, PointElement, Tooltip);
registerLocaleData(localeVi);

@Component({
  selector: 'app-admin-dashboard',
  imports: [AdminFilterInput, DatePipe, DecimalPipe, RouterLink],
  styleUrl: './dashboard.scss',
  templateUrl: './dashboard.html',
})
export class AdminDashboardPage {
  private readonly api = inject(AdminApi);
  private readonly live = inject(AdminLive);
  private readonly revenueCanvas = viewChild<ElementRef<HTMLCanvasElement>>('revenueChart');
  private readonly salesCanvas = viewChild<ElementRef<HTMLCanvasElement>>('salesChart');
  protected readonly colors = ['#2d5944', '#73966c', '#a1b794', '#d0a370', '#c7d2c0'];
  protected readonly refresh = new Subject<void>();
  protected readonly formatVnd = formatVnd;
  protected readonly orderLabels = orderLabels;
  protected readonly paymentLabels = paymentLabels;
  private readonly year = new BehaviorSubject<number | undefined>(undefined);
  protected readonly state = toSignal(this.year.pipe(
    switchMap(year => merge(this.refresh, this.live.events).pipe(
      startWith(undefined),
      switchMap(() => loadState(this.api.dashboard(year))),
    )),
  ), { initialValue: { kind: 'loading' } as const });

  protected yearOptions(years: number[]): FilterOption[] {
    return years.map(year => ({ value: String(year), label: `Năm ${year}` }));
  }

  protected selectYear(value: string): void {
    this.year.next(Number(value));
  }

  protected units(products: { quantity: number }[]): number {
    return products.reduce((total, product) => total + product.quantity, 0);
  }

  constructor() {
    effect((onCleanup) => {
      const view = this.state();
      const canvas = this.revenueCanvas()?.nativeElement;
      if (view.kind !== 'ready' || !view.value.monthlyRevenue || !canvas) return;
      const context = canvas.getContext('2d');
      if (!context) return;
      const chart = new Chart(context, {
        type: 'line',
        data: {
          labels: view.value.monthlyRevenue.map(({ month }) => `Th ${month}`),
          datasets: [{
            label: 'Doanh thu', data: view.value.monthlyRevenue.map(({ total }) => total),
            borderColor: '#4c7755', backgroundColor: '#4c775521', fill: true,
            borderWidth: 2, tension: 0.32, pointRadius: 3, pointBackgroundColor: '#fff',
          }],
        },
        options: {
          responsive: true, maintainAspectRatio: false,
          plugins: { tooltip: { callbacks: { label: item => formatVnd(item.parsed.y ?? 0) } } },
          scales: { y: { beginAtZero: true, ticks: { callback: value => formatVnd(Number(value)) } }, x: { grid: { display: false } } },
        },
      });
      onCleanup(() => chart.destroy());
    });

    effect((onCleanup) => {
      const view = this.state();
      const canvas = this.salesCanvas()?.nativeElement;
      if (view.kind !== 'ready' || !view.value.bestSellingProducts?.length || !canvas) return;
      const context = canvas.getContext('2d');
      if (!context) return;
      const chart = new Chart(context, {
        type: 'doughnut',
        data: {
          labels: view.value.bestSellingProducts.map(product => product.name),
          datasets: [{ data: view.value.bestSellingProducts.map(product => product.quantity), backgroundColor: this.colors, borderWidth: 0 }],
        },
        options: { cutout: '69%', responsive: true, maintainAspectRatio: false },
      });
      onCleanup(() => chart.destroy());
    });
  }
}
