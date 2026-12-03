import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { catchError, finalize, map, of, switchMap } from 'rxjs';
import { Auth } from '../../core/services/auth';
import { Order, Orders, openSandboxPayment, orderError } from '../../core/services/orders';
import { CartService } from '../../core/stores/cart';
import { formatVnd } from '../../shared/format-vnd';

@Component({
  selector: 'app-checkout',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './checkout.html',
  styleUrl: './orders.scss',
})
export class CheckoutComponent {
  private readonly auth = inject(Auth);
  private readonly orders = inject(Orders);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  private readonly fb = inject(FormBuilder).nonNullable;
  protected readonly cart = inject(CartService);
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly formatVnd = formatVnd;
  protected readonly canSubmit = computed(() => {
    const items = this.cart.summary().items;
    return this.cart.status() === 'ready' && !this.cart.busy() && items.length > 0 && items.every(item => item.canFulfill);
  });
  protected readonly form = this.fb.group({
    receiverName: [this.auth.user()?.fullName ?? '', [Validators.required, Validators.minLength(2), Validators.maxLength(150)]],
    receiverPhone: [this.auth.user()?.phoneNumber ?? '', [Validators.required, Validators.pattern(/^0[35789][0-9]{8}$/)]],
    shippingAddress: ['', [Validators.required, Validators.minLength(10), Validators.maxLength(500)]],
    orderNote: ['', Validators.maxLength(500)],
    paymentMethod: this.fb.control<Order['paymentMethod']>('COD'),
  });

  protected submit(): void {
    if (this.busy() || !this.canSubmit()) return;
    const value = this.form.getRawValue();
    this.form.patchValue({
      receiverName: value.receiverName.trim(), receiverPhone: value.receiverPhone.trim(),
      shippingAddress: value.shippingAddress.trim(), orderNote: value.orderNote.trim(),
    });
    this.form.markAllAsTouched();
    if (this.form.invalid) return;

    this.error.set('');
    this.busy.set(true);
    this.orders.create(this.form.getRawValue()).pipe(
      switchMap((order) => {
        this.cart.reload();
        if (order.paymentMethod === 'COD') return of({ paymentUrl: null, paymentError: false });
        return this.orders.pay(order.id).pipe(
          map(({ paymentUrl }) => ({ paymentUrl, paymentError: false })),
          catchError(() => of({ paymentUrl: null, paymentError: true })),
        );
      }),
      takeUntilDestroyed(this.destroy),
      finalize(() => this.busy.set(false)),
    ).subscribe({
      next: ({ paymentUrl, paymentError }) => {
        if (paymentUrl) {
          try {
            openSandboxPayment(paymentUrl);
            return;
          } catch {
            paymentError = true;
          }
        }
        void this.router.navigate(['/account/orders'], {
          queryParams: paymentError ? { notice: 'payment-unavailable' } : { notice: 'created' },
          replaceUrl: true,
        });
      },
      error: (error: unknown) => { this.error.set(orderError(error)); this.cart.reload(); },
    });
  }
}
