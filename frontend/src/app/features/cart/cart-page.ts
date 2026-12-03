import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { CartItem, CartService, cartErrorMessage } from '../../core/stores/cart';
import { formatVnd } from '../../shared/format-vnd';

@Component({
  selector: 'app-cart-page',
  imports: [RouterLink],
  templateUrl: './cart-page.html',
  styleUrl: './cart-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CartComponent {
  protected readonly cart = inject(CartService);
  protected readonly canCheckout = computed(() =>
    !this.cart.busy() && this.cart.summary().items.every((item) => item.canFulfill));
  protected readonly formatVnd = formatVnd;
  protected readonly error = signal('');
  protected readonly failedImages = signal<ReadonlySet<string>>(new Set());

  protected update(item: CartItem, quantity: number): void {
    this.run(this.cart.setQuantity(item, quantity));
  }

  protected remove(item: CartItem): void {
    this.run(this.cart.remove(item.productId));
  }

  protected reload(): void {
    this.error.set('');
    this.cart.reload();
  }

  protected hideImage(url: string): void {
    this.failedImages.update((failed) => new Set([...failed, url]));
  }

  private run(action: Observable<void>): void {
    this.error.set('');
    action.subscribe({ error: (error: unknown) => this.error.set(cartErrorMessage(error)) });
  }
}
