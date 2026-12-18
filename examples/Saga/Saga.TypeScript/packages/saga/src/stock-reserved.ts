export class StockReserved {
  readonly orderId: string;
  readonly eventId: string;

  constructor(orderId: string, eventId: string) {
    this.orderId = orderId;
    this.eventId = eventId;
  }
}
