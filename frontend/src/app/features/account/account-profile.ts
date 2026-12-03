import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { finalize, Observable } from 'rxjs';
import { Auth } from '../../core/services/auth';
import { AuthUser } from '../../core/services/auth.models';
import { ProfileApi } from './profile-api';

const avatarTypes = new Set(['image/jpeg', 'image/png', 'image/webp']);
const maxAvatarBytes = 2 * 1024 * 1024;

@Component({
  selector: 'app-account-profile',
  imports: [ReactiveFormsModule],
  templateUrl: './account-profile.html',
  styleUrl: './account-profile.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountProfileComponent implements OnInit {
  private readonly api = inject(ProfileApi);
  private readonly auth = inject(Auth);
  private readonly destroy = inject(DestroyRef);
  private readonly fb = inject(FormBuilder).nonNullable;
  protected readonly profile = signal<AuthUser | null>(null);
  protected readonly busy = signal<'load' | 'save' | 'avatar' | null>(null);
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected readonly selectedFile = signal<File | null>(null);
  protected readonly failedUrl = signal<string | null>(null);
  protected readonly initials = computed(() =>
    (this.profile()?.fullName.trim().split(/\s+/).filter(Boolean).slice(0, 2)
      .map(part => Array.from(part)[0]).join('').toLocaleUpperCase('vi-VN')) || '?');
  protected readonly form = this.fb.group({
    fullName: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(100)]],
    phoneNumber: ['', [Validators.required, Validators.pattern(/^0[35789][0-9]{8}$/)]],
  });

  ngOnInit(): void { this.load(); }

  protected load(): void {
    this.run('load', this.api.get(), user => this.form.reset(this.formValues(user)));
  }

  protected save(): void {
    const current = this.profile();
    if (!current || this.busy()) return;
    const fields = this.form.getRawValue();
    const fullName = fields.fullName.trim();
    const phoneNumber = fields.phoneNumber.trim();
    this.form.setValue({ fullName, phoneNumber });
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    if (fullName === current.fullName && phoneNumber === current.phoneNumber) {
      this.error.set('');
      this.message.set('Chưa có thay đổi để lưu.');
      return;
    }

    this.run('save', this.api.update({
      ...(fullName !== current.fullName ? { fullName } : {}),
      ...(phoneNumber !== current.phoneNumber ? { phoneNumber } : {}),
    }), user => {
      this.form.reset(this.formValues(user));
      this.message.set('Đã lưu thông tin cá nhân.');
    });
  }

  protected selectAvatar(input: HTMLInputElement): void {
    if (this.busy()) return;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    this.selectedFile.set(null);
    this.message.set('');
    this.error.set('');
    if (!file.size || file.size > maxAvatarBytes ||
        !/\.(jpe?g|png|webp)$/i.test(file.name) || (file.type && !avatarTypes.has(file.type))) {
      this.error.set('Chọn ảnh JPEG, PNG hoặc WebP có dung lượng lớn hơn 0 và tối đa 2 MB.');
      return;
    }
    this.selectedFile.set(file);
  }

  protected upload(): void {
    const file = this.selectedFile();
    if (!file || !this.profile()) return;
    this.run('avatar', this.api.uploadAvatar(file), () => {
      this.failedUrl.set(null);
      this.selectedFile.set(null);
      this.message.set('Đã cập nhật ảnh đại diện.');
    });
  }

  private run(action: 'load' | 'save' | 'avatar', request: Observable<AuthUser>, apply: (user: AuthUser) => void): void {
    if (this.busy()) return;
    const version = this.auth.sessionVersion;
    this.busy.set(action);
    this.error.set('');
    this.message.set('');
    request.pipe(takeUntilDestroyed(this.destroy), finalize(() => this.busy.set(null))).subscribe({
      next: (user) => {
        if (version !== this.auth.sessionVersion) return;
        this.profile.set(user);
        this.auth.updateProfile(user, version);
        apply(user);
      },
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 413) {
          this.error.set('Ảnh đại diện vượt quá 2 MB.');
        } else if (error instanceof HttpErrorResponse && typeof error.error?.detail === 'string') {
          this.error.set(error.error.detail);
        } else {
          this.error.set(action === 'avatar'
            ? 'Chưa tải được ảnh đại diện. Ảnh đã chọn vẫn có thể gửi lại.'
            : 'Chưa xử lý được hồ sơ. Vui lòng thử lại.');
        }
      },
    });
  }

  private formValues(user: AuthUser) { return { fullName: user.fullName, phoneNumber: user.phoneNumber }; }
}
