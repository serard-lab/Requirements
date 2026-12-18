export class OrderConfirmed {
  readonly orderId: string;

  constructor(orderId: string) {
    this.orderId = orderId;
  }
}
