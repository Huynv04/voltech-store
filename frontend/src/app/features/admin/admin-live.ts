import { Injectable } from '@angular/core';
import { OrderLiveConnection } from '../../core/services/signalr';

@Injectable()
export class AdminLive extends OrderLiveConnection {
  constructor() { super('Admin', 'ReceiveNewOrder'); }
}
