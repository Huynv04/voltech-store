import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { roleHome } from '../../core/guards/auth-guard';
import { Auth } from '../../core/services/auth';

type AuthField = 'email' | 'password' | 'fullName' | 'phoneNumber' | 'confirmPassword';

const matchingPasswords: ValidatorFn = (group) =>
  group.get('password')?.value === group.get('confirmPassword')?.value
    ? null
    : { passwordsDiffer: true };

@Component({
  selector: 'app-auth-page',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './auth-page.html',
  styleUrl: './auth-page.scss',
})
export class AuthPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly auth = inject(Auth);
  private readonly destroyRef = inject(DestroyRef);
  private readonly builder = inject(FormBuilder).nonNullable;

  readonly isRegister = this.route.snapshot.data['mode'] === 'register';
  readonly returnUrl = this.readReturnUrl();
  readonly submitting = signal(false);
  readonly revealPassword = signal(false);
  readonly errorMessage = signal('');
  readonly form = this.builder.group(
    {
      email: ['', [Validators.required, Validators.email, Validators.maxLength(255)]],
      password: ['', [Validators.required, Validators.minLength(6)]],
      fullName: ['', this.isRegister ? [Validators.required, Validators.minLength(2), Validators.maxLength(100)] : []],
      phoneNumber: ['', this.isRegister ? [Validators.required, Validators.pattern(/^0[35789][0-9]{8}$/)] : []],
      confirmPassword: ['', this.isRegister ? [Validators.required] : []],
    },
    { validators: this.isRegister ? matchingPasswords : [] },
  );

  fieldError(field: AuthField): string {
    const control = this.form.controls[field];
    if (!control.touched) return '';

    if (control.hasError('required')) return 'Vui lòng điền thông tin này.';
    if (control.hasError('email')) return 'Email không đúng định dạng.';
    if (control.hasError('pattern')) return 'Nhập số điện thoại Việt Nam gồm 10 chữ số.';
    if (control.hasError('minlength')) {
      return field === 'password' ? 'Mật khẩu phải có ít nhất 6 ký tự.' : 'Họ tên phải có ít nhất 2 ký tự.';
    }
    if (control.hasError('maxlength')) return 'Nội dung vượt quá độ dài cho phép.';
    if (field === 'confirmPassword' && this.form.hasError('passwordsDiffer')) {
      return 'Mật khẩu xác nhận không khớp.';
    }
    return '';
  }

  submit(): void {
    if (this.submitting()) return;

    const value = this.form.getRawValue();
    this.form.patchValue({
      email: value.email.trim(),
      fullName: value.fullName.trim(),
      phoneNumber: value.phoneNumber.trim(),
    });
    this.form.markAllAsTouched();
    this.errorMessage.set('');
    if (this.form.invalid) return;

    const { email, password, fullName, phoneNumber, confirmPassword } = this.form.getRawValue();
    const request = this.isRegister
      ? this.auth.register({ email, password, fullName, phoneNumber, confirmPassword })
      : this.auth.login({ email, password });
    this.submitting.set(true);
    request.pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.submitting.set(false)),
    ).subscribe({
      next: ({ user }) => void this.router.navigateByUrl(this.returnUrl ?? roleHome(user.role), { replaceUrl: true }),
      error: (error: unknown) => this.errorMessage.set(this.describeError(error)),
    });
  }

  private readReturnUrl(): string | null {
    const value = this.route.snapshot.queryParamMap.get('returnUrl');
    if (!value || !value.startsWith('/') || value.startsWith('//') || /[\\\x00-\x20]/.test(value)) {
      return null;
    }
    const path = value.split(/[?#]/, 1)[0];
    return /^\/(?:auth(?:\/|$)|login$|register$)/i.test(path) ? null : value;
  }

  private describeError(error: unknown): string {
    if (!(error instanceof HttpErrorResponse)) return 'Có lỗi xảy ra. Vui lòng thử lại.';
    if (error.status === 0) return 'Chưa kết nối được máy chủ. Vui lòng thử lại.';
    if (error.status === 401) return 'Email hoặc mật khẩu không đúng.';
    if (error.status === 403) return 'Tài khoản không thể đăng nhập. Vui lòng liên hệ quản trị viên.';
    if (error.status === 409) return 'Email này đã được sử dụng.';
    if (error.status === 400 && error.error?.errors) {
      const messages = Object.values(error.error.errors).flat();
      const message = messages.find((value): value is string => typeof value === 'string');
      if (message) return message;
    }
    return 'Không thể hoàn tất yêu cầu. Vui lòng thử lại.';
  }
}
