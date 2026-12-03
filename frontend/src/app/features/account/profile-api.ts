import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';
import { AuthUser } from '../../core/services/auth.models';

@Injectable({ providedIn: 'root' })
export class ProfileApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/users/me`;

  get() { return this.http.get<AuthUser>(this.url); }

  update(profile: { fullName?: string; phoneNumber?: string }) {
    return this.http.patch<AuthUser>(this.url, profile);
  }

  uploadAvatar(file: File) {
    const body = new FormData();
    body.append('file', file);
    return this.http.patch<AuthUser>(`${this.url}/avatar`, body);
  }
}
