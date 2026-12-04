import { DestroyRef, inject, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { firstValueFrom, Subject } from 'rxjs';
import { Auth } from './auth';
import { environment } from '../../../environments/environment';
interface OrderNotice { orderId: number; orderCode: string; }

export class OrderLiveConnection {
  private readonly auth = inject(Auth);
  private connection: HubConnection | null = null;
  private readonly incoming = new Subject<void>();
  readonly events = this.incoming.asObservable();
  readonly toast = signal<OrderNotice | null>(null);
  readonly status = signal<'offline' | 'connecting' | 'online'>('offline');

  constructor(private readonly role: 'Admin' | 'Shipper',
    private readonly event: 'ReceiveNewOrder' | 'OrderAssigned') {
    inject(DestroyRef).onDestroy(() => {
      const connection = this.connection;
      this.connection = null;
      this.incoming.complete();
      void connection?.stop().catch(() => undefined);
    });
  }

  async connect(): Promise<void> {
    if (this.status() === 'connecting' || this.auth.user()?.role !== this.role) return;

    const reconnecting = this.connection !== null;
    const connection = this.connection ??= this.buildConnection();
    if (connection.state !== HubConnectionState.Disconnected) return;
    this.status.set('connecting');
    try {
      await connection.start();
      if (this.connection === connection) {
        this.status.set('online');
        if (reconnecting) this.incoming.next();
      }
    } catch {
      if (this.connection === connection) this.status.set('offline');
    }
  }

  private buildConnection(): HubConnection {
    const hubUrl = environment.apiBaseUrl.replace(/\/api\/?$/, '/orderHub');
    const version = this.auth.sessionVersion;
    const connection = new HubConnectionBuilder().withUrl(hubUrl, {
      accessTokenFactory: async () => {
        const token = this.auth.accessToken();
        const expiration = this.auth.accessTokenExpiresAt();
        if (!token || this.auth.sessionVersion !== version) return '';
        return expiration && Date.parse(expiration) <= Date.now() + 3000
          ? firstValueFrom(this.auth.refreshAfterUnauthorized(token, version))
          : token;
      },
    }).withAutomaticReconnect().configureLogging(LogLevel.None).build();
    connection.on(this.event, (notice: OrderNotice) => {
      this.toast.set(notice);
      this.incoming.next();
    });
    connection.onclose(() => this.status.set('offline'));
    connection.onreconnecting(() => this.status.set('connecting'));
    connection.onreconnected(() => {
      this.status.set('online');
      this.incoming.next();
    });
    return connection;
  }
}
