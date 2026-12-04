import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { startWith, Subject, switchMap } from 'rxjs';
import { environment } from '../../environments/environment';
import { loadState } from './load-state';

interface DeliveryProofPreview { id: number; url: string | null; }

@Component({
  selector: 'app-delivery-proof-gallery',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section aria-label="Ảnh xác nhận giao hàng">
      <p><strong>Ảnh xác nhận giao hàng</strong></p>
      @let view = state();
      @if (view.kind === 'loading') { <p role="status">Đang tải ảnh…</p> }
      @if (view.kind === 'error') { <p role="alert">Chưa tải được danh sách ảnh giao hàng.</p> }
      @if (view.kind === 'ready') {
        <ul class="gallery">
          @for (photo of view.value; track photo.id; let index = $index) {
            <li>
              @if (photo.url && !failed().has(photo.id)) {
                <img [src]="photo.url" [alt]="'Ảnh giao hàng ' + (index + 1)"
                     referrerpolicy="no-referrer" (error)="markFailed(photo.id)" />
              } @else {
                <p>Chưa mở được ảnh {{ index + 1 }}.</p>
              }
            </li>
          } @empty { <li>Đơn hàng chưa có ảnh giao hàng.</li> }
        </ul>
      }
      @if (view.kind === 'error' || (view.kind === 'ready' && unavailable(view.value))) {
        <button type="button" class="button button-outline" (click)="retry()">Tải lại ảnh</button>
      }
    </section>
  `,
  styles: `
    :host { display: block; margin-block-start: 1rem; }
    .gallery { display: flex; flex-wrap: wrap; gap: .75rem; list-style: none; padding: 0; }
    img { display: block; width: min(100%, 16rem); max-height: 16rem; object-fit: contain; border-radius: .5rem; }
  `,
})
export class DeliveryProofGalleryComponent {
  readonly orderId = input.required<number>();
  private readonly http = inject(HttpClient);
  private readonly refresh = new Subject<void>();
  protected readonly failed = signal<ReadonlySet<number>>(new Set());
  protected readonly state = toSignal(toObservable(this.orderId).pipe(
    switchMap(id => this.refresh.pipe(startWith(undefined), switchMap(() => {
      this.failed.set(new Set());
      return loadState(this.http.get<DeliveryProofPreview[]>(`${environment.apiBaseUrl}/orders/${id}/proofs`));
    }))),
  ), { initialValue: { kind: 'loading' } as const });

  protected markFailed(id: number): void { this.failed.update(ids => new Set([...ids, id])); }
  protected unavailable(photos: DeliveryProofPreview[]): boolean {
    return photos.some(photo => !photo.url || this.failed().has(photo.id));
  }
  protected retry(): void { this.refresh.next(); }
}
