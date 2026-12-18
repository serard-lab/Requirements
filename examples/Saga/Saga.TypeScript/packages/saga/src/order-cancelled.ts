export class OrderCancelled {
  readonly orderId: string;

  constructor(orderId: string) {
    this.orderId = orderId;
  }
}
