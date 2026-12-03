import { Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CatalogProduct } from '../../../core/services/catalog';
import { formatVnd } from '../../format-vnd';

@Component({
  selector: 'app-product-card',
  imports: [RouterLink],
  templateUrl: './product-card.html',
  styleUrl: './product-card.scss',
})
export class ProductCard {
  readonly product = input.required<CatalogProduct>();
  private readonly failedUrl = signal<string | null>(null);
  protected readonly imageUrl = computed(() => {
    const product = this.product();
    const url = product.imageUrl.trim() || product.images[0]?.imageUrl;
    return url && url !== this.failedUrl() ? url : null;
  });

  protected readonly pricing = computed(() => {
    const { price, discountPrice } = this.product();
    const discounted = discountPrice !== null && discountPrice < price;
    return {
      current: formatVnd(discounted ? discountPrice : price),
      original: discounted ? formatVnd(price) : null,
    };
  });

  protected imageFailed(url: string): void {
    this.failedUrl.set(url);
  }
}
