import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';
import { CatalogProduct, Category, ProductPage } from '../../core/services/catalog';
import { Order } from '../../core/services/orders';

export interface AdminOrderRow extends Omit<Order, 'items' | 'expiresAt'> {
  receiverName: string;
  receiverPhone?: string;
  shipperId: number | null;
}
export interface AdminOrderDetail {
  order: Order; receiverName: string; receiverPhone: string; shippingAddress: string;
  orderNote: string | null; shipperId: number | null; shipperName: string | null;
  deliveredAt: string | null; proofs: { id: number; uploadedAt: string }[];
}
export interface AdminDashboard {
  revenue: number; orders: number; pending: number; activeProducts: number;
  dailyRevenue: { date: string; total: number }[]; recentOrders: AdminOrderRow[];
  totalRevenue?: number; ordersThisMonth?: number; lowStockProducts?: number; revenueYear?: number;
  monthlyRevenue?: { month: number; total: number }[];
  revenueYears?: number[];
  bestSellingProducts?: { name: string; quantity: number }[];
}
export interface ProductInput {
  name: string; sku: string; categoryId: number; price: number;
  discountPrice: number | null; stockQuantity: number; description: string; isActive: boolean;
}
export interface AdminProduct extends CatalogProduct { isActive: boolean; }
export type AdminProductPage = Omit<ProductPage, 'items'> & { items: AdminProduct[] };

@Injectable({ providedIn: 'root' })
export class AdminApi {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiBaseUrl;

  dashboard(year?: number) {
    return this.http.get<AdminDashboard>(`${this.api}/admin/dashboard`, {
      params: year === undefined ? {} : { year },
    });
  }
  orders(page: number, status: string, search: string, paymentMethod: string, paymentStatus: string) {
    return this.http.get<{ items: AdminOrderRow[]; page: number; hasMore: boolean }>(`${this.api}/admin/orders`,
      { params: { page, ...(status && { status }), ...(search && { search }),
        ...(paymentMethod && { paymentMethod }), ...(paymentStatus && { paymentStatus }) } });
  }
  order(id: number) { return this.http.get<AdminOrderDetail>(`${this.api}/admin/orders/${id}`); }
  shippers() { return this.http.get<{ id: number; fullName: string }[]>(`${this.api}/admin/shippers`); }
  proof(orderId: number, proofId: number) {
    return this.http.get<{ url: string }>(`${this.api}/admin/orders/${orderId}/proofs/${proofId}`);
  }
  advance(id: number, action: 'confirm' | 'cancel' | 'complete') {
    return this.http.patch(`${this.api}/orders/${id}/${action}`, {});
  }
  assign(id: number, shipperId: number) {
    return this.http.patch(`${this.api}/orders/${id}/assign-shipper`, { shipperId });
  }

  categories() { return this.http.get<Category[]>(`${this.api}/categories`); }
  category(id: number) { return this.http.get<Category>(`${this.api}/categories/${id}`); }
  saveCategory(id: number | null, body: { name: string; description: string }) {
    const url = `${this.api}/categories`;
    return id === null ? this.http.post<Category>(url, body) : this.http.put<Category>(`${url}/${id}`, body);
  }
  deleteCategory(id: number) { return this.http.delete<void>(`${this.api}/categories/${id}`); }

  products(page: number, term: string, category: string, stock: string) {
    const stockFilter: Record<string, boolean | number> = {};
    if (stock) stockFilter['inStock'] = stock !== 'out';
    if (stock === 'low') stockFilter['maxStock'] = 5;
    return this.http.get<AdminProductPage>(`${this.api}/products/admin`,
      { params: { page, pageSize: 12, searchTerm: term, sort: 'newest', ...stockFilter,
        ...(category && { categoryId: category }) } });
  }
  product(id: number) { return this.http.get<AdminProduct>(`${this.api}/products/admin/${id}`); }
  saveProduct(id: number | null, body: ProductInput) {
    const url = `${this.api}/products`;
    return id === null ? this.http.post<AdminProduct>(url, body) : this.http.put<AdminProduct>(`${url}/${id}`, body);
  }
  deleteProduct(id: number) { return this.http.delete<void>(`${this.api}/products/${id}`); }
  setProductVisibility(id: number, isActive: boolean) {
    return this.http.patch<void>(`${this.api}/products/${id}/visibility`, { isActive });
  }
  uploadImage(id: number, file: File) {
    const data = new FormData();
    data.append('file', file);
    return this.http.post<AdminProduct>(`${this.api}/products/${id}/images`, data);
  }
  deleteImage(productId: number, imageId: number) {
    return this.http.delete<void>(`${this.api}/products/${productId}/images/${imageId}`);
  }
}

export function adminError(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (typeof error.error?.detail === 'string') return error.error.detail;
    if (error.error?.errors) {
      const messages = Object.values(error.error.errors).flat().filter((x): x is string => typeof x === 'string');
      if (messages.length) return messages.join(' ');
    }
  }
  return 'Không thể hoàn tất thao tác. Vui lòng thử lại.';
}
