# Saga

An order saga: it reserves stock when an order is placed, requests payment, retries a rejected payment once when the
retry switch is on, and releases the stock, then cancels the order, after the last rejection. It is this repository's
own example, where Result and Builder copy outside libraries.

| Folder | Content |
| --- | --- |
| [Saga.CSharp](Saga.CSharp) | The product: `OrderSaga`, its messages and `OrderContext`. Version 0.1.0. |
| [Saga.Rac](Saga.Rac) | The specification: 12 requirements, 3 features and 11 criteria. [Saga.Tests](../../tests/Saga.Tests) holds MSTest checks of the same product, which RaC.Checks runs with generated cases. |
| [Saga.Rust](Saga.Rust) | The product in Rust, the crate `saga`, written from the C# product and checked by the criteria. Version 0.1.0, published to `Registries/.cargo` with `rac publish`. |
| [Saga.Rust.breakages.json](Saga.Rust.breakages.json) | Deliberate breakages of Saga.Rust, and the criteria that must catch each. `./scripts/Test-Breakage.ps1 -Example examples/Saga/Saga.Rust` runs them. |
| [Saga.TypeScript](Saga.TypeScript) | The product in TypeScript, the npm package `@rac-local/saga`, written from the C# product and checked by the criteria. Version 0.1.0, published to `Registries/.npm` with `rac publish`. |
| [Saga.TypeScript.breakages.json](Saga.TypeScript.breakages.json) | Deliberate breakages of Saga.TypeScript, and the criteria that must catch each. |
| [Saga.Python](Saga.Python) | The product in Python, the package `saga`, written from the C# product and checked by the criteria. Version 0.1.0, published to `Registries/.pypi` with `rac publish`. |
| [Saga.Python.breakages.json](Saga.Python.breakages.json) | Deliberate breakages of Saga.Python, and the criteria that must catch each. |
| [Saga.PHP](Saga.PHP) | The product in PHP, the Composer package `rac-local/saga`, written from the C# product and checked by the criteria. Version 0.1.0, published to `Registries/.composer` with `rac publish`. |
| [Saga.PHP.breakages.json](Saga.PHP.breakages.json) | Deliberate breakages of Saga.PHP, and the criteria that must catch each. |
| [Saga.PowerShell](Saga.PowerShell) | The product in PowerShell, the module `Saga`, written from the C# product and checked by the criteria. Version 0.1.0, published to `Registries/.powershell` with `rac publish`. |
| [Saga.PowerShell.breakages.json](Saga.PowerShell.breakages.json) | Deliberate breakages of Saga.PowerShell, and the criteria that must catch each. |

## Scopes and pending criteria

The specification runs each check in two scopes: with the retry switch off, `direct`, and on, `retry`. A check of
the retry feature, which the switch controls, runs only where the switch is on. A check that names a state of the
switch, with `IWhenEnabled` or `IWhenDisabled`, runs only in that state. The other checks run in both. The tests of
every language follow the same rule, with the switch as a parameter of the saga that they create.

Four criteria are not checks that a test can make. Two measure the time to release the stock, which needs the
reference environment, and two are planned checks, whose harness does not exist yet. C# reports them as pending
obligations. The other languages skip their tests, with the missing capability as the reason, so they neither pass
nor fail.

## In Rust

The crate keeps the C# names, in snake case. Where C# has what Rust lacks:

- The memberless interfaces `IMessage`, `IEvent` and `ICommand` are enums with one variant per type that implements
  them, and a `From` for each. `Handle` takes an `&IEvent` and returns an `Option<IMessage>`, and its `switch` with
  guards is a `match` with guards.
- The second constructor is `with_order_id_and_retry_enabled`.
- A pending criterion's test is `#[ignore]`, with the missing capability as the reason. cargo-nextest skips it.

To publish it again, run `rac publish --workspace examples/Saga/Saga.Rust`.

## In TypeScript

The package keeps the C# names. Where C# has what TypeScript lacks:

- The memberless interfaces `IMessage`, `IEvent` and `ICommand` are unions of the classes that implement them.
- TypeScript compares types by their shape, and several messages have the same one: `ReserveStock`, `ReleaseStock`,
  `StockReleased` and `OrderCancelled` each hold only an `orderId`. So `handle` tells them apart with `instanceof`, as
  C#'s `switch` does by type, and the tests check an answer's class as well as its fields, as C#'s positional pattern
  `is ReserveStock("O42")` does.
- The state of the saga is in `#private` fields.
- A pending criterion's test is `test.skip`, with the missing capability in a comment, because Vitest takes no reason.

To publish it again, run `rac publish --workspace examples/Saga/Saga.TypeScript`.

## In Python

The package keeps the C# names, in snake case. Where C# has what Python lacks:

- The memberless interfaces `IMessage`, `IEvent` and `ICommand` are `type` aliases for unions of the classes that
  implement them, which mypy checks.
- The messages and `OrderContext` are frozen dataclasses. Their `==` compares the class as well as the fields, so the
  tests compare an answer with the message they expect, as C#'s records do.
- `handle` is a `match` whose class patterns, such as `case OrderPlaced() if ...`, play the part of C#'s `switch` by
  type with guards.
- The second constructor is the class method `with_order_id_and_retry_enabled`, and the state of the saga is in
  attributes whose names begin with an underscore.
- A pending criterion's test is marked `@pytest.mark.skip`, with the missing capability as the reason.

To publish it again, run `rac publish --workspace examples/Saga/Saga.Python`.

## In PHP

The package keeps the C# names, under the namespace `Saga`. Where C# has what PHP lacks:

- The memberless interfaces `IMessage`, `IEvent` and `ICommand` stay interfaces, which the messages implement.
- The messages and `OrderContext` are `final readonly` classes with promoted properties. `==` compares the class of
  two objects as well as their properties, so the tests compare an answer with the message they expect, as C#'s
  records do.
- `handle`'s `switch` by type with guards is a chain of `instanceof` tests. A `match` arm holds only an expression,
  and each case changes the state of the saga before it answers.
- The second constructor is the static method `withOrderIdAndRetryEnabled`.
- A pending criterion's test calls `markTestSkipped`, with the missing capability as the reason.

To publish it again, run `rac publish --workspace examples/Saga/Saga.PHP`.

## In PowerShell

The module keeps the C# names. PowerShell compiles C# with `Add-Type`, so a type that a PowerShell class cannot
declare stays C#, and `rac scaffold` writes it in the module's `Types` folder, under the namespace `Saga.PowerShell`.
`Saga.Types.psm1` compiles that folder once per change, and loads it before the module's PowerShell.

- The messages, their interfaces and `OrderContext` are C#: PowerShell has neither interfaces nor records. Records
  compare by value, so the tests compare an answer with the message they expect with `Should -Be`, as C# does.
- `OrderSaga` is a PowerShell class, in `Saga.psm1`. `Handle`'s `switch` by type with guards is a PowerShell `switch`
  whose cases are script blocks: each tests the type with `-is`, then the guards, and `return` leaves the method. The
  order IDs are compared with `-ceq`, because `-eq` ignores case where C#'s `==` does not.
- The second constructor is an overload. PowerShell cannot chain constructors, so both call a hidden `Init`. The state
  of the saga is in `hidden` properties.
- The tests name the C# types in full, such as `[Saga.PowerShell.OrderPlaced]`, because a `using namespace` does not
  reach Pester's `It` blocks. Their shared samples are in `tests/Samples.ps1`, which each test dot-sources.
- A pending criterion's test calls `Set-ItResult -Skipped`, with the missing capability as the reason.

To publish it again, run `rac publish --workspace examples/Saga/Saga.PowerShell`.
