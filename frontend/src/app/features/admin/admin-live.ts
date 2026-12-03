import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { firstValueFrom, Subject } from 'rxjs';
import { Auth } from '../../core/services/auth';

interface NewOrder { orderId: number; orderCode: string; }

@Injectable()
export class AdminLive {
  private readonly auth = inject(Auth);
  private connection: HubConnection | null = null;
  private readonly incoming = new Subject<void>();
  readonly events = this.incoming.asObservable();
  readonly toast = signal<NewOrder | null>(null);
  readonly status = signal<'offline' | 'connecting' | 'online'>('offline');

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      const connection = this.connection;
      this.connection = null;
      this.incoming.complete();
      void connection?.stop().catch(() => undefined);
    });
  }

  async connect(): Promise<void> {
    if (this.status() === 'connecting' || this.auth.user()?.role !== 'Admin') return;
    const connection = this.connection ??= this.buildConnection();
    if (connection.state !== HubConnectionState.Disconnected) return;
    this.status.set('connecting');
    try {
      await connection.start();
      if (this.connection === connection) this.status.set('online');
    } catch {
      if (this.connection === connection) this.status.set('offline');
    }
  }

  private buildConnection(): HubConnection {
    const version = this.auth.sessionVersion;
    const connection = new HubConnectionBuilder().withUrl('/orderHub', {
      accessTokenFactory: async () => {
        const token = this.auth.accessToken();
        const expiration = this.auth.accessTokenExpiresAt();
        if (!token || this.auth.sessionVersion !== version) return '';
        if (expiration && Date.parse(expiration) <= Date.now() + 3000) {
          return firstValueFrom(this.auth.refreshAfterUnauthorized(token, version));
        }
        return token;
      },
    }).withAutomaticReconnect().configureLogging(LogLevel.None).build();
    connection.on('ReceiveNewOrder', (event: NewOrder) => {
      this.toast.set(event);
      this.incoming.next();
    });
    connection.onclose(() => this.status.set('offline'));
    connection.onreconnecting(() => this.status.set('connecting'));
    connection.onreconnected(() => {
      this.status.set('online');
      // Dashboard và bảng đơn tải lại sau khi kết nối bị gián đoạn.
      this.incoming.next();
    });
    return connection;
  }
}
