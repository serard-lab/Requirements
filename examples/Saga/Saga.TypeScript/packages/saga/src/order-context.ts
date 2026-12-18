export class OrderContext {
  readonly orderId: string;
  readonly paymentRetry: boolean;

  constructor(orderId: string, paymentRetry: boolean) {
    this.orderId = orderId;
    this.paymentRetry = paymentRetry;
  }
}
