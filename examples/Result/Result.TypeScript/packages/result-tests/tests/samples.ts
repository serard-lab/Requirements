import { expect } from "vitest";
import { ValidatedResult, ValidationError } from "@rac-local/result";
import type { Criterion } from "@rac-local/result-requirements";

/**
 * The types that the generic checks run with. The specification names two:
 * integers and text.
 */
export const kinds = ["number", "string"] as const;
export type Kind = (typeof kinds)[number];
export type Sample = number | string;

/** A value of a kind, as Samples.Of in the specification: 42, or "value-42". */
export const sample = (kind: Kind, number = 42): Sample =>
  kind === "number" ? number : `value-${number}`;

type Kinds<
  N extends number,
  Chosen extends Kind[] = [],
> = Chosen["length"] extends N ? Chosen : Kinds<N, [...Chosen, Kind]>;

/**
 * Calls a check with every combination of kinds, one per type parameter, as
 * the specification's [Domain] does. Types are erased at run time, so a check
 * counts only the type parameters whose values it makes.
 */
export const withEverySample = async <N extends number>(
  count: N,
  check: (...kinds: Kinds<N>) => void | Promise<void>,
): Promise<void> => {
  const visit = async (chosen: Kind[]): Promise<void> => {
    if (chosen.length === count) await check(...(chosen as Kinds<N>));
    else for (const kind of kinds) await visit([...chosen, kind]);
  };
  await visit([]);
};

/** Fails the criterion's test, with its message, when a condition is false. */
export const expectThat = (criterion: Criterion, condition: boolean): void => {
  expect(condition, criterion.failure).toBe(true);
};

/** A validation error: "error-1" about Member1. */
export const error = (number = 1): ValidationError =>
  new ValidationError(`error-${number}`, [`Member${number}`]);

/** The length of a value's text, which the specification's mappers use: x.ToString().Length. */
export const length = (value: unknown): number => String(value).length;

/** Validation errors compare by their message and their members, in order. */
export const sameErrors = (
  left: readonly ValidationError[],
  right: readonly ValidationError[],
): boolean =>
  left.length === right.length &&
  left.every((item, index) => item.equals(right[index]!));

/**
 * Two validated results with the same state, value or errors, as the
 * specification's Samples.Same.
 */
export const same = <T>(
  left: ValidatedResult<T>,
  right: ValidatedResult<T>,
): boolean =>
  left.isSuccess === right.isSuccess &&
  (left.isSuccess
    ? Object.is(left.value, right.value)
    : sameErrors(left.validationResults, right.validationResults));

/** What an action throws, or undefined when it returns. */
export const thrown = (action: () => unknown): unknown => {
  try {
    action();
    return undefined;
  } catch (caught) {
    return caught;
  }
};

/** What a promise rejects with, or undefined when it fulfils. */
export const rejected = async (
  action: () => Promise<unknown>,
): Promise<unknown> => {
  try {
    await action();
    return undefined;
  } catch (caught) {
    return caught;
  }
};

/** C#'s InvalidOperationException, the error that the FromTry checks expect. */
export class InvalidOperationError extends Error {}

/** C#'s ObjectDisposedException, a subclass of the expected error. */
export class ObjectDisposedError extends InvalidOperationError {}

/** C#'s ArgumentException, an error that the FromTry checks do not expect. */
export class ArgumentError extends Error {}
