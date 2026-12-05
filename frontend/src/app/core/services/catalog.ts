import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';

export interface Category {
  id: number;
  name: string;
  slug: string;
  description: string | null;
  productCount?: number | null;
}

export interface CatalogProduct {
  id: number;
  categoryId: number;
  name: string;
  slug: string;
  sku: string;
  price: number;
  discountPrice: number | null;
  stockQuantity: number;
  description: string;
  imageUrl: string;
  images: ReadonlyArray<{ id: number; imageUrl: string; displayOrder: number }>;
}

export interface ProductPage {
  items: CatalogProduct[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export type ProductSort = 'newest' | 'priceAsc' | 'priceDesc';

export interface ProductQuery {
  page: number;
  pageSize: number;
  sort: ProductSort;
  searchTerm?: string;
  categoryId?: number;
  minPrice?: number;
  maxPrice?: number;
  inStock?: boolean;
}

@Injectable({ providedIn: 'root' })
export class Catalog {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = environment.apiBaseUrl;

  getCategories() {
    return this.http.get<Category[]>(`${this.baseUrl}/categories`);
  }

  getProduct(id: number) {
    return this.http.get<CatalogProduct>(`${this.baseUrl}/products/${id}`);
  }

  getNewestProducts(pageSize: number, categoryId: number | null = null) {
    return this.getProducts({ page: 1, pageSize, sort: 'newest', categoryId: categoryId ?? undefined });
  }

  getProducts(query: ProductQuery) {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== '') {
        params = params.set(key, value);
      }
    }
    return this.http.get<ProductPage>(`${this.baseUrl}/products`, { params });
  }
}
