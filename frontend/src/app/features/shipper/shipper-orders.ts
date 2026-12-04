import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { BehaviorSubject, defer, distinctUntilChanged, EMPTY, finalize, map, merge, Observable, of, startWith, Subject, switchMap, tap } from 'rxjs';
import { Order, orderLabels, paymentLabels } from '../../core/services/orders';
import { formatVnd } from '../../shared/format-vnd';
import { DeliveryProofGalleryComponent } from '../../shared/delivery-proof-gallery';
import { loadState } from '../../shared/load-state';
import { prepareDeliveryPhoto } from './prepare-delivery-photo';
import { ShipperApi, shipperError } from './shipper-api';
import { ShipperLive } from './shipper-live';

const MAX_PROOFS = 5;
const MAX_SOURCE_BYTES = 40 * 1024 * 1024;
const allowedTypes = new Set(['image/jpeg', 'image/png', 'image/webp']);
interface SelectedProof { file: File; previewUrl: string; }

function fileKey(file: File): string { return `${file.name}:${file.size}:${file.lastModified}`; }

@Component({
  selector: 'app-shipper-orders',
  imports: [RouterLink, DeliveryProofGalleryComponent],
  providers: [ShipperLive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shipper-orders.html',
  styleUrl: './shipper-orders.scss',
})
export class ShipperOrdersComponent implements OnInit {
  private readonly api = inject(ShipperApi);
  private readonly route = inject(ActivatedRoute);
  private readonly destroy = inject(DestroyRef);
  protected readonly live = inject(ShipperLive);
  private readonly query = new BehaviorSubject({ page: 1, status: '' });
  private readonly detailRefresh = new Subject<void>();
  protected readonly statuses: Order['orderStatus'][] = ['Confirmed', 'Shipping', 'Delivered', 'Completed', 'Cancelled'];
  protected readonly orderLabels = orderLabels;
  protected readonly paymentLabels = paymentLabels;
  protected readonly formatVnd = formatVnd;
  protected readonly busy = signal(false);
  protected readonly preparing = signal(false);
  protected readonly files = signal<SelectedProof[]>([]);
  protected readonly dragging = signal(false);
  protected readonly error = signal('');
  protected readonly fileError = signal('');
  protected readonly result = signal('');

  protected readonly list = toSignal(merge(this.query, this.live.events.pipe(map(() => this.query.value))).pipe(
    switchMap(({ page, status }) => loadState(this.api.list(page, status))),
  ), { initialValue: { kind: 'loading' } as const });

  protected readonly detail = toSignal(this.route.queryParamMap.pipe(
    map(p => Number(p.get('id'))),
    distinctUntilChanged(),
    tap(() => {
      this.clearFiles();
      this.fileError.set('');
      this.error.set('');
      this.result.set('');
    }),
    switchMap((id) => Number.isInteger(id) && id > 0 && id <= 2147483647
      ? this.detailRefresh.pipe(startWith(undefined), switchMap(() => loadState(this.api.detail(id))))
      : of({ kind: 'none' } as const)),
  ), { initialValue: { kind: 'none' } as const });

  ngOnInit(): void { void this.live.connect(); }

  constructor() { this.destroy.onDestroy(() => this.clearFiles()); }

  protected filter(status: string): void { this.query.next({ page: 1, status }); }
  protected page(page: number): void { this.query.next({ ...this.query.value, page }); }
  protected refresh(): void {
    this.page(this.query.value.page);
    this.detailRefresh.next();
  }

  protected allowDrop(event: DragEvent): void {
    event.preventDefault();
    if (!this.busy()) this.dragging.set(true);
  }

  protected drop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    this.addFiles(event.dataTransfer?.files);
  }

  protected pick(input: HTMLInputElement): void {
    this.addFiles(input.files);
    input.value = '';
  }

  protected removeFile(index: number): void {
    if (this.busy()) return;
    const proof = this.files()[index];
    if (proof) URL.revokeObjectURL(proof.previewUrl);
    this.files.update(files => files.filter((_, i) => i !== index));
    this.fileError.set('');
  }

  protected start(order: Order): void {
    if (order.orderStatus !== 'Confirmed') return;
    this.run(order.id, this.api.start(order.id), 'Đã bắt đầu giao hàng.', false);
  }

  protected deliver(order: Order): void {
    const selected = this.files();
    if (order.orderStatus !== 'Shipping' || selected.length < 1 || this.busy()) return;
    this.fileError.set('');
    const request = defer(() => this.prepareFiles(selected)).pipe(
      switchMap(files => files && this.files() === selected ? this.api.deliver(order.id, files) : EMPTY),
    );
    this.run(order.id, request, 'Đã xác nhận giao hàng.', true);
  }

  private async prepareFiles(selected: SelectedProof[]): Promise<File[] | null> {
    this.preparing.set(true);
    try {
      const files: File[] = [];
      for (const proof of selected) {
        if (this.files() !== selected) return null;
        try {
          files.push(await prepareDeliveryPhoto(proof.file, proof.previewUrl));
        } catch {
          if (this.files() === selected) {
            this.fileError.set(`Không thể tối ưu ảnh ${proof.file.name}. Hãy gỡ ảnh này và chọn lại.`);
          }
          return null;
        }
      }
      return files;
    } finally {
      this.preparing.set(false);
    }
  }

  private addFiles(input?: FileList | null): void {
    if (!input?.length || this.busy()) return;
    const selected = Array.from(input);
    if (selected.some(f => !/\.(jpe?g|png|webp)$/i.test(f.name) ||
      (f.type && !allowedTypes.has(f.type)) || f.size < 1 || f.size > MAX_SOURCE_BYTES)) {
      this.fileError.set('Chọn ảnh JPEG, PNG hoặc WebP hợp lệ, tối đa 40 MB mỗi ảnh gốc.');
      return;
    }
    const current = this.files();
    const seen = new Set(current.map(proof => fileKey(proof.file)));
    const additions = selected.filter(file => {
      const key = fileKey(file);
      if (seen.has(key)) return false;
      seen.add(key);
      return true;
    });
    if (current.length + additions.length > MAX_PROOFS) {
      this.fileError.set('Chọn tối đa 5 ảnh cho mỗi đơn.');
      return;
    }
    this.files.set([...current, ...additions.map(file => ({ file, previewUrl: URL.createObjectURL(file) }))]);
    this.fileError.set('');
  }

  private clearFiles(): void {
    for (const proof of this.files()) URL.revokeObjectURL(proof.previewUrl);
    this.files.set([]);
  }

  private run(id: number, request: Observable<unknown>, message: string, sentProof: boolean): void {
    if (this.busy()) return;
    this.error.set('');
    this.result.set('');
    this.busy.set(true);
    request.pipe(takeUntilDestroyed(this.destroy), finalize(() => this.busy.set(false))).subscribe({
      next: () => {
        if (Number(this.route.snapshot.queryParamMap.get('id')) === id) {
          if (sentProof) { this.clearFiles(); this.fileError.set(''); }
          this.result.set(message);
        }
        this.refresh();
      },
      error: (error: unknown) => {
        if (Number(this.route.snapshot.queryParamMap.get('id')) !== id) return;
        this.error.set(shipperError(error));
        if (error instanceof HttpErrorResponse && [403, 404, 409, 422].includes(error.status)) {
          this.refresh();
        }
      },
    });
  }
}
