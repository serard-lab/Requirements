export class StockReleased {
  readonly orderId: string;

  constructor(orderId: string) {
    this.orderId = orderId;
  }
}
