import type { IEvent } from "./i-event.ts";
import type { IMessage } from "./i-message.ts";
import { OrderCancelled } from "./order-cancelled.ts";
import { OrderContext } from "./order-context.ts";
import { OrderPlaced } from "./order-placed.ts";
import { PaymentRejected } from "./payment-rejected.ts";
import { ReleaseStock } from "./release-stock.ts";
import { RequestPayment } from "./request-payment.ts";
import { ReserveStock } from "./reserve-stock.ts";
import { StockReleased } from "./stock-released.ts";
import { StockReserved } from "./stock-reserved.ts";

/**
 * A single in-memory order session. The caller serializes delivery for each
 * order.
 *
 * TypeScript compares types by their shape, and several messages have the
 * same one, such as ReserveStock and StockReleased. So `handle` tells them
 * apart with `instanceof`, as C#'s `switch` does by type.
 */
export class OrderSaga {
  readonly #context: OrderContext;
  #reserved = false;
  #attempt = 0;
  #releasing = false;
  #cancelled = false;

  constructor(context: OrderContext) {
    this.#context = context;
  }

  static withOrderIdAndRetryEnabled(
    orderId: string,
    retryEnabled: boolean,
  ): OrderSaga {
    return new OrderSaga(new OrderContext(orderId, retryEnabled));
  }

  /**
   * SAGA:OP-HANDLE
   *
   * The message that the event calls for, or undefined when the event
   * concerns another order, comes again or comes too late.
   */
  handle(message: IEvent): IMessage | undefined {
    const orderId = this.#context.orderId;
    if (
      message instanceof OrderPlaced &&
      message.orderId === orderId &&
      !this.#reserved
    ) {
      this.#reserved = true;
      return new ReserveStock(orderId);
    }
    if (
      message instanceof StockReserved &&
      message.orderId === orderId &&
      this.#reserved &&
      this.#attempt === 0
    ) {
      this.#attempt = 1;
      return new RequestPayment(orderId, this.#attempt);
    }
    if (
      message instanceof PaymentRejected &&
      message.orderId === orderId &&
      this.#attempt > 0 &&
      message.attempt === this.#attempt &&
      !this.#releasing
    ) {
      if (this.#context.paymentRetry && this.#attempt === 1) {
        this.#attempt += 1;
        return new RequestPayment(orderId, this.#attempt);
      }
      this.#releasing = true;
      return new ReleaseStock(orderId);
    }
    if (
      message instanceof StockReleased &&
      message.orderId === orderId &&
      this.#releasing &&
      !this.#cancelled
    ) {
      this.#cancelled = true;
      return new OrderCancelled(orderId);
    }
    return undefined;
  }
}
