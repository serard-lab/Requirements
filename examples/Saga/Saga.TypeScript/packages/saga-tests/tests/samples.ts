import { expect } from "vitest";
import {
  OrderContext,
  OrderPlaced,
  OrderSaga,
  StockReserved,
  type IMessage,
} from "@rac-local/saga";
import type { Criterion } from "@rac-local/saga-requirements";

/** The order of every check. */
export const order = "O42";

/**
 * The scopes of the specification: the retry switch off, "direct", and on,
 * "retry". A check of a feature that the switch controls, or that requires one
 * of its states, runs in the scopes where it applies.
 */
export const scopes = [false, true] as const;

/** A new saga for the order, with the retry switch of the scope. */
export const create = (retry: boolean): OrderSaga =>
  new OrderSaga(new OrderContext(order, retry));

/** A saga whose stock is reserved, and which waits for its first payment. */
export const awaitingPayment = (retry: boolean): OrderSaga => {
  const saga = create(retry);
  saga.handle(new OrderPlaced(order, "E1"));
  saga.handle(new StockReserved(order, "E2"));
  return saga;
};

/**
 * Whether a message is of the expected class, with the same fields, as C#'s
 * positional pattern `is ReserveStock("O42")`. TypeScript compares types by
 * their shape, and ReserveStock and StockReleased have the same one, so the
 * class must match too.
 */
export const is = (actual: IMessage | undefined, expected: IMessage): boolean =>
  actual instanceof expected.constructor &&
  Object.entries(expected).every(
    ([key, value]) =>
      (actual as unknown as Record<string, unknown>)[key] === value,
  );

/** Fails the criterion's test, with its message, when a condition is false. */
export const expectThat = (criterion: Criterion, condition: boolean): void => {
  expect(condition, criterion.failure).toBe(true);
};
