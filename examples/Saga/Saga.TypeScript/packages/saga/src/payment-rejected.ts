export class PaymentRejected {
  readonly orderId: string;
  readonly eventId: string;
  readonly attempt: number;

  constructor(orderId: string, eventId: string, attempt: number) {
    this.orderId = orderId;
    this.eventId = eventId;
    this.attempt = attempt;
  }
}
