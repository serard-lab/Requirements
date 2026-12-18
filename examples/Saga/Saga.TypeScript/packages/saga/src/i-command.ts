import { ReleaseStock } from "./release-stock.ts";
import { RequestPayment } from "./request-payment.ts";
import { ReserveStock } from "./reserve-stock.ts";

export type ICommand = ReleaseStock | RequestPayment | ReserveStock;
