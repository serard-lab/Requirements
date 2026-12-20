# Requirements as Code

Open [RaC.slnx](RaC.slnx) with the .NET 11 SDK and both .NET 10 and 11 runtimes and targeting packs installed. The test project uses MSTest and Microsoft.NET.Test.Sdk from NuGet.

## Build and run

```powershell
dotnet build examples/Builder/Builder.CSharp/Builder.CSharp/Builder.CSharp.csproj -c Release
dotnet build RaC.slnx -c Release
dotnet run --project tests/RaC.Checks -c Release --no-build -f net10.0
dotnet run --project tests/RaC.Checks -c Release --no-build -f net11.0
```

The first command builds the Builder library independently, after publishing the Result package that it uses (see [Package registries](#package-registries)). The other commands build the entire solution and run the acceptance checks. Only run trusted specification and test assemblies. The runner invokes constructors, reads metadata and executes native C# checks.

`./scripts/Test-Solution.ps1` builds the solution and runs the test projects of RaC itself and of the examples' C# products, such as [Result.CSharp.Tests](examples/Result/Result.CSharp/Result.CSharp.Tests). Run `dotnet test tests/Saga.Tests -c Release` to run the [Saga tests](tests/Saga.Tests/OrderSagaRetryTests.cs) independently. Each RaC.Checks run also runs the matching built test assembly with VSTest and imports its fresh TRX file from `.rac/test-results`. Rerun RaC.Checks to refresh the diagram after changes.

The retry fixture uses the retry-enabled context. Add a parameterless MSTest method with `[TestMethod, Id(typeof(AC_RETRY_001_Retry_Only_Once))]` to link it to that criterion. The runner matches the class and method names to the TRX result. Roslyn records the method declaration and direct operation calls. In the diagram, click a test box or the file and line beside its result to open the method. Click the result itself to inspect the trace.

### Build and check in a container

With Podman or Docker running, RaC needs no .NET or Node on this computer:

```powershell
./scripts/Initialize-Rac.ps1      # or scripts/initialize-rac.sh. Builds .rac/bin/rac
.rac/bin/rac doctor               # the engine, the images, and where each setting comes from
.rac/bin/rac test                 # build, test and check on both frameworks. The trace is in .rac
.rac/bin/rac run -- dotnet test tests/Saga.Tests -c Release
.rac/bin/rac run --write src -- dotnet format src/RaC.Sdk
```

Each run uses a new container, which is removed at the end. The container sees the repository read-only, without `.git`, and can write only to `.rac`, where the trace and the test results go. `--write <path>` makes one more file or folder writable. During a run, `bin`, `obj` and `node_modules` stay inside the container, so they never mix with those of the host. Each language knows how to install a workspace's dependencies, such as `npm install` or `composer install`, and `rac test` and `rac run` do that first. `rac run --no-install` skips it. Editors run on the host, so `rac install --workspace <dir>` installs a workspace's dependencies in its container into the workspace's own `node_modules`, `vendor` or `.venv`, where the editor finds them; on Windows, rac turns the links that the install makes, such as npm's links to the workspace's packages, into junctions. The containers of the other commands still make their own. Package downloads are kept in `rac-cache-*` volumes.

| File | Content |
| --- | --- |
| [.container.yaml](.container.yaml) | Where containers run: `engine: podman` or `docker`, and the machine. A workspace can have its own. |
| `.container.local.yaml` | This computer's changes to `.container.yaml`, key by key, such as `machine: my-machine`. Git ignores it. |
| `.rac-layout.local.yaml` | This computer's box positions in the RaC diagram, by view and stable ID ([schema](meta/rac-layout.schema.json)). Git ignores it. |
| [rac.toolchain.json](rac.toolchain.json) | What runs in them: the versions of each language and their images. |

`rac machine status` compares the Podman machine with `.container.yaml`. `create` and `apply` show their commands and ask first. `scripts/Update-ToolchainImages.ps1` writes the current digest of every image.

Each template pack, such as `src/RaC.Templates.PHP`, holds the files it must generate in `<version>/<profile>/Golden/`. A workspace it generates carries its own `rac.toolchain.json` and Containerfiles, so it runs with nothing else. After changing a template and its golden files, raise the version's generator, then run `scripts/Update-PackDigest.ps1`: it checks the golden files byte for byte and writes the new output digest. `scripts/Test-GoldenWorkspace.ps1` builds and runs the golden workspaces in their containers, and runs the linters of their language: rustfmt and Clippy, Prettier, or Ruff and mypy. `scripts/Test-Example.ps1` runs the tests and the same linters on the [examples](examples), whose tests must pass.

Exit codes of `rac test`: 0 when everything passed, 1 when a check failed, 2 for a mistake in the arguments or files, and 3 when the engine, image or build failed, so nothing was checked.

### Continuous integration

Two GitHub workflows run the same scripts on Ubuntu. [ci.yml](.github/workflows/ci.yml) runs on each push and pull request: `scripts/Test-Solution.ps1 -Checks` builds the solution, runs its tests and RaC.Checks on both frameworks, and then `scripts/Test-Extension.ps1` installs, bundles, type-checks and tests the VS Code extension, whose tests read the traces of the first job. It keeps the NuGet packages in the Actions cache. [containers.yml](.github/workflows/containers.yml) runs with Docker on `main`, every night, on request, and on each pull request that changes more than documentation, the VS Code extension or ci.yml. It builds rac with `scripts/Initialize-Rac.ps1`, then the toolchain images of each language. It keeps them in the Actions cache, and builds them again only when their Containerfiles change, so that every job tests with the same images and none pulls or builds one. Then it runs `scripts/Test-Example.ps1` on the examples of each language, Result first with `-Publish` for Builder, and `scripts/Test-GoldenWorkspace.ps1`, whose jobs load the images instead of building them. Outside pull requests, it also runs `scripts/Test-Registry.ps1`. `scripts/Get-ToolchainImage.ps1` lists the images of a target and their cache key, `scripts/Build-ToolchainImage.ps1 -Path` builds the missing ones and saves them in an archive, and `scripts/Import-ToolchainImage.ps1` loads such archives into Podman or Docker.

### Fuzz, property, coverage and mutation scores

The two RaC.Checks commands above execute [generated cases](tests/Saga.Tests/GeneratedCases.cs) for the three passing Saga MSTest methods. Standalone `dotnet test` runs the fixed examples. Each method receives 256 reproducible fuzz cases (seed 1729) and 128 property cases (four order IDs and 0–31 repetitions). Fuzz inputs include boundary strings, unrelated events and extreme attempt numbers. The property checks exercise the invariants for duplicate reservations, unrelated payments and stale attempts. A generated failure fails the check and records the first failing case number.

[SagaMutations](tests/RaC.Checks/SagaMutations.cs) compiles an unchanged baseline and eight named, single-edit variants of OrderSaga in memory. It replays the fixed example and generated cases on each variant. An assertion failure kills the variant for that method. Each method's denominator includes the full set, even changes outside its scenario. A survivor identifies a gap for that method. The variants are a bounded, hand-selected sample. Compilation and binding failures stop the run. Product files are never modified.

[CoverageProbes](tests/RaC.Checks/CoverageProbes.cs) measures statement coverage on one more in-memory build of OrderSaga. A probe before each statement records that it ran while the fixed example and generated cases replay. Each method reports the statements it reached out of the twelve in the file and the lines it never reached. Expression-bodied members, initializers and `case` guards hold no statement and are not counted. A probed build that fails a passing test stops the run.

Open the diagram on `FEAT_PAYMENT_RETRY` or `FEAT_RESERVATION`. Each test box holds its run results. Scored test boxes also show the seed, case pass rates, statement coverage with missed lines, mutant detection rates and surviving variants. Use **RaC: Show Related Symbols and Evidence** to open the recorded result for failures and killed variants.

## Scaffold a workspace in another language

`rac scaffold` creates the workspace of a specification in another language: the catalogue of its criteria, one test per criterion, and the files that run them in a container. In Rust, TypeScript, Python, PHP and PowerShell, it also creates the product: its types and functions, without their bodies. Build the specification first. `rac` loads it, so only use one that you trust.

```powershell
dotnet build examples/Builder/Builder.Rac/Builder.Rac.csproj -c Release
.rac/bin/rac scaffold --spec examples/Builder/Builder.Rac/Builder.Rac.csproj --target rust --diff   # preview: nothing is written
.rac/bin/rac scaffold --spec examples/Builder/Builder.Rac/Builder.Rac.csproj --target rust          # writes examples/Builder/Builder.Rust
.rac/bin/rac test --workspace examples/Builder/Builder.Rust
```

`--target all` means every language except C#, which the specification is written against. `--spec` also takes the folder of the project. `--out` chooses another folder. The tests fail until you write them, and so do the functions of the product.

Ten examples were written this way, then completed by hand from the C# products, the FrenchExDev libraries Result and Builder: Result and Builder in [Rust](examples/Result/Result.Rust), [TypeScript](examples/Result/Result.TypeScript), [Python](examples/Result/Result.Python), [PHP](examples/Result/Result.PHP) and [PowerShell](examples/Result/Result.PowerShell), next to each other in [examples/Result](examples/Result) and [examples/Builder](examples/Builder). Their READMEs say how each language stands in for what C# has and it lacks. Builder takes Result from the [local registry](#package-registries), so publish Result first in a new clone:

```powershell
.rac/bin/rac publish --workspace examples/Result/Result.Rust
.rac/bin/rac test --workspace examples/Builder/Builder.Rust
.rac/bin/rac publish --workspace examples/Result/Result.TypeScript
.rac/bin/rac test --workspace examples/Builder/Builder.TypeScript
.rac/bin/rac publish --workspace examples/Result/Result.Python
.rac/bin/rac test --workspace examples/Builder/Builder.Python
.rac/bin/rac publish --workspace examples/Result/Result.PHP
.rac/bin/rac test --workspace examples/Builder/Builder.PHP
.rac/bin/rac publish --workspace examples/Result/Result.PowerShell
.rac/bin/rac test --workspace examples/Builder/Builder.PowerShell
```

Saga, this repository's own example, was projected in the same way into [Rust](examples/Saga/Saga.Rust), [TypeScript](examples/Saga/Saga.TypeScript), [Python](examples/Saga/Saga.Python), [PHP](examples/Saga/Saga.PHP) and [PowerShell](examples/Saga/Saga.PowerShell). It takes no package, so `rac test --workspace examples/Saga/Saga.Rust` runs in a new clone. Its four pending criteria are skipped tests in those languages, with the missing capability as the reason; the [Saga README](examples/Saga/README.md) explains the scopes.

`scripts/Test-Example.ps1` runs an example's tests and linters in every version of its language. `scripts/Test-Breakage.ps1 -Example examples/Builder/Builder.PHP` checks that the criteria catch mistakes: it breaks a copy of the product once per entry of `Builder.PHP.breakages.json`, next to the example, and each entry names the criteria that must fail. An entry's optional `Prepare` holds the arguments of a `rac run` on the copy, made after the change and again once it is undone, for what the tests cannot make from read-only sources, such as the code that a builder generator writes. Each entry is a full `rac test` in a new container, so `-ThrottleLimit 3` runs three at a time, each in its own copy of the example; the memory of the container engine bounds how many.

Run `rac scaffold` again when the specification changes. It adds the tests of new criteria and updates the generated files. It never changes a file of yours. When it cannot continue without you, such as after an edit of a generated file or when a criterion with a test is gone, it lists the conflicts, writes nothing and exits with 1. `.rac-scaffold.json` records what RaC wrote, and the specification project that the workspace comes from, such as `"specification": "../Builder.Rac/Builder.Rac.csproj"`, which `rac lsp` builds and reads: commit it.

`rac model --spec <project>` shows what RaC reads from a specification: its criteria, and the structure of its C# product in terms that belong to no language. A [transformer](src/RaC.Scaffold/ITransformer.cs) projects that structure into a language. The [C# transformer](src/RaC.Templates.CSharp/CSharpTransformer.cs) works in both directions. The [Rust](src/RaC.Templates.Rust/RustTransformer.cs), [TypeScript](src/RaC.Templates.TypeScript/TypeScriptTransformer.cs), [Python](src/RaC.Templates.Python/PythonTransformer.cs), [PHP](src/RaC.Templates.PHP/PhpTransformer.cs) and [PowerShell](src/RaC.Templates.PowerShell/PowerShellTransformer.cs) transformers write only. None of these languages has a counterpart for all of what C# has:

| In C# | In Rust | In TypeScript | In Python | In PHP | In PowerShell |
| --- | --- | --- | --- | --- | --- |
| An enum | An enum | A constant object and a type of the same name, because `erasableSyntaxOnly` forbids `enum` | An `Enum`, with cases in capitals | A pure `enum` | An `enum` |
| An interface without members, such as `IEvent` | An enum with one variant per type that implements it, and a `From` for each | The union of the types that implement it | The same, as a `type` alias | An empty interface, which the types that implement it name | A C# interface |
| An interface with members | A trait, used as `dyn` | An interface | A `Protocol`, which the classes that implement it name as a base | An interface. A property is a method, such as `name()`, and a settable one adds `setName()` | A C# interface |
| A record | A struct | A class with `readonly` fields, which its constructor sets | A frozen `dataclass` | A `final readonly class` with promoted properties | A C# record |
| Overloads, such as two constructors | `new`, then `with_order_id_and_retry_enabled` | One `constructor`, then `static withOrderIdAndRetryEnabled`. A method: `find`, then `findWithKeyAndDone` | `__init__`, then the class method `with_order_id_and_retry_enabled`. A method: `find`, then `find_with_key_and_done` | `__construct`, then `static withOrderIdAndRetryEnabled`. A method: `find`, then `findWithKeyAndDone` | Overloads |
| A method of a class | `&mut self`, because the model does not say what a method changes. Use `&self` where you can, as `ValidatedResult::map` does | A method. One that returns its object returns `this`, for chaining | A method. One that returns its object returns `Self` | A method. One that returns its object returns `static` | A method of a class. The class is C# when a method is generic, protected or virtual, or has an `out` parameter or a default value |
| A callback | `impl FnMut`. Use `FnOnce` where the specification allows one call at most | A function type | `Callable` | `callable`, with its signature in PHPDoc: `callable(T): bool` | `[Func[T, bool]]` or `[Action[T]]`, which a script block converts to |
| A type parameter | `T: Clone`, because C# shares references | Itself. A static function declares those of its class that it uses | Itself, in the new syntax: `class Result[T, E]` | A PHPStan `@template`. A static method renames those of its class, such as `T2` | Itself, in a C# type |
| `long` | `i64` | `bigint`, because a `number` holds 53 bits exactly | `int`, which has no limit | `int`, which holds 64 bits | `[long]` |
| `Task<T>`, `CancellationToken` | `async fn`, and `Option<&tokio_util::sync::CancellationToken>` | `Promise<T>`, and an `AbortSignal` | `async def`, and an `asyncio.Event` | An amphp `Future`, run in a fiber, and an `Amp\Cancellation` | `[Task[T]]`, and a `[CancellationToken]` |
| `Exception`, and a class that derives from it | `Box<dyn std::error::Error>`, and a struct that implements `Error` | `Error`, and a class that extends it | `Exception`, and a class that derives from it | `\Throwable`, and a class that extends `\Exception` | `[Exception]`, and a class that derives from it |
| An abstract class | A trait with provided methods, and a state struct that the implementer holds | An `abstract class` | An `ABC`, whose protected members begin with `_` | An `abstract class` | A C# abstract class, whose protected members a PowerShell class overrides as `hidden` methods |
| A static class of extension methods | A module of functions | The functions of a module | The functions of a module | A `final class` of static methods | Methods of the type that they extend, because PowerShell calls no extension method |
| A value tuple | `(String, Option<i32>)` | `[string, number \| undefined]` | `tuple[str, int \| None]` | `array{string, int\|null}` in PHPDoc | `[ValueTuple[string, Nullable[int]]]` |
| A class that is a `List<T>` or a `Dictionary<K, V>` | `Deref` and `DerefMut` to a `Vec` or a `HashMap` | A class that extends `Array` or `Map` | A class that derives from `list` or `dict` | `IteratorAggregate`, `Countable` and `ArrayAccess` | A C# class that derives from `List<T>` or `Dictionary<K, V>` |

PowerShell compiles C# with `Add-Type`. The PowerShell transformer writes in C#, under the namespace `<Name>.PowerShell`, each type that a PowerShell class cannot be, and the types that those mention. They go in the module's `Types` folder, which the module compiles when it is imported. The other types are PowerShell classes and enumerations.

Each refuses a product that it cannot write, such as a Rust trait with a generic method, a TypeScript type parameter that nothing uses, or a Python package that a module of the standard library would hide, and says why.

TypeScript has no value equality. Vitest's `toEqual` compares the enumerable properties of two objects, and `#private` fields are not among them, so two different objects whose state is private compare equal. Give such a type an `equals` method and compare with it, as [Result](examples/Result/Result.TypeScript/packages/result/src/validated-result.ts) does.

## Package registries

A product takes another product of this repository as a package, as it would outside the repository. [Registries](Registries) holds one local registry per language. Each is a folder that the language's package manager reads by itself, so there is no server to run. Git ignores the packages.

### C#

The build publishes and restores by itself. `Registries/.nuget` holds:

| File | Content |
| --- | --- |
| [nuget.config](Registries/.nuget/nuget.config) | The packages that come from the local feed. Everything else comes from nuget.org. Every project restores with this file. |
| [Publish.targets](Registries/.nuget/Publish.targets) | The products that others use. Each restore packs them first, so a new clone builds with one command. |
| `feed/` | The packages. Git ignores them. |

Builder uses Result this way: [Builder.CSharp.csproj](examples/Builder/Builder.CSharp/Builder.CSharp/Builder.CSharp.csproj) has `<PackageReference Include="Result.CSharp" />`, and [Directory.Packages.props](Directory.Packages.props) holds its version. After a change in Result, build as usual: Builder is compiled against the new package, even under the same version number. A `.Rac` project still references its own C# product as a project, because the links from a specification to the code need it.

To let a product use another one:

1. Add the product that is used to `PublishedProduct` in `Publish.targets`, after the products that it uses itself.
2. Map its name to `rac-local` in `nuget.config`. Without that, a package of the same name on nuget.org could be taken instead.
3. Add its version to `Directory.Packages.props`. It must be the `Version` of the product's project.

The build stops with an explanation when the second step is missing or the versions differ. `scripts/New-LocalNuGetFeed.ps1` adds RaC.Sdk, RaC.Graph and RaC.Compiler to the same feed, for projects outside this repository. `scripts/Test-LocalNuGetFeed.ps1` checks them: in a container that sees only the feed, a new project references RaC.Compiler, restores the other packages through it, and runs.

### Rust, TypeScript, Python, PHP and PowerShell

Name the products of a workspace in its `rac.toolchain.json`, such as `"publish": ["result"]`, then publish them:

```powershell
.rac/bin/rac publish --workspace tests/Registries/rust/Base   # packs in the container, then fills Registries/.cargo/feed
.rac/bin/rac test --workspace tests/Registries/rust/App       # uses it
```

Publishing a version again replaces it. Publish a product before the ones that use it: `rac test` does not do it for you. `rac doctor` lists the packages.

Before each run, `rac test` and `rac run` copy the registry of the language to `.rac/registry` in the workspace. The manifests name that path, so a workspace works wherever it is:

| Language | Registry | What the workspace that uses a package says |
| --- | --- | --- |
| Rust | `.cargo`: unpacked crates | `registry = "rac-local"` on the dependency, and [.cargo/config.toml](tests/Registries/rust/App/.cargo/config.toml) |
| TypeScript | `.npm`: tarballs | The version in the package, the `file:` tarball in the [root package.json](tests/Registries/typescript/App/package.json), and [.npmrc](tests/Registries/typescript/App/.npmrc), which keeps `@rac-local` names away from npmjs.org |
| Python | `.pypi`: wheels | The version in the package, and the index and the source in the [root pyproject.toml](tests/Registries/python/App/pyproject.toml) |
| PHP | `.composer`: package folders | The version in the package, and the repositories in the [root composer.json](tests/Registries/php/App/composer.json) |
| PowerShell | `.powershell`: module folders | `RequiredModules` in the manifest. [build.ps1](tests/Registries/powershell/App/build.ps1) adds the folder to `PSModulePath` |

In TypeScript and Python, the root manifest also lists the local packages that its packages use indirectly: npm and uv do not look for those in the folder. In Python, that means an entry in `[tool.uv.sources]` and one in the `dev` group.

An npm package must hold compiled JavaScript, because Node loads no TypeScript from `node_modules`. In its workspace, a product's package exports its sources, as the other packages do. Its `prepack` script compiles it to `dist` and exports that, and `postpack` exports the sources again.

[tests/Registries](tests/Registries) holds a pair of sample workspaces per language, App and Base. `scripts/Test-Registry.ps1` runs them in containers: App must fail without Base, use it once it is published, and see a change published under the same version.

## Project references

Every solid arrow means “references”. The dotted one is a package reference. The graph is acyclic.

```mermaid
flowchart LR
    Checks[RaC.Checks] --> BR[Builder.Rac]
    Checks --> Compiler[RaC.Compiler]
    Compiler --> Graph[RaC.Graph]
    Compiler --> SDK[RaC.Sdk]
    CLI[RaC.Cli] --> Graph
    CLI --> Toolchain[RaC.Toolchain]
    CLI --> Modeling[RaC.Modeling]
    CLI --> TCS & TPH & TPS & TPY & TRS & TTS
    Modeling --> Compiler
    Modeling --> Scaffold
    Modeling --> TCS
    SCT --> Modeling
    SCT --> BR
    SCT --> SR
    TT[RaC.Toolchain.Tests] --> Toolchain
    Scaffold[RaC.Scaffold] --> Files[RaC.Scaffold.Files]
    TTS[RaC.Templates.TypeScript] --> Scaffold
    TCS[RaC.Templates.CSharp] --> Scaffold
    TPH[RaC.Templates.PHP] --> Scaffold
    TPS[RaC.Templates.PowerShell] --> Scaffold
    TPY[RaC.Templates.Python] --> Scaffold
    TRS[RaC.Templates.Rust] --> Scaffold
    SCT[RaC.Scaffold.Tests] --> TTS
    SCT --> TCS
    SCT --> TPH
    SCT --> TPS
    SCT --> TPY
    SCT --> TRS
    SCT --> RR
    Checks --> RR[Result.Rac]
    Checks --> SR[Saga.Rac]
    Checks --> ST[Saga.Tests]
    ST --> SR
    ST --> S
    BR --> B[Builder.CSharp]
    B -. package .-> R[Result.CSharp]
    RR --> R
    SR --> S[Saga.CSharp]
    BR --> SDK[RaC.Sdk]
    RR --> SDK
    SR --> SDK
```

| Product | Native specification | Requirements and criterion descriptions |
| --- | --- | --- |
| [Builder](examples/Builder/Builder.CSharp/Builder.CSharp/Code.cs) | [BuilderSpecification](examples/Builder/Builder.Rac/Builder.Specification.cs) | [9 requirements, 46 criteria](examples/Builder/Builder.Rac/Builder.Requirements.cs) |
| [Result](examples/Result/Result.CSharp/Result.CSharp/Code.cs) | [ResultSpecification](examples/Result/Result.Rac/Result.Specification.cs) | [8 requirements, 37 criteria](examples/Result/Result.Rac/Result.Requirements.cs) |
| [Saga](examples/Saga/Saga.CSharp/OrderSaga.cs) | [SagaSpecification](examples/Saga/Saga.Rac/Saga.Specification.cs) | [12 requirements, 11 criteria](examples/Saga/Saga.Rac/Saga.Requirements.cs) |

Result and Builder are the FrenchExDev libraries: their READMEs, [Result](examples/Result/README.md) and [Builder](examples/Builder/README.md), say where the copies come from. A consumer of Builder ships Builder.CSharp and Result.CSharp. [Directory.Build.targets](Directory.Build.targets) rejects direct RaC project and package references by naming convention in product projects. [RaC.Checks](tests/RaC.Checks/Program.cs) also inspects compiled assembly references.

## Identity and bindings

The specification class identifies its subject. `BuilderSpecification` formats as `BUILDER`. The feature class `FEAT_BUILD` declares the requirements it satisfies and formats as `FEAT-BUILD`. Neither needs an empty ID record.

`Operation.Bind((Reference<string> r, string value) => r.Resolve(value))` captures the actual method without executing it. Removing or changing the signature breaks compilation. The method name produces `OP-RESOLVE`. Renaming a method can change the external ID. Overloads would derive the same ID, which the checks reject, so each one gets its own name: `.Named("MAP-TYPED")` gives `OP-MAP-TYPED`. An operation belongs to the product's assembly, on any of its types, such as an extension method.

A specification's `Names` gives a type or a method the name that the other languages use, where the C# name cannot serve, such as three types named `Result` or overloads in a language without them. Roslyn indexes the code that source generators add to a specification, such as the builders of Builder.Rac's `[Builder]` classes.

Requirement classes and acceptance description records keep stable numeric prefixes across descriptive suffix changes. The compiler resolves typed relationships. A criterion's description holds the review context and its Verify method exercises the product. The SDK separates [requirement metadata](src/RaC.Sdk/Requirements.cs), [verification policy](src/RaC.Sdk/Verification.cs) and [latency obligations](src/RaC.Sdk/Measurements.cs).

## Query the graph

The [static reader](src/RaC.Frontend/StaticReader.cs) reads the structure of each specification from its sources with Roslyn, without loading or running it: concepts, typed relationships including declarations that have no test runs, and the positions of their declarations and references. It compiles each project again from the sources, references, analyzers and conditional symbols that the build recorded in `rac.inputs`. A declaration that only running it could read, such as an `Applicability` computed by a method, is reported as RAC307 instead of being guessed. The [native compiler](src/RaC.Compiler/NativeCompiler.cs) still loads the compiled specifications to run the checks, and the trace fails if what it reads differs from the sources. RaC.Frontend takes Roslyn from NuGet, at the version of [Directory.Packages.props](Directory.Packages.props). The product projects do not reference it.

`rac graph --framework net10.0` prints what the sources of the last build declare, and its diagnostics. `rac lsp` serves the same graph to an editor, reading the text of open files as it changes, and computes the edits that the diagram asks for. It builds and reads the specification projects that the workspaces' `.rac-scaffold.json` files name, with their test projects, such as `tests/Saga.Tests` for `Saga.Rac`, or those given with `--project`, and what they reference; with none named, every specification of the solution. Add `--target rac` to run it in the rac container. The container builds `rac` and those projects, only for the framework that the server reads (`-p:RacFramework=<framework>`), and keeps its build in named volumes, `rac-build-rac-<framework>-<hash>` and its registry beside it, so that the next start builds only what changed, and nothing when the fingerprint of the files that the build reads is the one of the last build; `--discard-build` builds from the start and drops the build with the container. See [The container's build](tools/vscode-rac/README.md#the-containers-build). With `--rebuild-on-change`, the server builds again the projects of each source, project file or `Directory.*` file that the editor reports as changed on disk, and reads the workspace again when the build changed its manifests. See [Builds after a change](tools/vscode-rac/README.md#builds-after-a-change).

After running the checks from this repository, query the latest snapshot from the solution root.

```powershell
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- summary
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- links RetrySwitch
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- impact SAGA:REQ-009 --json
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- impact RESULT:OP-MAP --trace .rac/trace.net10.0.json
```

Use a qualified ID, a unique symbol name, or a repository-relative C# path with 1-based line and column. `links` lists adjacent edges in both directions. `impact` follows reverse dependencies and explains one shortest path per affected node. Changing REQ-009 affects two latency checks. Its feature merits review, but other criteria on that feature do not automatically require reruns. This is potential impact based on declarations and static references. Only native check results are observations.

## Follow a feature in VS Code

Run the checks, then use [RaC Links](tools/vscode-rac/README.md). Hold Shift and hover over `FEAT_PAYMENT_RETRY` on Windows for a local Mermaid diagram with named, directed relationships. Choose **Explore diagram** to open the diagram editor: double-click a concept to see its neighbors, Ctrl-click it to open its declaration, and declare or withdraw relations such as **satisfies** directly in the diagram, which edits the C# source in the editor, unsaved. The diagram follows what you type in C# without a build: it is drawn by `rac lsp`, on the host or in the rac container. Ctrl+click the symbol, or use **RaC: Show Related Symbols and Evidence**. Follow the links in either direction between `REQ_006_Retry_Rejected_Payment_Once`, the feature, `RetrySwitch`, `OrderContext.PaymentRetry`, `OrderSaga.Handle`, `RetryFirstRejection` and the run record. Feature-to-method links come from explicit `Operation.Bind(...).For<TFeature>()` declarations.

The [runner](tests/RaC.Checks/Program.cs) writes local, unsigned schema 2 snapshots to `.rac/trace.net10.0.json` and `.rac/trace.net11.0.json`. Each records, for every test with evidence, a digest of the concepts its evidence rests on, so that the diagram can tell which results were produced on other code. Use **RaC: Show Change Impact** for the same graph traversal as the CLI. Rebuild and rerun after editing indexed source files. The default command fails on native failures. Add `-- --require-complete` to the dotnet run command to also reject pending checks. This checks execution completeness only.

## What the checks establish

- Builder runs 49 native checks for its 46 criteria against Builder.CSharp: single and concurrent builds, validation before instantiation, cycles through the visited objects, references, the list and dictionary builders, and the builders that the source generator writes for the `[Builder]` classes of [Builder.Targets.cs](examples/Builder/Builder.Rac/Builder.Targets.cs).
- Result runs 98 native checks for its 37 criteria. A generic check runs once per combination of integers and strings. The invariants check the functor and monad laws, concurrent reads and the error merging of `Combine`. The examples use deterministic sample values. They do not exhaust the input space.
- Saga runs seven synchronous checks across two contexts for ten executions. The context is fixed for the order. The reservation checks run in both configurations. They include a reservation for another order. Retry checks include a stale rejection and run only when enabled. Each compensation flow has an explicit guard. In Rust, TypeScript, Python, PHP and PowerShell, the same seven criteria pass in their tests, and eight breakages of each product are caught by the criteria that must catch them.
- Six obligations remain pending in each framework run. Both configurations require reference-environment latency measurements, a durable crash/restart test and independent replay. The native checks observe emitted messages and cannot establish committed effects, actual delivery deadlines, inspection results or compliance.

See [PLAN-CSharp.md](PLAN-CSharp.md) for the separation between these native checks and the planned portable compiler, oracle and evidence gate.

## License

RaC is licensed under the [MIT License](LICENSE). The template packs that write files into your projects, such as [RaC.Templates.CSharp](src/RaC.Templates.CSharp/LICENSE), [RaC.Templates.PHP](src/RaC.Templates.PHP/LICENSE), [RaC.Templates.PowerShell](src/RaC.Templates.PowerShell/LICENSE), [RaC.Templates.Python](src/RaC.Templates.Python/LICENSE), [RaC.Templates.Rust](src/RaC.Templates.Rust/LICENSE) and [RaC.Templates.TypeScript](src/RaC.Templates.TypeScript/LICENSE), are under MIT-0, so the generated files owe RaC nothing, not even a notice. So is the output of the few templates that RaC.Scaffold holds for the files of Git and RaC, such as `.gitignore`. [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists the software it ships or uses, with the licenses.
