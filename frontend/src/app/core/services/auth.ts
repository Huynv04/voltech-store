import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpContext, HttpContextToken, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { catchError, finalize, map, Observable, of, shareReplay, tap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthSession, AuthUser, LoginRequest, RegisterRequest } from './auth.models';

const SESSION_KEY = 'volttech.auth.session';
export const SKIP_AUTH = new HttpContextToken(() => false);

@Injectable({
  providedIn: 'root',
})
export class Auth {
  private readonly http = inject(HttpClient);
  private readonly document = inject(DOCUMENT);
  private readonly session = signal<AuthSession | null>(this.readSession());
  private version = 0;
  private refreshInFlight?: { version: number; request: Observable<string> };
  private readonly api = `${environment.apiBaseUrl}/auth`;

  readonly user = computed(() => this.session()?.user ?? null);
  readonly accessToken = computed(() => this.session()?.accessToken ?? null);
  readonly accessTokenExpiresAt = computed(() => this.session()?.expiresAt ?? null);

  get sessionVersion(): number {
    return this.version;
  }

  updateProfile(user: AuthUser, version: number): void {
    const session = this.session();
    if (version !== this.version || session?.user.id !== user.id) return;
    const { fullName, phoneNumber, avatarUrl } = user;
    this.saveSession({ ...session, user: { ...session.user, fullName, phoneNumber, avatarUrl } });
  }

  login(request: LoginRequest): Observable<AuthSession> {
    return this.startSession('login', request);
  }

  register(request: RegisterRequest): Observable<AuthSession> {
    return this.startSession('register', request);
  }

  logout(): Observable<void> {
    const version = this.version;
    const clear = () => this.clearSession(version);
    return this.http.post<void>(`${this.api}/logout`, {}).pipe(
      tap({ next: clear, error: clear, unsubscribe: clear }),
    );
  }

  refreshAfterUnauthorized(tokenUsed: string, version: number): Observable<string> {
    const current = this.session();
    if (!current || version !== this.version) {
      return throwError(() => new Error('Phiên đăng nhập đã thay đổi.'));
    }
    if (current.accessToken !== tokenUsed) {
      return of(current.accessToken);
    }
    if (this.refreshInFlight?.version === version) {
      return this.refreshInFlight.request;
    }

    const request = this.http
      .post<AuthSession>(`${this.api}/refresh`, { refreshToken: current.refreshToken }, this.anonymous())
      .pipe(
        map((renewed) => {
          if (this.version !== version) {
            throw new Error('Phiên đăng nhập đã thay đổi.');
          }
          this.saveSession(renewed);
          return renewed.accessToken;
        }),
        catchError((error: unknown) => {
          if (error instanceof HttpErrorResponse && (error.status === 401 || error.status === 403)) {
            this.clearSession(version);
          }
          return throwError(() => error);
        }),
        finalize(() => {
          if (this.refreshInFlight?.version === version) {
            this.refreshInFlight = undefined;
          }
        }),
        shareReplay({ bufferSize: 1, refCount: false }),
      );
    this.refreshInFlight = { version, request };
    return request;
  }

  clearSession(version: number): void {
    if (this.version === version) {
      this.version++;
      this.saveSession(null);
    }
  }

  private startSession(path: 'login' | 'register', request: LoginRequest): Observable<AuthSession> {
    return this.http.post<AuthSession>(`${this.api}/${path}`, request, this.anonymous()).pipe(
      tap((response) => {
        this.version++;
        this.saveSession(response);
      }),
    );
  }

  private anonymous(): { context: HttpContext } {
    return { context: new HttpContext().set(SKIP_AUTH, true) };
  }

  private readSession(): AuthSession | null {
    try {
      const stored = this.document.defaultView?.sessionStorage.getItem(SESSION_KEY);
      const session: Partial<AuthSession> | null = stored ? JSON.parse(stored) : null;
      if (
        session &&
        typeof session.accessToken === 'string' &&
        session.accessToken &&
        typeof session.refreshToken === 'string' &&
        session.refreshToken &&
        typeof session.expiresAt === 'string' &&
        Number.isFinite(Date.parse(session.expiresAt)) &&
        typeof session.user?.id === 'number' &&
        typeof session.user.fullName === 'string' &&
        typeof session.user.email === 'string' &&
        ['Customer', 'Admin', 'Shipper'].includes(session.user.role)
      ) {
        return session as AuthSession;
      }
    } catch {
      // Có thể dùng phiên trong bộ nhớ khi trình duyệt chặn lưu trữ.
    }
    return null;
  }

  private saveSession(session: AuthSession | null): void {
    this.session.set(session);
    try {
      const storage = this.document.defaultView?.sessionStorage;
      if (session) {
        storage?.setItem(SESSION_KEY, JSON.stringify(session));
      } else {
        storage?.removeItem(SESSION_KEY);
      }
    } catch {
      // Phiên trong bộ nhớ vẫn hoạt động.
    }
  }
}
