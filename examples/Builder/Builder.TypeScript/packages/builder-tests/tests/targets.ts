// Classes marked as builders, as Builder.Targets.cs declares them. builder-gen writes a builder for each in
// targets.builder.g.ts, named after it, such as ProductBuilder. Their properties may be undefined, because a builder
// may leave any of them unset.

/** C#'s InvalidOperationException, the error of the typed builders. */
export class InvalidOperation extends Error {}

/**
 * Instantiated with a constructor without arguments, then its properties: the default.
 * @builder
 */
export class Product {
  name?: string;
  price?: number;
  tags?: string[];
  scores?: Map<string, number>;
}

/**
 * An item of an order, which has a generated builder of its own.
 * @builder
 */
export class OrderLine {
  sku?: string;
  quantity?: number;
}

/**
 * Collections of a class marked as a builder: the generated builder builds their items.
 * @builder
 */
export class Order {
  lines?: OrderLine[];
  extras?: Map<string, OrderLine>;
}

/**
 * Instantiated with its constructor, which takes the properties in their order.
 * @builder instantiation=ctor
 */
export class Point {
  x: number | undefined;
  y: number | undefined;
  readonly madeByConstructor: boolean = true;

  constructor(x: number | undefined, y: number | undefined) {
    this.x = x;
    this.y = y;
  }
}

/**
 * Instantiated with its factory, which takes the properties in their order.
 * @builder instantiation=factory:of
 */
export class Money {
  amount: number | undefined;
  currency: string | undefined;
  #madeByFactory = false;

  private constructor(
    amount: number | undefined,
    currency: string | undefined,
  ) {
    this.amount = amount;
    this.currency = currency;
  }

  get madeByFactory(): boolean {
    return this.#madeByFactory;
  }

  static of(amount: number | undefined, currency: string | undefined): Money {
    const money = new Money(amount, currency);
    money.#madeByFactory = true;
    return money;
  }
}

/**
 * Instantiated by a subclass of its builder.
 * @builder instantiation=custom
 */
export class Label {
  text?: string;
}

/**
 * Built in typed mode: a failure is an InvalidOperation.
 * @builder exception=InvalidOperation
 */
export class Account {
  owner?: string;
}
