export class RequestPayment {
  readonly orderId: string;
  readonly attempt: number;

  constructor(orderId: string, attempt: number) {
    this.orderId = orderId;
    this.attempt = attempt;
  }
}
