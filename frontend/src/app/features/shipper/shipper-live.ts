import { Injectable } from '@angular/core';
import { OrderLiveConnection } from '../../core/services/signalr';

@Injectable()
export class ShipperLive extends OrderLiveConnection {
  constructor() { super('Shipper', 'OrderAssigned'); }
}
