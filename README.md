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

## Design a system before its programs

`rac design` starts from a system that exists only in SysML v2 text. It splits the system into software plans, derives one UML design per plan, and generates a product from an accepted design. It needs no specification and no code: [PLAN.RAC.MODELING.md](PLAN.RAC.MODELING.md) describes the whole path, and this section says what exists today.

A system workspace holds a manifest next to the system, as [the Saga fixture](tests/RaC.Modeling.Tests/Fixtures/Saga/models/plans.yaml) does:

```yaml
schema: 1
system: system/Saga.sysml
libraries:
  - path: lib/Rac.sysml
    sha256: 8f7f19db8138947db6985d9b0406ca9aecded854681239f3e0a51c4690a76768
external: [part-inventory]            # another team's: a boundary in the designs, and no project
packages:
  - id: contracts
    name: Contracts
    items: [item-request-payment, item-payment-rejected]
plans:
  - id: orders
    name: Orders
    usage: part-orders
    imports: [contracts]
    targets: [csharp, rust, typescript]
    realization: component            # the component is its own class
```

Every ID is a persistent ID that the system gives with `@Id { id = "part-orders"; }`, the metadata of the [Rac library](src/RaC.Interchange.Sysml/Library/Rac.sysml). A name can change, an ID cannot. The allocations themselves stay in SysML: the manifest only groups their targets. [rac-plans.schema.json](meta/rac-plans.schema.json) describes the file.

```powershell
rac design check models/plans.yaml                       # reads, allocates and derives in memory; says what blocks
rac design derive models/plans.yaml --diff               # what the designs change since the accepted baseline, and a token
rac design apply models/plans.yaml --proposal <token>    # writes .rac/models and models/baseline.json
rac design generate models/plans.yaml --plan Orders --target csharp --diff
rac design apply models/plans.yaml --proposal <token>    # writes Contracts.CSharp and Orders.CSharp
rac design inspect models/plans.yaml --from csharp --plan Orders --diff
rac design apply models/plans.yaml --proposal <token>    # changes the system text or the refinement of Orders, derives and accepts
```

Every command but `apply` only reads files. A preview ends with a token that names the operation, the selection and a digest of the inputs and of what is proposed. `apply` computes the proposal again and writes nothing when it is no longer the one that was reviewed. The exit code is 0 for a clean result, 1 for pending changes, 2 for invalid inputs and 3 for conflicts. `--json` gives the same answer to a program.

| Step | What it does |
| --- | --- |
| Read | [RaC.Interchange.Sysml](src/RaC.Interchange.Sysml/SUPPORT.md) reads a subset of SysML v2 text and locates every error. What is outside the subset stays in the source and is reported. |
| Allocate | Each part usage is software of one plan, external or deferred. Each flow needs exactly one provider, each allocated action a binding (`Rac::Call` or `Rac::Message`), and each item that two plans exchange one owner, which both import. A missing or a competing owner blocks everything, and an output that nothing consumes is a warning. |
| Derive | One [UML resource](src/RaC.Interchange.Uml/SUPPORT.md) per plan and per shared package, under `.rac/models`, with `trace.json`, `trace.md` and Mermaid views. Git ignores that folder: RaC makes it again from what is committed. |
| Accept | `models/baseline.json` holds the facts that were accepted, the digests of the inputs and the IDs that were removed. Commit it. Without it, every element is a first binding to review. |
| Generate | The plan and each shared package that it imports become workspaces of the target language (C#, PHP, PowerShell, Python, Rust or TypeScript): the types of the design without their bodies, and one failing test per verification case of the requirements that the plan realizes. A file of yours is never changed. |
| Inspect | The C#, the PHP, the PowerShell, the Python, the Rust or the TypeScript of the plan and of its packages is read, without a build, and compared with its design and with what it last agreed with. A difference that a tested rule can take back is a proposal for the owner of the fact. Every other difference is a finding that names the decision. |

A rename with the ID intact is one changed `name`, with the plans that use the element in the impact. Requirements stay in SysML: the trace names what realizes and what verifies each one. The operation that the system binds, such as `SAGA:OP-HANDLE`, is the one that the generated method throws with until someone writes it.

Each language reads the packages of a plan from the `Registries` folder that `rac publish` fills, as the golden workspaces do. For C#, the plan binds version 0.1.0 of each package that it imports, and its `nuget.config` reads that package from `.rac/registry` of its workspace, where `rac test` copies `Registries/.nuget/feed` before each run:

```powershell
.rac/bin/rac publish --workspace Contracts.CSharp   # dotnet pack in the container, then fills Registries/.nuget/feed
.rac/bin/rac test --workspace Orders.CSharp         # SAGA:AC-RETRY-001 fails until someone writes it
```

Without a container, pack the package into `.rac/registry` yourself and build with the .NET SDK of the computer, as [the script](scripts/Test-DesignGeneration.ps1) does by default: `dotnet pack Contracts.CSharp/Contracts.CSharp -c Release -o Orders.CSharp/.rac/registry`. Its `-Container` switch takes the first way.

### Messages on the wire

A shared package holds the messages that the plans exchange, so every language must write and read them the same way. Each generated package has a codec of its records of values (text, booleans, 32-bit integers and numbers): `_wire.py` in Python, `wire.ts` exported as `./wire` in TypeScript, `pub mod wire` with serde_json in Rust, the class `Wire` in PHP, and `Wire.g.cs` in C# and in the C# types of a PowerShell module. A message is one JSON object whose keys are its attribute names, such as `orderId`, in their order. A program refuses a text that is not an object, a missing key, a value of another type, and an integer that is not a whole number from -2³¹ to 2³¹-1 (`3.0` is the integer 3). It ignores a key that it does not know, so that a message can gain an attribute before every program reads it. RaC rewrites the codec. Inspection does not read it, since it is not part of the design.

Examples go beside the manifest, in `models/payloads/<Message>/valid/*.json` and `invalid/*.json`, named in lower-case words joined by `-`. Each one becomes a test of the package in each language. A valid payload is decoded and encoded again, which must give the same JSON value as RaC's reference does. An invalid one must be refused. `rac design generate` checks each payload against the reference first: a valid one that breaks a rule, an invalid one that breaks none, or a name that a language cannot make a test of is an error, which blocks the generation. An inspection that proposes to change the type of a field warns about each payload that the new type contradicts: correct those payloads before you generate again.

`scripts/Test-PayloadExchange.ps1` generates the package in the six languages from a copy of the fixture, runs the linters of each one, and runs its tests. All of them must pass. Every language then agrees with the same reference on the same payloads, so any two of them can exchange these messages. The script does not send a message between two running programs.

### Behavior: states and scenarios

A part definition can exhibit a state, and a verification case can tell its scenario as messages between the parts, in order:

```sysml
part def OrderCoordinator {
    exhibit state retry : PaymentRetry { @Id { id = "order-coordinator-retry"; } }
}
state def PaymentRetry {
    in paymentRetry : Boolean;
    entry; then charging;
    state charging;
    state retrying;
    transition retryOnce
        first charging
        accept rejection : PaymentRejected
        if paymentRetry and rejection.attempt == 1
        then retrying;
}
verification <'AC-RETRY-001'> retryOnlyOnce {
    objective { verify retryRejectedPaymentOnce; }
    message firstRejection of PaymentRejected from system.payments to system.orders;
    message retry of RequestPayment from system.orders to system.payments;
    first firstRejection then retry;
}
```

The state becomes a UML state machine of the component, whose transitions are triggered by a call of the operation through which the component receives what they accept. A guard stays SysML text: RaC evaluates no expression. A transition that accepts what no port of the part receives blocks the plan. The scenario becomes an interaction in each plan that realizes a requirement that it verifies, with the messages in the order of the successions. The views gain `<Plan>.<State>.states.mmd` and `<Plan>.<scenario>.sequence.mmd`, and the trace lists the messages of each verification case. The verification case is still one pending test, which fails with its ID until someone writes it: RaC writes no test from a scenario. SysML2Tools agrees with RaC on the states, the transitions, their guards and the messages, and uml4net reads the state machine and the interactions.

A state can say what it performs when it is entered, while it is in and when it is left, with one `entry action`, `do action` and `exit action`. An action definition orders its own actions with successions:

```sysml
action def AskAgain {
    action countAttempt;
    action requestPayment;
    first countAttempt then requestPayment;
}
state def PaymentRetry {
    state retrying {
        entry action askAgain : AskAgain;
        exit action note;
    }
}
```

Each action becomes an activity of its state in UML, which calls the activity of its action definition when one types it. That activity has an action for each action of the definition and a control flow for each succession, from an initial node to a final node. A definition with several actions and no succession gives a warning and no flow, since its text does not say their order. The views gain `<Plan>.<Action>.activity.mmd`, a flowchart, and the state diagram shows `entry / askAgain` in its state. Nothing of an activity reaches the code yet: what the code gets of it waits until a test says what it must do.

### Take a change of the code back

Once the code exists, people change it. `rac design inspect --from csharp --plan Orders`, `--from rust --plan Orders`, `--from php --plan Payments`, `--from powershell --plan Payments`, `--from python --plan Payments` or `--from typescript --plan Orders` reads the sources of Orders and of the packages that it imports, and tells what they ask of the design. Only public declarations are read: a private cache or the body of a method is not part of a design. Each difference is one finding, with the file and the line of the declaration:

| Finding | When | What `apply` does |
| --- | --- | --- |
| `proposal` | Only the code changed, and a rule takes the change to the owner of the fact. | Writes it there. |
| `out-of-sync` | The system changed, and the code still has what it agreed with before. | Nothing. The finding shows the change to make in the code. For C#, TypeScript and Python, `rac design patch` makes it. |
| `conflict` | The system and the code both changed the same field, each its own way. | Nothing, for any finding, until one side gives way. Exit code 3. |
| `ambiguous` | The difference has two readings, such as a field that is gone and another that is new. RaC never matches by name. | Nothing. The finding names the decision: give `--decide RequestPayment.Tries=rename` to `inspect`, then the same to `apply`, and the element takes the new name where the system declares it and keeps its ID. A new type that comes with the rename is a second proposal. |
| `unmapped` | No rule takes the difference back: a new type of a shared package, a changed signature of an operation that the system allocates, a public field of a component class. | Nothing. The finding says where to make the change. |

Five rules write, and each is tested on the Saga fixture:

- **A public method added to the component class** becomes an operation in `models/design/Orders.design.uml`, the refinement file of the plan. It stays local to Orders. Nothing of it becomes an obligation of the system: only an explicit binding in SysML does that.
- **A new public record or enumeration of a plan** becomes a data type or an enumeration of the same refinement file, with IDs such as `orders.design.order-note`. Generation writes it in every language as it writes the system's types. A change of it in the code gives it again, whole. A new type of a shared package stays a finding: the system owns what plans share.
- **A new field of a value** of a shared package, such as `string? Currency`, becomes an attribute of the item in the system, on a line of its own before the `}` of the item, with the ID `request-payment-currency`.
- **An optional value or a list** of the type that the design has, such as `int?` or `IReadOnlyList<int>` for an `Integer`, becomes the multiplicity of the SysML attribute: `[0..1]` or `[*]`.
- **A changed type of a field of a value** goes through the UML property to the SysML attribute that owns it. The type name is the only text that changes in the system file: the line ends, a byte order mark and the comments of its author keep their bytes. The finding lists every plan that uses the field with its languages, whichever plan was selected, and the verification cases to run again.

`rac design apply` with the token of the inspection writes the inputs, derives the designs again and accepts them as the baseline, in that order and under a journal. When a write fails, every file gets its bytes back and the baseline does not move. When the process dies, the next `apply` restores the files before it reads them. A proposal is refused when the designs have changes that nobody accepted yet, so that the review of one change never carries another.

Each workspace holds `.rac-design.json` next to `.rac-scaffold.json`: the name and the type that each declaration last agreed with. It is what tells code that changed from code that did not follow a change of the system. `rac design generate` writes it for the types that it creates, and an applied inspection updates it. Commit it with the code. A workspace without one is compared with the baseline alone.

`rac design inspect --from uml --plan Payments --in <dir>` reads UML files that another tool may have changed, such as those that `rac design derive --out <dir>` wrote. A changed `name` or `type` of an element that one SysML element owns goes back to the system text, and an operation added to a component goes to the refinement file. An export that nobody changed gives no finding. `--out` also writes `.rac-uml.json`, what the files held then: a change of the system since the export is out of sync, to export again, and not a proposal to undo it. Keep the record with the files.

PHP is read by PHP itself: `rac design inspect --from php` runs [a reader](src/RaC.Templates.PHP/Reader/declarations.php) over `packages/<package>` with the tokenizer of the PHP toolchain, the installed `php` on Windows when there is one, and the toolchain container otherwise. The reader writes the declarations it found, with their lines and columns, to `.rac/inspect/php-declarations.json`, which is used again while the sources stay the same. A file that PHP cannot parse stops the inspection with its line. The PHP is mapped back to the design that it was generated from: a `final readonly class` is a value with the promoted parameters of its constructor as fields, a getter is a property, the PHPDoc `list<T>` and `array<K, V>` give the collections, and an `int` is an `Int64` where the design has one. PHP has one more ambiguity than C#: a new public method that takes nothing and returns a value can be a property or an operation, and the finding asks which. A constant, a trait, a public property and an `extends` of a type are not read, and are reported as such.

Rust is read by syn, the parser of Rust's own macros: `rac design inspect --from rust` writes [a small reader](src/RaC.Templates.Rust/Reader/main.rs) with its `Cargo.lock` to `.rac/inspect/rust`, where cargo builds it once and runs it over `crates/<crate>/src`, with the installed cargo on Windows when there is one, and the toolchain container otherwise. The first run downloads syn and builds the reader, which takes about half a minute; the next ones use what was built. A type is public when lib.rs gives it with `pub use`, or when its module is `pub`. A struct with public fields is a value, and one with functions a component: a function of `&self` without parameters is a property, and one of `&mut self` an operation, so Rust has none of the ambiguity of PHP. A `Vec` is the list that the design has at the same place, a parameter with a default is an `Option`, and the `/// SAGA:OP-HANDLE` comment of a function is the operation of the system that it realizes. A generic type, a tuple struct, a trait that provides functions (an abstract class of the design) and the traits of the standard library that a struct implements beyond `Error` are not read, and are reported as such.

A PowerShell module is read in two parts, and never imported. PowerShell's own parser reads its classes and enumerations, in [a script](src/RaC.Templates.PowerShell/Reader/declarations.ps1) that runs with the installed `pwsh` on Windows and in the toolchain container otherwise; a type that only the module loads, such as one of its C# types, is no error there. RaC's C# reader reads the C# types of `Types/`, which the module compiles, under the namespace `<Module>.PowerShell`. PowerShell ignores case, a parameter named like an automatic variable takes `Value` after its name, and a class that can be absent is written as the class: the design says which it is. A `hidden` member is not part of the module. A public property of a class and a function of the module are not read, and are reported as such.

Python is read by its own `ast` module, in [a script](src/RaC.Templates.Python/Reader/declarations.py) that parses the package and never imports it. It runs with the installed `python` on Windows when it is the toolchain's version or newer, and in the toolchain container otherwise: Python 3.15 writes the lazy imports that close a cycle between modules, which an older `ast` cannot read. The types that `__init__.py` gives are public. A frozen dataclass is a value, a `Protocol` an interface, a class that extends `Enum` an enumeration, and `type X = A | B` a family. A `@property` is a property, with its setter when it can be set, `__init__` and the class methods `create` and `with_…` that return `Self` are constructors, and a name that begins with `_` is protected, so a private change is no part of the design. `int` is the integer that the design has at the same place, `T | None = None` a parameter with a default, and a docstring of one word such as `SAGA:OP-HANDLE` the operation that a method realizes. A generic type, a special method such as `__getitem__`, and an attribute of a class that is not a dataclass are not read, and are reported as such.

TypeScript is read by its own parser, which builds a syntax tree and checks nothing. The workspace's TypeScript 7 gives its tree only through an API that it calls unstable, so [the reader](src/RaC.Templates.TypeScript/Reader/declarations.mjs) has its own `package.json` and `package-lock.json`, which pin `typescript` 6.0.3, the last version written in TypeScript, for the same language. npm installs it once in `.rac/inspect/typescript`, and Node runs the reader, with the installed Node on Windows and in the toolchain container otherwise. The types that `index.ts` exports are public, and a module that it exports as a namespace is a module of functions. A constant object `as const` with a type of the same name is an enumeration, a union of classes a family, and a class with read-only fields that its constructor sets a value when the design says so. A getter is a property, with its setter when it can be set, and `create` and `with…` are the constructors that the class does not declare. A member that is `private` or begins with `#` is no part of the design. A `number` is the number that the design has at the same place, an optional parameter one with a default, and a `/** SAGA:OP-HANDLE */` comment the operation that a method realizes. A generic type, an array or a map that a class extends, and the members that make an object iterable or awaitable are not read, and are reported as such.

Three scripts check this path with tools that RaC did not write. `scripts/Test-ModelInterchange.ps1` reads the system with RaC and with SysML2Tools, and compares what each resolved. `scripts/Test-DesignGeneration.ps1` generates Orders from a copy of the fixture that holds no code, builds it against the package of Contracts with the installed .NET SDK, checks that the pending test fails with its ID and its reason, and that a second generation changes no file. `scripts/Test-DesignInspection.ps1` then changes that C# and the payloads of the changed message, inspects it, applies the proposals and checks that the system text differs by one type name, that inspect and derive are clean afterwards, and that generate rewrites only RaC's own files (the codec and the tests of the payloads) before it is clean too. It then builds the C#. `-Container` makes `Test-DesignGeneration.ps1` publish the package with `rac publish` and test in the container, as the other languages do. With `-Target php`, both scripts do the same for Payments: the PHP workspaces pass PHPStan and PHP-CS-Fixer, the pending check fails with its ID, a private change and an ambiguous method change nothing, and the changed field and the new method become the two proposals. With `-Target powershell`, they do it for Payments: the modules pass PSScriptAnalyzer and Pester, a hidden member changes nothing, and a renamed field of a C# record is ambiguous. With `-Target rust`, they do it for Orders: the crates pass Clippy and rustfmt, a renamed field is ambiguous, and the reader must write what the tests have as fixtures. In each language other than C#, `Test-DesignInspection.ps1` also inspects four changes of RequestPayment with the real parser, and undoes each: a new optional field, an optional value, a list, and a rename given with `--decide`. Each must be one proposal with the same edit of the system as from C#. A decided rename reads the code a second time, against the design as the rename makes it, so that what a language does not say, such as whether a TypeScript `number` is an integer, comes from the member that the new one replaces. A rename that also changes the type gives two proposals. `scripts/Test-PayloadExchange.ps1` checks the codecs of the shared package in the six languages against the payloads of the fixture. The tests of [RaC.Modeling.Tests](tests/RaC.Modeling.Tests) read the UML files with uml4net, and read the compiled C# back as the model that it was written from.

`rac design patch <manifest> --plan Orders` makes the C# of a plan, and of the packages that it imports, follow a change of the system that `inspect` shows as out of sync. A rename is Roslyn's own, over every C# workspace of the system, so that each use of a field of Contracts in Orders follows it, and a type keeps its file name: `RequestPayment.cs` becomes `PaymentRequest.cs`. A new type or multiplicity changes the declaration only, as the generator writes it: the code that uses the member is yours to adapt. RaC's own files, such as the codec, are not patched: `rac design generate` writes them again. The patched code is read again in memory, and patched again when a rename hid a new type, before anything is written. `--diff` shows each changed line, and `rac design apply` with the token writes the files and the record of what the code agrees with, reads the code once more, and gives every file its bytes back when it still does not follow. Nothing is patched while the system has changes that nobody accepted. `Test-DesignInspection.ps1` renames a field in the system that Orders uses, patches, generates and builds.

`rac design patch <manifest> --plan Orders --target typescript` does the same for TypeScript, with the language service of the `typescript` package that the reader pins: every use of the field in every TypeScript workspace of the system follows it, with the parameter of the constructor that sets it, and a renamed type moves to the module of its new name with each import of it. A new type is written as the generator writes it, unless it names a type of a product, which the file would have to import. The workspaces are copied to `.rac/patch`, patched there and read again with TypeScript's parser before anything is written, and the copy is removed. `Test-DesignInspection.ps1 -Target typescript` renames the field that a private method of Orders uses, patches and generates.

`--target python` renames members with the rename of the language server of the `pyright` package that RaC pins, which node runs over every Python workspace of the system, each package found in its `src` folder: the uses through a type annotation and the keyword arguments of a constructor follow, in every workspace. Pyright renames a class but not the module named after it, so a renamed type is refused with what to do. A field takes the annotation that the generator writes, unless it names a type of a product. Pyright is installed once in `.rac/patch-tools/python` on Windows, and runs in the TypeScript container elsewhere. `Test-DesignInspection.ps1 -Target python` renames the field that a private method of Payments uses by a keyword argument, patches and generates.

Not there yet: a patcher for PHP and Rust, whose renames by meaning run only in a language server inside their containers, and for PowerShell, whose scripts use members by name at run time; code from an activity, and the forks, joins and decisions of an activity.

## Exchange requirements with ReqIF

A requirements management tool such as DOORS, Polarion or ReqIF Studio reads and writes [ReqIF](https://www.omg.org/spec/ReqIF/). RaC writes the requirements of a C# specification or of a SysML system as a ReqIF file with [ReqIFSharp](https://www.nuget.org/packages/ReqIFSharp), and takes back what the tool changed as reviewed proposals, as it does for code:

```powershell
rac reqif export --spec SAGA --out saga.reqif                    # the C# specification of Saga.Rac, from its last build
rac reqif inspect --spec SAGA --in saga.reqif --diff             # what the tool changed: findings, edits and a token
rac reqif apply --spec SAGA --in saga.reqif --proposal <token>   # writes the characters of each value, nothing else

rac design export models/plans.yaml --reqif saga.reqif           # the requirements of the system, once accepted
rac design inspect models/plans.yaml --from reqif --in saga.reqif --diff
rac design apply models/plans.yaml --proposal <token> --in saga.reqif
```

Both paths write the same file for the same requirement. Its ID, such as `SAGA:REQ-006`, is its `ReqIF.ForeignID`: RaC finds an object by it, and a type or an attribute by its `LONG-NAME`, never by an identifier, which a tool may regenerate when it saves. The classification uses the names of RaC.Sdk on both paths: a C# requirement states it with `Classification => new(Level.Software, Priority.Could)`, a SysML one with `@Requirement { kind = Kind::Functional; level = Level::Software; priority = Priority::Could; }`, the metadata that the [Rac library](src/RaC.Interchange.Sysml/Library/Rac.sysml) defines. What verifies a requirement and what satisfies it go with it, as objects of the file with their relations.

The export also writes `.rac-reqif.json`: beside the specification project for C#, in `models/` for a system. It is what the file and RaC last agreed on, and the first of the three sides that an inspection compares, with RaC as it is and with the file. Commit it. A change that only the tool made is a proposal, one that only RaC made since the export is `out-of-sync` (export again), and one that both made is a `conflict`, which blocks every write.

| What the tool changed | C# specification | SysML system |
| --- | --- | --- |
| The text of a requirement | The string literal of `Statement` | The `doc` of the requirement |
| Its name | The string literal of `Title`, when the class overrides it | The name of the requirement, wherever the system uses it |
| Its kind, level, priority or status | The enumeration member that the class writes | Its `@Requirement` metadata, added when it has none |
| The text of what verifies it | The `How` of the criterion | The `doc` of the verification case |
| A relation, such as `satisfies` or `verifies` | Added to or removed from the base list, as the diagram does | A finding: an allocation is a decision of the system |
| A new or a removed object | A finding, with the class to paste for a new requirement | A finding, with the SysML to paste |

Everything else is a finding that says where to make the change, such as a title that the class does not override: its name after the ID is its title. RaC never deletes what a tool removed. `apply` writes under a journal, so that a failure gives every file its bytes back, and keeps the line ends and the byte order mark of each file. What ReqIF keeps and loses is in [RaC.Interchange.ReqIF](src/RaC.Interchange.ReqIF/SUPPORT.md): formatted text becomes plain text, and the attributes, relation groups and attachments of a tool are not read.

`scripts/Test-ReqifExchange.ps1` exports Saga from both paths, checks that they agree on `SAGA:REQ-006`, saves each file as a tool would (a new text, a new priority and a new identifier for every element), then inspects, applies and checks that only those lines changed and that a second inspection is clean. No other ReqIF tool has read these files yet.

## Package registries

A product takes another product of this repository as a package, as it would outside the repository. [Registries](Registries) holds one local registry per language. Each is a folder that the language's package manager reads by itself, so there is no server to run. Git ignores the packages.

### C#

The build publishes and restores by itself. `Registries/.nuget` holds:

| File | Content |
| --- | --- |
| [nuget.config](Registries/.nuget/nuget.config) | The packages that come from the local feed. Everything else comes from nuget.org. Every project restores with this file. |
| [Publish.targets](Registries/.nuget/Publish.targets) | The products that others use. Each restore packs them first, so a new clone builds with one command. |
| `feed/` | The packages. Git ignores them. |

A C# workspace that the build does not know names its products in `rac.toolchain.json`, as the other languages do below; a product workspace that `rac scaffold` or `rac design generate` writes names its own. `rac publish` packs them in the container into `feed/`, and `rac test` copies that folder to `.rac/registry` of each workspace, where the `nuget.config` of a plan that `rac design generate` writes reads its packages.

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
