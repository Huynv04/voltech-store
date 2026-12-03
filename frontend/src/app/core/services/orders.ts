import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';

export interface Order {
  id: number;
  orderCode: string;
  orderStatus: 'Pending' | 'Confirmed' | 'Shipping' | 'Delivered' | 'Completed' | 'Cancelled';
  paymentStatus: 'Unpaid' | 'Paid' | 'Failed' | 'Refunded';
  paymentMethod: 'COD' | 'VNPay';
  totalAmount: number;
  createdAt: string;
  expiresAt: string | null;
  items: { productId: number; productNameSnapshot: string; unitPriceAtPurchase: number; quantity: number }[];
}

export interface OrderPage { items: Order[]; page: number; hasMore: boolean; }
export interface CheckoutRequest {
  receiverName: string;
  receiverPhone: string;
  shippingAddress: string;
  paymentMethod: Order['paymentMethod'];
  orderNote: string;
}

@Injectable({ providedIn: 'root' })
export class Orders {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiBaseUrl;

  create(body: CheckoutRequest) { return this.http.post<Order>(`${this.api}/orders`, body); }
  list(page: number) { return this.http.get<OrderPage>(`${this.api}/orders`, { params: { page } }); }
  cancel(id: number) { return this.http.patch<Order>(`${this.api}/orders/${id}/cancel`, {}); }
  complete(id: number) { return this.http.patch<Order>(`${this.api}/orders/${id}/complete`, {}); }
  pay(id: number) {
    return this.http.post<{ paymentUrl: string }>(`${this.api}/payments/vnpay/repay/${id}`, {});
  }
  paymentReturn(query: HttpParams) {
    return this.http.get<Order>(`${this.api}/payments/vnpay/return`, { params: query });
  }
}

export function openSandboxPayment(value: string): void {
  const url = new URL(value);
  if (url.origin !== 'https://sandbox.vnpayment.vn' || url.pathname !== '/paymentv2/vpcpay.html') {
    throw new Error('URL thanh toán Sandbox không hợp lệ.');
  }
  window.location.assign(url.href);
}

export function orderError(error: unknown): string {
  if (error instanceof HttpErrorResponse && typeof error.error?.detail === 'string') return error.error.detail;
  return 'Không thể xử lý yêu cầu. Vui lòng thử lại.';
}

export const orderLabels: Record<Order['orderStatus'], string> = {
  Pending: 'Chờ xác nhận', Confirmed: 'Đã xác nhận', Shipping: 'Đang giao',
  Delivered: 'Đã giao', Completed: 'Hoàn tất', Cancelled: 'Đã hủy',
};
export const paymentLabels: Record<Order['paymentStatus'], string> = {
  Unpaid: 'Chưa thanh toán', Paid: 'Đã thanh toán', Failed: 'Thanh toán thất bại',
  Refunded: 'Đã đánh dấu hoàn tiền',
};
