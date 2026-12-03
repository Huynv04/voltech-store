import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';
import { Order } from '../../core/services/orders';

export interface ShipperOrderRow extends Omit<Order, 'items' | 'expiresAt'> {
  receiverName: string;
}

export interface ShipperOrderDetail {
  order: Order;
  receiverName: string;
  receiverPhone: string;
  shippingAddress: string;
  orderNote: string | null;
  deliveredAt: string | null;
  proofCount: number;
}

interface ShipperOrderPage { items: ShipperOrderRow[]; page: number; hasMore: boolean; }

@Injectable({ providedIn: 'root' })
export class ShipperApi {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiBaseUrl;

  list(page: number, status: string) {
    return this.http.get<ShipperOrderPage>(`${this.api}/shipper/orders`,
      { params: status ? { page, status } : { page } });
  }
  detail(id: number) { return this.http.get<ShipperOrderDetail>(`${this.api}/shipper/orders/${id}`); }
  start(id: number) { return this.http.patch(`${this.api}/orders/${id}/start-shipping`, {}); }
  deliver(id: number, files: readonly File[]) {
    const data = new FormData();
    for (const file of files) data.append('files', file);
    return this.http.patch(`${this.api}/orders/${id}/delivered`, data);
  }
}

export function shipperError(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (typeof error.error?.detail === 'string') return error.error.detail;
    if (error.status === 413) return 'Ảnh vượt giới hạn dung lượng.';
    if (error.status === 404 || error.status === 403) return 'Đơn hàng không còn được giao cho bạn.';
    if (error.status === 502) return 'Chưa lưu được ảnh PoD. Bạn có thể thử gửi lại.';
  }
  return 'Không thể cập nhật đơn. Vui lòng thử lại.';
}
