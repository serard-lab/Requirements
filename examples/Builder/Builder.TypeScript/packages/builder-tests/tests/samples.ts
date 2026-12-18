import { expect } from "vitest";
import {
  TypedResult,
  ValidatedResult,
  type ValidationError,
} from "@rac-local/result";
import {
  AbstractBuilder,
  AbstractResultBuilder,
  MemberName,
  Reference,
  ValidationResult,
  VisitedObjects,
} from "@rac-local/builder";
import type { Criterion } from "@rac-local/builder-requirements";

import {
  AccountBuilder,
  LabelBuilder,
  ProductBuilder,
} from "./targets.builder.g.ts";
import { type Account, InvalidOperation, Label } from "./targets.ts";

// ---- Checks ----

/** Fails the criterion's test, with its message, when a condition is false. */
export const expectThat = (criterion: Criterion, condition: boolean): void => {
  expect(condition, criterion.failure).toBe(true);
};

/** The types that the generic checks run with. The specification names two: integers and text. */
export const kinds = ["number", "string"] as const;
export type Kind = (typeof kinds)[number];

/** A value of a kind, as Samples.Of in the specification: 42, or "value-42". */
export const sample = (kind: Kind, number = 42): number | string =>
  kind === "number" ? number : `value-${number}`;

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

/** The messages of a validation error, which joins them with "; ". */
export const messages = (error: ValidationError | undefined): string[] =>
  error?.errorMessage?.split("; ") ?? [];

export const members = (error: ValidationError | undefined): string[] => [
  ...(error?.memberNames ?? []),
];

/** The same strings, in any order: a validation does not order its members. */
export const same = (
  actual: Iterable<string>,
  ...expected: string[]
): boolean => {
  const sorted = (items: Iterable<string>) => [...items].sort().join("\n");
  return sorted(actual) === sorted(expected);
};

/** Waits, or rejects with the signal's reason when it aborts first. */
export const delay = (
  milliseconds: number,
  signal?: AbortSignal,
): Promise<void> =>
  new Promise((resolve, reject) => {
    signal?.throwIfAborted();
    const timer = setTimeout(resolve, milliseconds);
    signal?.addEventListener(
      "abort",
      () => {
        clearTimeout(timer);
        reject(signal.reason);
      },
      { once: true },
    );
  });

// ---- Builders that the criteria use ----

type Instantiate = (
  reference: Reference<string>,
  visitedObjects: VisitedObjects,
  cancellationToken?: AbortSignal,
) => Promise<ValidatedResult<Reference<string>>>;

/** A builder of strings whose hooks the criteria choose, and which records the calls to them. */
export class ProbeBuilder extends AbstractBuilder<string> {
  readonly calls: string[] = [];
  onValidate: (() => Promise<ValidatedResult<ValidationResult>>) | undefined;
  onInstantiate: Instantiate | undefined;

  get validations(): number {
    return this.calls.filter((call) => call === "validate").length;
  }

  get instantiations(): number {
    return this.calls.filter((call) => call === "instantiate").length;
  }

  protected override buildException(): Error {
    return new InvalidOperation("probe");
  }

  protected override async instantiate(
    reference: Reference<string>,
    visitedObjects: VisitedObjects,
    cancellationToken?: AbortSignal,
  ): Promise<ValidatedResult<Reference<string>>> {
    this.calls.push("instantiate");
    if (this.onInstantiate !== undefined) {
      return this.onInstantiate(reference, visitedObjects, cancellationToken);
    }
    await delay(20, cancellationToken);
    return ValidatedResult.success(reference.resolve("made"));
  }

  protected override async validateAsync(): Promise<
    ValidatedResult<ValidationResult>
  > {
    this.calls.push("validate");
    return (
      (await this.onValidate?.()) ??
      ValidatedResult.success(new ValidationResult())
    );
  }

  /** A validation that holds one error per message, all about the member name of the probe. */
  static async invalid(
    ...messages: string[]
  ): Promise<ValidatedResult<ValidationResult>> {
    const validation = new ValidationResult();
    for (const message of messages) {
      validation.addError(
        new MemberName("name", ProbeBuilder),
        new Error(message),
      );
    }
    return ValidatedResult.success(validation);
  }
}

/** A builder of strings that fails with InvalidOperation in typed mode. */
export class TypedProbeBuilder extends AbstractResultBuilder<
  string,
  InvalidOperation
> {
  readonly #errors: string[];
  instantiations = 0;

  constructor(...errors: string[]) {
    super();
    this.#errors = errors;
  }

  untypedException(validation: ValidatedResult<ValidationResult>): Error {
    return this.buildException(validation);
  }

  protected override typedBuildException(
    validationResult: ValidatedResult<ValidationResult>,
  ): InvalidOperation {
    return new InvalidOperation(
      validationResult.valueOrThrow().toValidationError().errorMessage,
    );
  }

  protected override async instantiateAsync(): Promise<
    TypedResult<string, InvalidOperation>
  > {
    this.instantiations++;
    return TypedResult.success("typed");
  }

  protected override async instantiate(
    reference: Reference<string>,
  ): Promise<ValidatedResult<Reference<string>>> {
    return ValidatedResult.success(reference.resolve("untyped"));
  }

  protected override async validateAsync(): Promise<
    ValidatedResult<ValidationResult>
  > {
    const validation = new ValidationResult();
    for (const error of this.#errors) {
      validation.addError(
        new MemberName("name", TypedProbeBuilder),
        new Error(error),
      );
    }
    return ValidatedResult.success(validation);
  }
}

/** An item of the collections, which equal items do not stand for: the lists compare items by identity. */
export class Item {
  readonly name: string;

  constructor(name: string) {
    this.name = name;
  }
}

export class ItemBuilder extends AbstractBuilder<Item> {
  #name: string | undefined;
  #invalid = false;
  instantiations = 0;

  withName(value: string): this {
    this.#name = value;
    return this;
  }

  invalid(): this {
    this.#invalid = true;
    return this;
  }

  protected override buildException(): Error {
    return new InvalidOperation("item");
  }

  protected override async instantiate(
    reference: Reference<Item>,
  ): Promise<ValidatedResult<Reference<Item>>> {
    this.instantiations++;
    return ValidatedResult.success(
      reference.resolve(new Item(this.#name ?? "default")),
    );
  }

  protected override async validateAsync(): Promise<
    ValidatedResult<ValidationResult>
  > {
    const validation = new ValidationResult();
    if (this.#invalid) {
      validation.addError(
        new MemberName("name", ItemBuilder),
        new Error("invalid item"),
      );
    }
    return ValidatedResult.success(validation);
  }
}

/** A team and its members, which refer to their team. */
export class Team {
  readonly name: string;
  readonly members: Member[] = [];

  constructor(name: string) {
    this.name = name;
  }
}

export class Member {
  readonly name: string;
  team: Team | undefined;

  constructor(name: string) {
    this.name = name;
  }
}

export class TeamBuilder extends AbstractBuilder<Team> {
  readonly #name: string;
  readonly #members: string[];

  constructor(name: string, ...members: string[]) {
    super();
    this.#name = name;
    this.#members = members;
  }

  protected override buildException(): Error {
    return new InvalidOperation("team");
  }

  protected override async instantiate(
    reference: Reference<Team>,
    visitedObjects: VisitedObjects,
    cancellationToken?: AbortSignal,
  ): Promise<ValidatedResult<Reference<Team>>> {
    const team = new Team(this.#name);
    reference.resolve(team);
    for (const member of this.#members) {
      const built = await new MemberBuilder(member, this).buildAsync(
        visitedObjects,
        cancellationToken,
      );
      if (built.isFailure)
        return ValidatedResult.failure(
          built.validationResult as ValidationError,
        );
      team.members.push(built.valueOrThrow().resolved());
    }
    return ValidatedResult.success(reference);
  }

  protected override async validateAsync(): Promise<
    ValidatedResult<ValidationResult>
  > {
    return ValidatedResult.success(new ValidationResult());
  }
}

export class MemberBuilder extends AbstractBuilder<Member> {
  readonly #name: string;
  readonly #team: TeamBuilder;

  constructor(name: string, team: TeamBuilder) {
    super();
    this.#name = name;
    this.#team = team;
  }

  protected override buildException(): Error {
    return new InvalidOperation("member");
  }

  protected override async instantiate(
    reference: Reference<Member>,
    visitedObjects: VisitedObjects,
    cancellationToken?: AbortSignal,
  ): Promise<ValidatedResult<Reference<Member>>> {
    const member = new Member(this.#name);
    reference.resolve(member);
    const built = await this.#team.buildAsync(
      visitedObjects,
      cancellationToken,
    );
    if (built.isFailure)
      return ValidatedResult.failure(built.validationResult as ValidationError);
    member.team = built.valueOrThrow().resolved();
    return ValidatedResult.success(reference);
  }

  protected override async validateAsync(): Promise<
    ValidatedResult<ValidationResult>
  > {
    return ValidatedResult.success(new ValidationResult());
  }
}

// ---- Subclasses of generated builders, as Builder.Targets.cs declares them ----

/** Makes the label with its text in capitals. */
export class UpperLabelBuilder extends LabelBuilder {
  protected override createInstance(): Label {
    const label = new Label();
    const text = this.text?.toUpperCase();
    if (text !== undefined) label.text = text;
    return label;
  }
}

/** The typed instantiation, which the generator leaves to the developer, with a hook that requires an owner. */
export class StrictAccountBuilder extends AccountBuilder {
  protected override async instantiateAsync(): Promise<
    TypedResult<Account, InvalidOperation>
  > {
    return TypedResult.success(this.createInstance());
  }

  protected override validateOwner(
    value: string | undefined,
  ): Iterable<Error> | undefined {
    return value === undefined ? [new Error("Owner is required.")] : undefined;
  }
}

/** A product builder whose hooks reject a missing name, a negative price and empty tags. */
export class StrictProductBuilder extends ProductBuilder {
  protected override validateName(
    value: string | undefined,
  ): Iterable<Error> | undefined {
    return value === undefined ? [new Error("Name is required.")] : undefined;
  }

  protected override validatePrice(
    value: number | undefined,
  ): Iterable<Error> | undefined {
    return value !== undefined && value < 0
      ? [new Error("Price is negative."), new Error("Prices start at 0.")]
      : undefined;
  }

  protected override validateTagsItem(
    item: string,
    index: number,
  ): Iterable<Error> | undefined {
    return item.length === 0
      ? [new Error(`Tag ${index} is empty.`)]
      : undefined;
  }
}
