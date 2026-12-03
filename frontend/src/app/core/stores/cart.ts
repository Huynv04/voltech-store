import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { defer, finalize, map, Observable, of, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Auth } from '../services/auth';
import { CatalogProduct } from '../services/catalog';

const STORAGE_KEY = 'volttech.cart.guest';
const MAX_GUEST_ITEMS = 100;

export interface CartItem {
  productId: number;
  name: string;
  imageUrl: string;
  quantity: number;
  availableStock: number;
  unitPrice: number;
  canFulfill: boolean;
  lineTotal: number;
}

interface CartSummary {
  items: CartItem[];
  totalQuantity: number;
  subtotal: number;
}

type ServerState = {
  owner: string;
  status: 'loading' | 'error' | 'ready';
  summary?: CartSummary;
  merging: boolean;
};

const EMPTY_CART: CartSummary = { items: [], totalQuantity: 0, subtotal: 0 };

function withQuantity(item: CartItem, quantity: number): CartItem {
  const canFulfill = quantity <= item.availableStock;
  return { ...item, quantity, canFulfill, lineTotal: canFulfill ? quantity * item.unitPrice : 0 };
}

export function cartErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse && error.status === 409) {
    return 'Số lượng vượt tồn kho hiện tại. Hãy tải lại giỏ hàng trước khi tiếp tục.';
  }
  if (error instanceof HttpErrorResponse && error.status === 404) {
    return 'Sản phẩm không còn khả dụng hoặc đã được gỡ khỏi giỏ.';
  }
  if (error instanceof Error && !(error instanceof HttpErrorResponse)) return error.message;
  return 'Không thể cập nhật giỏ hàng. Vui lòng thử lại.';
}

@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(Auth);
  private readonly document = inject(DOCUMENT);
  private readonly api = `${environment.apiBaseUrl}/cart`;
  private readonly guestItems = signal(this.readGuest());
  private readonly server = signal<ServerState | null>(null);
  private readonly writeOwner = signal<string | null>(null);
  private readonly mergeInFlight = signal(false);
  readonly mode = computed(() => {
    const user = this.auth.user();
    return !user ? 'guest' : user.role === 'Customer' ? 'customer' : 'staff';
  });
  private readonly owner = computed(() => {
    const user = this.auth.user();
    return user?.role === 'Customer' ? `${user.id}:${this.auth.sessionVersion}` : null;
  });
  private readonly currentServer = computed(() => {
    const state = this.server();
    return this.owner() && state?.owner === this.owner() ? state : null;
  });
  readonly status = computed(() => this.mode() === 'customer' ? this.currentServer()?.status ?? 'loading' : 'ready');
  readonly mergeFailed = computed(() => this.status() === 'error' && !!this.currentServer()?.merging);
  readonly busy = computed(() => this.mergeInFlight() ||
    (this.owner() !== null && this.writeOwner() === this.owner()));
  readonly summary = computed<CartSummary>(() => {
    if (this.mode() === 'customer') return this.currentServer()?.summary ?? EMPTY_CART;
    if (this.mode() === 'staff') return EMPTY_CART;
    const items = this.guestItems();
    return {
      items,
      totalQuantity: items.reduce((sum, item) => sum + item.quantity, 0),
      subtotal: items.reduce((sum, item) => sum + item.lineTotal, 0),
    };
  });

  constructor() {
    effect(() => {
      const owner = this.owner();
      untracked(() => {
        if (owner) this.loadCustomer(owner);
        else this.server.set(null);
      });
    });
  }

  reload(): void {
    const owner = this.owner();
    if (owner && this.status() !== 'loading' && !this.busy()) {
      this.loadCustomer(owner);
    }
  }

  add(product: CatalogProduct, quantity: number): Observable<void> {
    return defer(() => {
      this.ensureQuantity(quantity, product.stockQuantity);
      if (this.mode() !== 'guest') {
        return this.updateServer(() => this.http.post<CartSummary>(
          `${this.api}/items`, { productId: product.id, quantity },
        ));
      }

      this.ensureGuestEditable();
      const previous = this.guestItems().find((item) => item.productId === product.id);
      if (!previous && this.guestItems().length >= MAX_GUEST_ITEMS) {
        throw new Error('Giỏ khách chỉ chứa tối đa 100 sản phẩm khác nhau.');
      }
      const total = (previous?.quantity ?? 0) + quantity;
      this.ensureQuantity(total, product.stockQuantity);
      const item = withQuantity({
        productId: product.id,
        name: product.name,
        imageUrl: product.imageUrl.trim() || product.images[0]?.imageUrl || '',
        quantity: total,
        availableStock: product.stockQuantity,
        unitPrice: product.discountPrice ?? product.price,
        canFulfill: true,
        lineTotal: 0,
      }, total);
      this.saveGuest(previous
        ? this.guestItems().map((entry) => entry.productId === product.id ? item : entry)
        : [...this.guestItems(), item]);
      return of(undefined);
    });
  }

  setQuantity(item: CartItem, quantity: number): Observable<void> {
    return defer(() => {
      this.ensureQuantity(quantity, item.availableStock);
      if (this.mode() !== 'guest') {
        return this.updateServer(() => this.http.patch<CartSummary>(
          `${this.api}/items/${item.productId}`, { quantity },
        ));
      }

      this.ensureGuestEditable();
      this.saveGuest(this.guestItems().map((entry) =>
        entry.productId === item.productId ? withQuantity(entry, quantity) : entry,
      ));
      return of(undefined);
    });
  }

  remove(productId: number): Observable<void> {
    return defer(() => {
      if (this.mode() !== 'guest') {
        return this.updateServer(() => this.http.delete<CartSummary>(`${this.api}/items/${productId}`));
      }
      this.ensureGuestEditable();
      this.saveGuest(this.guestItems().filter((item) => item.productId !== productId));
      return of(undefined);
    });
  }

  private loadCustomer(owner: string): void {
    const guest = this.guestItems();
    if (this.mergeInFlight()) {
      this.server.set({ owner, status: 'loading', merging: true });
      return;
    }
    const merge = guest.length > 0;
    this.server.set({ owner, status: 'loading', merging: merge });
    this.mergeInFlight.set(merge);
    const request = merge
      ? this.http.post<CartSummary>(`${this.api}/merge`, {
          items: guest.map(({ productId, quantity }) => ({ productId, quantity })),
        })
      : this.http.get<CartSummary>(this.api);
    request.subscribe({
      next: (summary) => {
        if (merge) {
          this.mergeInFlight.set(false);
          this.removeMergedItems(guest);
        }
        const active = this.owner();
        if (active === owner) this.server.set({ owner, status: 'ready', summary, merging: false });
        else if (active && merge) this.loadCustomer(active);
      },
      error: () => {
        if (merge) this.mergeInFlight.set(false);
        const active = this.owner();
        if (active && (active === owner || merge)) this.server.set({ owner: active, status: 'error', merging: merge });
      },
    });
  }

  private updateServer(request: () => Observable<CartSummary>): Observable<void> {
    const owner = this.owner();
    if (!owner) throw new Error('Chỉ tài khoản khách hàng mới có thể dùng giỏ hàng.');
    if (this.status() !== 'ready' || this.busy()) throw new Error('Giỏ hàng đang đồng bộ. Vui lòng chờ.');
    this.writeOwner.set(owner);
    return request().pipe(
      tap((summary) => {
        if (this.owner() === owner) this.server.set({ owner, status: 'ready', summary, merging: false });
      }),
      map(() => undefined),
      finalize(() => {
        if (this.writeOwner() === owner) this.writeOwner.set(null);
      }),
    );
  }

  private removeMergedItems(merged: CartItem[]): void {
    const quantities = new Map(merged.map(({ productId, quantity }) => [productId, quantity]));
    this.saveGuest(this.guestItems().flatMap((item) => {
      const remaining = item.quantity - (quantities.get(item.productId) ?? 0);
      return remaining > 0 ? [withQuantity(item, remaining)] : [];
    }));
  }

  private ensureQuantity(quantity: number, stock: number): void {
    if (!Number.isSafeInteger(quantity) || quantity < 1 || quantity > stock) {
      throw new Error(`Số lượng phải nằm trong giới hạn tồn kho (${stock}).`);
    }
  }

  private ensureGuestEditable(): void {
    if (this.mergeInFlight()) throw new Error('Giỏ hàng đang được gộp. Vui lòng chờ.');
  }

  private readGuest(): CartItem[] {
    try {
      const raw: unknown = JSON.parse(this.document.defaultView?.localStorage.getItem(STORAGE_KEY) ?? '[]');
      if (!Array.isArray(raw)) return [];
      const items = new Map<number, CartItem>();
      for (const item of raw.slice(0, MAX_GUEST_ITEMS)) {
        if (!item || !Number.isInteger(item.productId) || item.productId < 1 || item.productId > 2_147_483_647 ||
            !Number.isInteger(item.quantity) || item.quantity < 1 || item.quantity > 2_147_483_647 ||
            !Number.isInteger(item.availableStock) || item.availableStock < 0 ||
            !Number.isFinite(item.unitPrice) || item.unitPrice < 0 ||
            typeof item.name !== 'string' || typeof item.imageUrl !== 'string') continue;
        items.set(item.productId, withQuantity(item, item.quantity));
      }
      return [...items.values()];
    } catch {
      return [];
    }
  }

  private saveGuest(items: CartItem[]): void {
    this.guestItems.set(items);
    try {
      const storage = this.document.defaultView?.localStorage;
      if (items.length) storage?.setItem(STORAGE_KEY, JSON.stringify(items));
      else storage?.removeItem(STORAGE_KEY);
    } catch {
      // Giỏ hàng vẫn dùng được trong bộ nhớ khi trình duyệt chặn localStorage.
    }
  }
}
