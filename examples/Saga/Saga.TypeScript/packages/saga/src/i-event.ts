import { OrderCancelled } from "./order-cancelled.ts";
import { OrderConfirmed } from "./order-confirmed.ts";
import { OrderPlaced } from "./order-placed.ts";
import { PaymentRejected } from "./payment-rejected.ts";
import { StockReleased } from "./stock-released.ts";
import { StockReserved } from "./stock-reserved.ts";

export type IEvent =
  | OrderCancelled
  | OrderConfirmed
  | OrderPlaced
  | PaymentRejected
  | StockReleased
  | StockReserved;
