import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Auth } from '../services/auth';
import { AuthUser } from '../services/auth.models';
import { CatalogProduct } from '../services/catalog';
import { CartService, CartItem } from './cart';

const storageKey = 'volttech.cart.guest';
const customer: AuthUser = {
  id: 1, role: 'Customer', fullName: 'Test buyer', email: 'buyer@example.test', phoneNumber: '', avatarUrl: null,
};
const product: CatalogProduct = {
  id: 7, categoryId: 1, name: 'Keyboard', slug: 'keyboard', sku: 'KEYBOARD',
  price: 150_000, discountPrice: 120_000, stockQuantity: 5, description: '', imageUrl: '',
  images: [{ id: 1, imageUrl: 'https://example.test/keyboard.webp', displayOrder: 1 }],
};

function summary(quantity: number, unitPrice = 120_000) {
  const item: CartItem = {
    productId: product.id, name: product.name, imageUrl: product.images[0].imageUrl,
    quantity, availableStock: 5, unitPrice, canFulfill: true, lineTotal: quantity * unitPrice,
  };
  return { items: quantity ? [item] : [], totalQuantity: quantity, subtotal: item.lineTotal };
}

describe('CartService', () => {
  let http: HttpTestingController;
  let user: WritableSignal<AuthUser | null>;

  beforeEach(() => {
    localStorage.removeItem(storageKey);
    user = signal<AuthUser | null>(null);
    TestBed.configureTestingModule({ providers: [
      provideHttpClient(), provideHttpClientTesting(),
      { provide: Auth, useValue: { user, sessionVersion: 0 } },
    ] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    localStorage.removeItem(storageKey);
  });

  it('combines guest quantities, uses the discount price and persists changes locally', async () => {
    const cart = TestBed.inject(CartService);
    await firstValueFrom(cart.add(product, 2));
    await firstValueFrom(cart.add(product, 1));
    expect(cart.summary()).toEqual(summary(3));
    expect(JSON.parse(localStorage.getItem(storageKey)!)).toEqual(summary(3).items);
    await firstValueFrom(cart.setQuantity(cart.summary().items[0], 1));
    expect(cart.summary()).toEqual(summary(1));
    await firstValueFrom(cart.remove(product.id));
    expect(cart.summary()).toEqual(summary(0));
    expect(localStorage.getItem(storageKey)).toBeNull();
  });

  it('rejects invalid quantities and sums above stock without changing the guest cart', async () => {
    const cart = TestBed.inject(CartService);
    await firstValueFrom(cart.add(product, 4));
    for (const quantity of [0, 1.5, 2]) {
      const result = await firstValueFrom(cart.add(product, quantity)).then(
        () => 'accepted', (error: Error) => error.message,
      );
      expect(result).toContain('tồn kho');
    }
    expect(cart.summary()).toEqual(summary(4));
    expect(JSON.parse(localStorage.getItem(storageKey)!)).toEqual(summary(4).items);
  });

  it('recomputes cached totals and marks items above stock as unfulfillable', () => {
    localStorage.setItem(storageKey, JSON.stringify([
      { ...summary(3).items[0], availableStock: 1, lineTotal: 1, canFulfill: true }, { productId: -1 },
    ]));
    const cart = TestBed.inject(CartService);
    expect(cart.summary()).toEqual({
      items: [{ ...summary(3).items[0], availableStock: 1, lineTotal: 0, canFulfill: false }],
      totalQuantity: 3, subtotal: 0,
    });
  });

  it('starts with an empty cart when local storage contains broken JSON', () => {
    localStorage.setItem(storageKey, '{broken');
    expect(TestBed.inject(CartService).summary()).toEqual(summary(0));
  });

  it('keeps guest data on failed merge, retries once and then uses the server total', () => {
    localStorage.setItem(storageKey, JSON.stringify(summary(2).items));
    const cart = TestBed.inject(CartService);
    user.set(customer);
    TestBed.tick();

    const merge = http.expectOne({ method: 'POST', url: '/api/cart/merge' });
    expect(merge.request.body).toEqual({ items: [{ productId: 7, quantity: 2 }] });
    expect(localStorage.getItem(storageKey)).not.toBeNull();
    merge.flush(null, { status: 503, statusText: 'Unavailable' });
    expect(cart.mergeFailed()).toBe(true);
    expect(localStorage.getItem(storageKey)).not.toBeNull();

    cart.reload();
    cart.reload();
    const retry = http.expectOne({ method: 'POST', url: '/api/cart/merge' });
    expect(retry.request.body).toEqual(merge.request.body);
    retry.flush(summary(4, 110_000));
    expect(cart.status()).toBe('ready');
    expect(cart.summary()).toEqual(summary(4, 110_000));
    expect(localStorage.getItem(storageKey)).toBeNull();
  });

  it('does not show a previous customer’s cart when their request returns after an account change', () => {
    user.set(customer);
    const cart = TestBed.inject(CartService);
    TestBed.tick();
    const previous = http.expectOne({ method: 'GET', url: '/api/cart' });
    user.set({ ...customer, id: 2 });
    TestBed.tick();
    http.expectOne({ method: 'GET', url: '/api/cart' }).flush(summary(1));
    previous.flush(summary(5));
    expect(cart.summary()).toEqual(summary(1));
  });

  it('prevents staff accounts from editing a guest or customer cart', async () => {
    localStorage.setItem(storageKey, JSON.stringify(summary(1).items));
    user.set({ ...customer, role: 'Shipper' });
    const cart = TestBed.inject(CartService);
    TestBed.tick();
    expect(cart.mode()).toBe('staff');
    expect(cart.summary()).toEqual(summary(0));
    const result = await firstValueFrom(cart.add(product, 1)).then(
      () => 'accepted', (error: Error) => error.message,
    );
    expect(result).toContain('khách hàng');
    expect(JSON.parse(localStorage.getItem(storageKey)!)).toEqual(summary(1).items);
  });
});
