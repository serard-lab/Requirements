# Result

Immutable results that replace exceptions and `null` with explicit success and failure values. The C# product is the
FrenchExDev library, and the specification describes it for every language.

| Folder | Content |
| --- | --- |
| [Result.CSharp](Result.CSharp) | The C# projects, in two folders. [Result.CSharp](Result.CSharp/Result.CSharp) is the product: `IResult`, `Result`, `Result<T>`, `Result<T, TError>` and their extension methods. Version 0.2.0. |
| [Result.CSharp.Tests](Result.CSharp/Result.CSharp.Tests) | The reference's xUnit and CsCheck tests. They show that the copy behaves as the reference. |
| [Result.Rac](Result.Rac) | The specification: 8 requirements, 11 features and 37 criteria, and the names that the other languages use. |
| [Result.Rust](Result.Rust) | The product in Rust, the crate `result`, written from the C# product and checked by the 37 criteria. Version 0.2.0, published to `Registries/.cargo` with `rac publish`. |
| [Result.Rust.breakages.json](Result.Rust.breakages.json) | Deliberate breakages of Result.Rust, and the criteria that must catch each. `./scripts/Test-Breakage.ps1 -Example examples/Result/Result.Rust` runs them. |
| [Result.TypeScript](Result.TypeScript) | The product in TypeScript, the npm package `@rac-local/result`, written from the C# product and checked by the 37 criteria. Version 0.2.0, published to `Registries/.npm` with `rac publish`. |
| [Result.TypeScript.breakages.json](Result.TypeScript.breakages.json) | Deliberate breakages of Result.TypeScript, and the criteria that must catch each. |
| [Result.Python](Result.Python) | The product in Python, the package `result`, written from the C# product and checked by the 37 criteria. Version 0.2.0, published to `Registries/.pypi` with `rac publish`. |
| [Result.Python.breakages.json](Result.Python.breakages.json) | Deliberate breakages of Result.Python, and the criteria that must catch each. |
| [Result.PHP](Result.PHP) | The product in PHP, the Composer package `rac-local/result`, written from the C# product and checked by the 37 criteria. Version 0.2.0, published to `Registries/.composer` with `rac publish`. |
| [Result.PHP.breakages.json](Result.PHP.breakages.json) | Deliberate breakages of Result.PHP, and the criteria that must catch each. |
| [Result.PowerShell](Result.PowerShell) | The product in PowerShell, the module `Result`, whose types are the C# product's, compiled by the module, and checked by the 37 criteria. Version 0.2.0, published to `Registries/.powershell` with `rac publish`. |
| [Result.PowerShell.breakages.json](Result.PowerShell.breakages.json) | Deliberate breakages of Result.PowerShell, and the criteria that must catch each. |

## In Rust

The crate keeps the C# names, as `Specification.Names` gives them: `ValidatedResult<T>`, `TypedResult<T, E>` and
`ValidationError`. Where C# has what Rust lacks:

- An exception is a panic. `Result::from_try` catches the panic whose payload is the given error type, with
  `catch_unwind`, and lets the others go on. `value_or_throw` panics with the message of the C# exception.
- A `Task` of a result is a `PendingValidatedResult` or a `PendingTypedResult`: a boxed future with the `*_async`
  methods, which `.await` reads. Their callbacks are `'static`, because the future keeps them.
- `Combine` for 2 to 7 results is `combine2` to `combine7`.

To publish it again, run `rac publish --workspace examples/Result/Result.Rust`.

## In TypeScript

The package keeps the same names as the crate. Where C# has what TypeScript lacks:

- `Then` is `then_`. An object with a `then` method is a thenable, which `await` would unwrap.
- A `Task` of a result is a `PendingValidatedResult` or a `PendingTypedResult`. Each is a `PromiseLike` with the
  `*Async` methods, so `await` gives the result.
- An exception is an `Error`. TypeScript erases type parameters, so `Result.fromTry` and `fromTryAsync` take the
  error class as their first argument. They catch the errors that are an instance of it, and throw the others again.
  `valueOrThrow` throws with the message of the C# exception.
- TypeScript has no value equality, so every type has an `equals` method, as C#'s `Equals`, and `TypedResult` has a
  `hashCode`. `Result.success()` and `Result.failure()` return one instance each, so `===` and a `Set` see equal
  results as one. The tests compare with `equals`, never with Vitest's `toEqual`, which ignores `#private` fields.
- `Combine` for 2 to 7 results is `combine2` to `combine7`.

To publish it again, run `rac publish --workspace examples/Result/Result.TypeScript`.

## In Python

The package keeps the same names as the crate, in snake case. Where C# has what Python lacks:

- `Match` is `match_`, because `match` is a soft keyword. `With` and the other names stay as they are.
- Every type is a frozen dataclass whose fields are private, behind read-only properties. A field named `is_success`
  would take `IResult`'s property as its default value. So `==` and `hash` compare results by value, as C#'s records.
- A `Task` of a result is a `PendingValidatedResult` or a `PendingTypedResult`: an `Awaitable` with the `*_async`
  methods. It runs its source as an asyncio task once, so it can be awaited several times, as a C# `Task`.
- A result and its pending result use each other. Python 3.15's lazy imports (`lazy from .x import Y`) break the
  cycle, and the Python transformer writes them for the modules that import each other.
- An exception is an `Exception`. `InvalidOperationException` is a `RuntimeError`, which `value_or_throw` raises with
  the message of the C# exception. Python checks no type argument, so `Result.from_try` and `from_try_async` take the
  error class as their first argument, and catch only the errors of that class.
- `Combine` for 2 to 7 results is `combine2` to `combine7`.

To publish it again, run `rac publish --workspace examples/Result/Result.Python`.

## In PHP

The package keeps the same names as the crate, in camel case, under the namespace `Result`. PHP 8.5 allows `match`
and `then` as method names. Where C# has what PHP lacks:

- PHP has no generics. The types are PHPStan templates, checked at `--level max`. A result is
  `@template-covariant`, so `failure()`, which returns `ValidatedResult<never>`, fits any result. The methods that take
  the value type as input, such as `recover` and `valueOrDefault`, declare a template of their own and widen the result
  to `TResult|TRecovered`.
- Every type is a `final readonly class`, and the `with*` methods use PHP 8.5's `clone($this, [...])`. PHP's `==`
  compares objects property by property, so it compares results by value, as C#'s records.
- A `Task` is an amphp v3 `Future`, which can be awaited several times, as a C# `Task`. A `Task` of a result is a
  `PendingValidatedResult` or a `PendingTypedResult`, which wraps a `Future` and has the `*Async` methods. `async()`
  runs each step in a fiber.
- An exception is a `\Throwable`. `InvalidOperationException` is a `\LogicException`, which `valueOrThrow` throws with
  the message of the C# exception. PHP checks no type argument, so `Result::fromTry` and `fromTryAsync` take the
  error class as their first argument, and catch only the errors of that class.
- `Combine` for 2 to 7 results is `combine2` to `combine7`.

To publish it again, run `rac publish --workspace examples/Result/Result.PHP`.

## In PowerShell

PowerShell compiles C# with `Add-Type`, and a PowerShell class can declare neither generics, records nor interfaces.
So every type of the module is C#, in its `Types` folder, under the namespace `Result.PowerShell`, and keeps the C#
names: `Result<T>` is `[Result.PowerShell.Result[int]]`. `Result.Types.psm1` compiles the folder once per change, in
a cache per user, and loads it. Where C# has what PowerShell lacks:

- PowerShell calls no extension method, so they are methods of the type that they extend. A `Task` of a result is a
  `PendingValidatedResult` or a `PendingTypedResult`, with the methods of the `Task<Result<…>>` extensions. `Await()`
  waits for its result, and C# can `await` it.
- PowerShell takes the type arguments of a generic method as literals, such as `$result.Map[string]({ ... })`, or
  infers them from a typed delegate. A script block alone gives it no type, so the two `MapAsync` and `BindAsync` of a
  pending result, and the two `Ensure`, which differ only by their callback, need a typed one.
- A script block that throws reaches C# inside a `RuntimeException` of PowerShell. `FromTry` and `FromTryAsync` look
  for the expected exception inside it too. An exception of a method reaches PowerShell inside a
  `MethodInvocationException`, so the tests read the C# exception as the inner one.
- A script block needs a runspace, which the threads of the thread pool have not. A callback runs on the thread that
  completes the task it follows: the tests complete their tasks on their own thread, and read concurrently with
  `ForEach-Object -Parallel`, where each thread has a runspace.

To publish it again, run `rac publish --workspace examples/Result/Result.PowerShell`.

## Where the product comes from

`Result.CSharp` and `Result.CSharp.Tests` copy `Net/FrenchExDev/Result` of
[FrenchExDev/FrenchExDev](https://github.com/FrenchExDev/FrenchExDev/tree/1cac1bd8ceb1ecb88d30b181e59839f4d960a4dc/Net/FrenchExDev/Result),
at commit `1cac1bd8ceb1ecb88d30b181e59839f4d960a4dc` of the `develop` branch. The copy renames the namespace
`FrenchExDev.Net.Result` to `Result.CSharp` and changes nothing else. The project files are this repository's own.

To copy a later version, download it, then copy it over the product and its tests:

```powershell
./scripts/Save-GitHubFolder.ps1 -Repository FrenchExDev/FrenchExDev -Ref <commit> -Folder Net/FrenchExDev/Result -Destination .claude_tmp/reference/Result
./scripts/Copy-SourceTree.ps1 -Source .claude_tmp/reference/Result/src/FrenchExDev.Net.Result -Destination examples/Result/Result.CSharp/Result.CSharp -Include *.cs -Replace ([ordered]@{ 'FrenchExDev.Net.Result' = 'Result.CSharp' })
./scripts/Copy-SourceTree.ps1 -Source .claude_tmp/reference/Result/test/FrenchExDev.Net.Result.Tests -Destination examples/Result/Result.CSharp/Result.CSharp.Tests -Include *.cs -Replace ([ordered]@{ 'FrenchExDev.Net.Result' = 'Result.CSharp' })
```

Then update the commit above, run `./scripts/Test-Solution.ps1`, and run the criteria with RaC.Checks, as the
[README](../../README.md) shows.

## Names in the other languages

Three C# types are named `Result`, and differ only in their type parameters. [Result.Names.cs](Result.Rac/Result.Names.cs)
gives them the names that the other languages use: `Result<T>` is `ValidatedResult` and `Result<T, TError>` is
`TypedResult`. DataAnnotations' `ValidationResult` belongs to .NET, so Result declares a type for it, `ValidationError`.
Builder's specification compiles the same file, so both agree.

Most languages have no overloads either, so the file also names the overloads that would clash:

- `Combine` for 2 to 7 results becomes `Combine2` to `Combine7`.
- `Ensure` with an error made from the value becomes `EnsureFromValue`.
- On a pending result, `MapAsync` and `BindAsync` with an async mapper or binder become `MapAwaitAsync` and
  `BindAwaitAsync`.

An extension method becomes a method of the type that it extends, and one on a `Task<Result<…>>` a method of the
pending result. So `Map` on `Result<T>` and `Map` on `Result<T, TError>` do not clash. `rac model --spec
examples/Result/Result.Rac` shows the whole model, with the C# names where they differ.
