# Builder

Asynchronous object construction, with validation before construction and safe handling of circular object graphs. The
C# product is the FrenchExDev library, and the specification describes it for every language.

| Folder | Content |
| --- | --- |
| [Builder.CSharp](Builder.CSharp) | The C# projects, in three folders. [Builder.CSharp](Builder.CSharp/Builder.CSharp) is the product: `Reference<T>`, `VisitedObjects`, `ValidationResult`, the builders and the collection builders, and the `[Builder]` attribute. Version 0.2.0. It takes Result.CSharp as a package from `Registries/.nuget`. |
| [Builder.CSharp.Generator](Builder.CSharp/Builder.CSharp.Generator) | The source generator that writes a builder for each `[Builder]` class. Builder.CSharp's package carries it as an analyzer. |
| [Builder.CSharp.Tests](Builder.CSharp/Builder.CSharp.Tests) | The reference's xUnit tests. They show that the copy behaves as the reference. |
| [Builder.Rac](Builder.Rac) | The specification: 9 requirements, 11 features and 46 criteria. [Builder.Targets.cs](Builder.Rac/Builder.Targets.cs) holds the `[Builder]` classes whose generated builders the criteria build. |
| [Builder.Rust](Builder.Rust) | The product in Rust, the crates `builder` and `builder_derive`, written from the C# product and checked by the 46 criteria. Version 0.2.0, published to `Registries/.cargo` with `rac publish`. It takes Result.Rust from there. |
| [Builder.Rust.breakages.json](Builder.Rust.breakages.json) | Deliberate breakages of Builder.Rust, and the criteria that must catch each. `./scripts/Test-Breakage.ps1 -Example examples/Builder/Builder.Rust` runs them. |
| [Builder.TypeScript](Builder.TypeScript) | The product in TypeScript, the npm packages `@rac-local/builder` and `@rac-local/builder-gen`, written from the C# product and checked by the 46 criteria. Version 0.2.0, published to `Registries/.npm` with `rac publish`. It takes Result.TypeScript from there. |
| [Builder.TypeScript.breakages.json](Builder.TypeScript.breakages.json) | Deliberate breakages of Builder.TypeScript, and the criteria that must catch each. |
| [Builder.Python](Builder.Python) | The product in Python, the packages `builder` and `builder-gen`, written from the C# product and checked by the 46 criteria. Version 0.2.0, published to `Registries/.pypi` with `rac publish`. It takes Result.Python from there. |
| [Builder.Python.breakages.json](Builder.Python.breakages.json) | Deliberate breakages of Builder.Python, and the criteria that must catch each. |
| [Builder.PHP](Builder.PHP) | The product in PHP, the Composer packages `rac-local/builder` and `rac-local/builder-gen`, written from the C# product and checked by the 46 criteria. Version 0.2.0, published to `Registries/.composer` with `rac publish`. It takes Result.PHP from there. |
| [Builder.PHP.breakages.json](Builder.PHP.breakages.json) | Deliberate breakages of Builder.PHP, and the criteria that must catch each. |
| [Builder.PowerShell](Builder.PowerShell) | The product in PowerShell, the modules `Builder`, whose types are the C# product's, compiled by the module, and `BuilderGen`, which writes builders in PowerShell. Checked by the 46 criteria. Version 0.2.0, published to `Registries/.powershell` with `rac publish`. It takes Result.PowerShell from there. |
| [Builder.PowerShell.breakages.json](Builder.PowerShell.breakages.json) | Deliberate breakages of Builder.PowerShell, and the criteria that must catch each. |

## In Rust

C# builders are shared objects, which builds of a graph reach from several places at once. In Rust:

- `AbstractBuilder` is a trait with an associated type, `Class`. Its implementer holds an `AbstractBuilderState`, which
  carries the reference, the build lock and an identity, and writes the hooks `validate_async`, `instantiate` and
  `build_exception`. `IBuilder` and `IReferenceBuilder` come with the trait. The hooks take `&self`, so a builder that
  changes during a build uses interior mutability.
- `build_async` returns a boxed future, so that builders whose objects refer to each other can build each other.
- `Reference<T>` and `ValidationResult` are handles: their clones share one state, and two references are equal when
  they are the same handle, as C#'s `ReferenceEquals`.
- `VisitedObjects` records a builder by its identity, and another object by its address.
- The collection builders hold builders in an `Arc`, so that one builder can fill several entries and build once.
- An exception is a panic, as in Result.Rust. A typed builder's `build_exception` should return its typed error:
  C# seals it, and Rust cannot.
- The source generator is `#[derive(Builder)]`, in `builder_derive`. It writes `ProductBuilder<THooks = ()>` and the
  trait `ProductBuilderHooks`, whose methods stand for the overrides of a C# subclass: `type StrictProductBuilder =
  ProductBuilder<StrictProduct>`. A macro sees no types, so `#[builder(nested)]` marks a collection whose items have a
  builder. The crate's documentation lists what it writes.

To publish it again, run `rac publish --workspace examples/Builder/Builder.Rust`.

## In TypeScript

The classes follow C#'s closely: `AbstractBuilder` is an abstract class whose subclass writes `validateAsync`,
`instantiate` and `buildException`. Where C# has what TypeScript lacks:

- A `CancellationToken` is an `AbortSignal`. A signal that aborts before a build starts rejects it with the signal's
  reason, as `signal.throwIfAborted()` does.
- The build lock is a chain of promises. Concurrent builds of one builder wait for each other, and share its reference.
- TypeScript erases type parameters, so `BuilderList`, `ListBuilder` and `NestedDictionaryBuilder` take the class of
  the builders that they make.
- A `Map` compares its keys by identity. `FailuresDictionary` compares member names by value, unless it is given
  another comparer.
- An exception is an `Error`, as in Result.TypeScript.

The source generator is the package `@rac-local/builder-gen`. A `@builder` tag in the JSDoc of a class marks it, with
options:

```ts
/** @builder instantiation=factory:of exception=InvalidOperation */
export class Money { ... }
```

`instantiation` is `init` by default: `new X()`, then the properties. It can be `ctor`, `factory:<method>` or
`custom`, which leaves `createInstance` abstract. `exception` makes a typed builder. For `targets.ts`, the generator
writes `targets.builder.g.ts`, with `XBuilder`, its `withX` and `validateX` methods, and the builders of the
collections whose items have a builder. It formats the file with Prettier, so the linter accepts it. Run it with
`npx builder-gen <files>`.

Builder.TypeScript runs it from the `postinstall` script of its tests package, because `rac test` runs `npm install`
first. The sources are read-only in rac's containers, so the generated file is committed. The generator writes only
when its output changes, and when it cannot write, it fails and gives the command that writes the file:
`rac run --workspace examples/Builder/Builder.TypeScript --write packages -- npm install`.

The generator needs some workarounds:

- In the workspace, its package declares no `bin`. npm makes every `bin` target executable at install, and a
  read-only source cannot be changed. The packed manifest adds `bin`. The tests run the source with
  `node ../builder-gen/src/cli.ts`.
- It reads TypeScript with the compiler API of TypeScript 5.9, under the alias `typescript-api`. TypeScript 7 has no
  stable API yet.
- Its breakages give `Test-Breakage` a `Prepare`, a `rac run` that writes the broken generator's output.

To publish both packages again, run `rac publish --workspace examples/Builder/Builder.TypeScript`.

## In Python

`AbstractBuilder` is an abstract class (`ABC`) whose subclass writes `_validate_async`, `_instantiate` and
`_build_exception`. C#'s protected members begin with `_`, and the builder's own state is name-mangled, so that the
fields of a generated builder cannot hide it. Where C# has what Python lacks:

- A `CancellationToken` is an `asyncio.Event`. A build whose event is set before its turn raises
  `asyncio.CancelledError`, as C# throws an `OperationCanceledException`.
- The build lock is an `asyncio.Lock`. Concurrent builds of one builder wait for each other, and share its reference.
  `Reference.resolve` takes a `threading.Lock`, so that threads that resolve one reference at once have one winner.
- Python checks no type argument, so `BuilderList`, `ListBuilder` and `NestedDictionaryBuilder` take the class of the
  builders that they make.
- `VisitedObjects` records objects by identity. `ReferenceList` compares items with `==`, as C# compares them with
  `Equals`, and refuses negative indexes, which C# does not have. `FailuresDictionary` compares member names with a
  comparer, by value by default.
- An exception is an `Exception`, as in Result.Python. `InvalidOperationException` is a `RuntimeError`, and
  `ArgumentNullException` a `TypeError`.

The source generator is the package `builder-gen`. `BuilderAttribute` is a class decorator, with options:

```python
@BuilderAttribute(instantiation="factory:of", exception=InvalidOperation)
class Money: ...
```

`instantiation` is `"init"` by default: `X()`, then the fields. It can be `"ctor"`, `"factory:<method>"` or
`"custom"`, which leaves `_create_instance` abstract. `exception` makes a typed builder. The generator reads the
annotated fields of the class with `ast`. For `targets.py` it writes `targets_builder_g.py`, with `XBuilder`, its
`with_x` and `_validate_x` methods, and the builders of the collections whose items have a builder. It sorts the
imports and formats the file with Ruff, so the linters accept it. Run it with `uv run builder-gen <files>`.

Builder.Python runs it from `tests/conftest.py`, which pytest loads first. The sources are read-only in rac's
containers, so the generated file is committed. The generator writes only when its output changes, and when it cannot
write, it fails and gives the command that writes the file:
`rac run --workspace examples/Builder/Builder.Python --write tests -- uv run builder-gen tests/targets.py`. The
generator's breakages give `Test-Breakage` the same command as their `Prepare`.

To publish both packages again, run `rac publish --workspace examples/Builder/Builder.Python`.

## In PHP

`AbstractBuilder` is an abstract class whose subclass writes `validateAsync`, `instantiate` and `buildException`, as
in C#. A subclass with a constructor calls `parent::__construct()`, which creates the reference. The types are
PHPStan templates, as in Result.PHP. Where C# has what PHP lacks:

- A `Task` is an amphp v3 `Future`, and each build runs in a fiber. A `CancellationToken` is an `Amp\Cancellation`.
  A build whose cancellation is requested before its turn throws `Amp\CancelledException`, as C# throws an
  `OperationCanceledException`.
- The build lock is a chain of `DeferredFuture`s: each build waits for the end of the one before it. Concurrent
  builds of one builder share its reference. PHP has no threads, so the checks that C# runs on threads run on fibers.
- PHP checks no type argument, so `BuilderList`, `ListBuilder` and `NestedDictionaryBuilder` take the class of the
  builders that they make.
- `VisitedObjects` records objects by identity, in an `SplObjectStorage`. `ReferenceList` compares items with `===`,
  and refuses negative indexes, which C# does not have. `copyTo` takes the array by reference. `FailuresDictionary`
  compares member names with a comparer, `==` by default.
- An exception is a `\Throwable`, as in Result.PHP. `InvalidOperationException` is a `\LogicException`, and
  `ArgumentNullException` PHP's `\TypeError`, which the types of the parameters raise.

The source generator is the package `rac-local/builder-gen`, the command `vendor/bin/builder-gen`.
`BuilderAttribute` is a PHP attribute, whose options are named arguments:

```php
#[BuilderAttribute(instantiation: 'factory:of', exception: InvalidOperation::class)]
class Money { /* ... */ }
```

`instantiation` is `'init'` by default: `new X()`, then the properties. It can be `'ctor'`, `'factory:<method>'` or
`'custom'`, which leaves `createInstance` abstract. `exception` makes a typed builder. The generator reads the classes
with `nikic/php-parser`. Their fields are the public properties that anyone can set, including those that the
constructor promotes, but not those with a `private(set)` or `protected(set)`. A `@var list<T>` or `array<K, V>` gives
the items of an array. For each `X.php` it writes `XBuilder.php` next to it, in the same namespace, so that Composer's
PSR-4 autoloading finds it. `XBuilder` has the `withX` and `validateX` methods, and the builders of the collections
whose items have a builder. It writes PER-CS code, so the linters accept it. Run it with
`vendor/bin/builder-gen <files or folders>`.

Builder.PHP runs it from Composer's `post-autoload-dump` script, so `composer install` writes the builders. The sources
are read-only in rac's containers, so the generated files are committed. The generator writes only when its output
changes, and when it cannot write, it fails and gives the command that writes the files:
`rac run --workspace examples/Builder/Builder.PHP --write tests -- vendor/bin/builder-gen tests/Targets`. The
generator's breakages give `Test-Breakage` the same command as their `Prepare`.

To publish both packages again, run `rac publish --workspace examples/Builder/Builder.PHP`.

## In PowerShell

As in Result.PowerShell, every type of the module `Builder` is C#, in its `Types` folder, under the namespace
`Builder.PowerShell`, and keeps the C# names and overloads: `ListBuilder<T, TBuilder>` is
`[Builder.PowerShell.ListBuilder[Item, ItemBuilder]]`. The module compiles them with `Add-Type`, in a cache per user,
and takes Result's types from the module `Result`, which its manifest requires. A builder is a PowerShell class that
derives from them. Where C# has what PowerShell lacks:

- A PowerShell class can override the protected members of a C# class, but cannot call those that are static. It
  writes the hooks `ValidateAsync`, `Instantiate` and `BuildException` as `hidden` methods, the nearest that
  PowerShell has to protected ones.
- PowerShell has no abstract class, and cannot make a class that leaves an abstract member of its C# base
  unimplemented. A builder that C# leaves abstract implements the member with a `NotImplementedException`, and its
  constructor refuses to make the class itself: only a subclass can be made.
- PowerShell resolves the types of a module's classes when it reads the module. A module whose classes derive from
  Builder's has a manifest that requires `Builder`, so that the C# types are loaded first. A class that is the type
  argument of a base, as `Item` is in `AbstractBuilder[Item]`, comes from another module than its builder.
- C# may call a hook on any thread. A method of a PowerShell class runs there through a runspace, but a script block
  needs a runspace on its own thread. The tests that build from several threads at once use
  `ForEach-Object -Parallel`, whose threads have one.
- PowerShell gives a `[string]` parameter an empty string for `$null`: a hook reads a missing string as an empty one,
  and a test passes `[NullString]::Value` where C# passes `null`.
- PowerShell's index operator gives nothing when an indexer throws, so a test calls the indexer itself, as
  `$list.get_Item(1)`.

The source generator is the module `BuilderGen`, with the command `Update-Builder`. The attribute is C#'s
`BuilderAttribute`, whose options are named arguments:

```powershell
[Builder(Instantiation = 'factory:Of', Exception = [InvalidOperationException])]
class Money { ... }
```

`Instantiation` is `'init'` by default: `[X]::new()`, then the properties. It can be `'ctor'`, `'factory:<method>'`
or `'custom'`, which leaves `CreateInstance` to a subclass. `Exception` makes a typed builder, whose
`InstantiateAsync` a subclass writes. The generator reads the classes with PowerShell's parser, without loading them.
Their fields are the properties that are neither static nor hidden, and a `List[T]` or a `Dictionary[K, V]` gives the
items of a collection. For each `X.psm1`, it writes the module `X.Builders.g.psm1` and its manifest
`X.Builders.g.psd1`, with `XBuilder`, its `WithX` methods and hidden `ValidateX` hooks, and the builders of the
collections whose items have a builder. It formats them with `Invoke-Formatter` and the workspace's settings, so that
the analyzer accepts them. Run it with `Update-Builder <files or folders>`.

Builder.PowerShell runs it from `build.ps1`, whose `Test` task generates the builders first. The sources are read-only
in rac's containers, so the generated files are committed. The generator writes only when its output changes, and
when it cannot write, it fails and gives the command that writes the files:
`rac run --workspace examples/Builder/Builder.PowerShell --write tests/Targets -- pwsh -NoProfile -File build.ps1 -Task Generate`.
The generator's breakages give `Test-Breakage` the same command as their `Prepare`.

To publish both modules again, run `rac publish --workspace examples/Builder/Builder.PowerShell`.

## Where the product comes from

The C# projects copy `Net/FrenchExDev/Builder` of
[FrenchExDev/FrenchExDev](https://github.com/FrenchExDev/FrenchExDev/tree/1cac1bd8ceb1ecb88d30b181e59839f4d960a4dc/Net/FrenchExDev/Builder),
at commit `1cac1bd8ceb1ecb88d30b181e59839f4d960a4dc` of the `develop` branch. The project files are this repository's own.

| Reference project | Copy |
| --- | --- |
| `FrenchExDev.Net.Builder` and `FrenchExDev.Net.Builder.Attributes` | Builder.CSharp |
| `FrenchExDev.Net.Builder.SourceGenerator` and `FrenchExDev.Net.Builder.SourceGenerator.Lib` | Builder.CSharp.Generator |
| `FrenchExDev.Net.Builder.Tests` | Builder.CSharp.Tests |

The copy renames the namespaces, in this order:

1. `FrenchExDev.Net.Builder.SourceGenerator.Lib` and `FrenchExDev.Net.Builder.SourceGenerator` become `Builder.CSharp.Generator`.
2. `FrenchExDev.Net.Builder.Attributes` and `FrenchExDev.Net.Builder` become `Builder.CSharp`.
3. `FrenchExDev.Net.Result` becomes `Result.CSharp`.

Two reference projects become one, so a file could import the same namespace twice. The copy removes the duplicate
`using` directives. It adds one file, [ReferenceEqualityComparer.cs](Builder.CSharp/Builder.CSharp/ReferenceEqualityComparer.cs). The
reference targets netstandard2.0, but `VisitedObjects` uses `ReferenceEqualityComparer`, which .NET 5 introduced, so the
reference does not build for netstandard2.0. The file declares it for that framework only.

To copy a later version, download it with `./scripts/Save-GitHubFolder.ps1`, copy each project with
`./scripts/Copy-SourceTree.ps1` and the replacements above, then update the commit above. [Result's README](../Result/README.md)
shows both commands.

## Names in the other languages

Most languages have neither overloads nor explicit interface implementations. [Builder.Specification.cs](Builder.Rac/Builder.Specification.cs)
names the types and methods that would clash. Examples:

- `IBuilder<T>` and `IBuilder<T, TError>` become `IReferenceBuilder` and `IResultBuilder`.
- `AbstractBuilder<T, TException>` becomes `AbstractResultBuilder`.
- `DictionaryBuilder<TKey, TValue, TValueBuilder>` becomes `NestedDictionaryBuilder`.
- The overloads of `ListBuilder.Add` become `Add`, `AddConfigured` and `AddBuilder`.
- `ToDataAnnotationsValidationResult` becomes `ToValidationError`, after Result's type for DataAnnotations'
  `ValidationResult`.

A method that implements or overrides a named one takes its name, so naming either side is enough. `rac model --spec
examples/Builder/Builder.Rac` shows the whole model, with the C# names where they differ.
