# Scaffolding as code for RaC

**Proposal for milestone 5.** `rac new` and `rac scaffold` use the same template packs. A template is a C# class, not a text file: RaC is "anything as code". Language conventions live in a pack for each of C#, TypeScript, PowerShell, Rust, PHP and Python. Start with one real criterion in all six languages, then expand to full workspaces.

[PLAN-CSharp.md, Part I](PLAN-CSharp.md#part-i--c-architecture) governs this design. C# remains the authoring language. This milestone produces buildable skeletons whose acceptance tests fail on purpose. It cannot translate arbitrary `Verify` bodies, run a portable oracle or establish compliance.

Confirmed choices:

- **Test frameworks:** MSTest with Microsoft.NET.Test.Sdk, Vitest, Pester 6 (6.3.0 or later), Rust's built-in tests, PHPUnit and pytest.
- **Versions:** latest stable for every dependency.
- **Tooling:** property/fuzz, coverage, mutation and lint/format tools in every pack.
- **Output:** `targets/<target>/<component>/` by default, overridden by `--out`.
- **Languages:** TypeScript first, end to end. PHP next, then the others.
- **Toolchains:** Linux runs use Docker or Podman containers, including RaC's own build. Windows runs use installed tools, and both can run on one computer (§8.1, §8.2).
- **Configuration:** `rac.toolchain.json` sets the platforms, versions and images of each workspace (§8.2). `.container.yaml` sets the engine, Podman or Docker, and its machine (§8.3). A workspace can have its own of both.
- **Idioms:** a spec declares concepts, and transformers write them idiomatically in each language (§2).
- **Packages:** RaC's libraries are published as NuGet packages, through a local feed first (§6.1).
- **Templates are code:** each pack is a C# project, `RaC.Templates.<Language>`, built on the `RaC.Scaffold` engine. A team changes a template by deriving a class in its own project (§3.2).

## 1. What a developer does

```powershell
# Start with one requirement, feature, operation and acceptance criterion.
rac new Sample --target all

# Preview an existing specification, then create the six workspaces.
rac scaffold --spec examples/Result/Result.Rac/Result.Rac.csproj --target all --diff
rac scaffold --spec examples/Result/Result.Rac/Result.Rac.csproj --target all

# Use a team's own TypeScript pack: a C# project that derives the built-in profile (§3.2).
rac new Preview --target typescript --pack tools/Team.Templates/Team.Templates.csproj --diff
rac scaffold --spec examples/Result/Result.Rac/Result.Rac.csproj --target typescript --pack tools/Team.Templates/Team.Templates.csproj
```

Running `scaffold` again leaves the six existing Result tests alone. Add a seventh criterion to the spec, rebuild it and rerun. The new test uses the team's template, the ID catalogue updates, and the six earlier test files keep their exact bytes.

| Choice | Applies to | Meaning |
| --- | --- | --- |
| `--starter minimal` (default) | `new` | A shared example model. Add `stateful` and `process` starters after the six packs pass the same tests. |
| `--pack <project or assembly>` | Both | A project or assembly whose `[assembly: RacTemplatePack]` registers packs (§3.2). A pack with the name of a built-in one replaces it. Give it more than once to add several. |
| `--target csharp\|typescript\|powershell\|rust\|php\|python\|all` | Both | Language conventions, layout and tools. Names come from the pack registry. |
| `--profile <target>/<version>/<profile>` | Both | A profile of the target's pack (§3.2, §6), such as `typescript/ts7/vitest` or `csharp/csharp15/mstest`. Each target uses its default version and profile otherwise. |
| `--diff`, `--json` | Both | Preview without writing, and a machine-readable report. The two can be combined. |
| `--configuration`, `--framework`, `--spec-type` | `scaffold` / `new` | Pick the spec build output. |
| `--engine podman\|docker`, `--image <ref>`, `--platform linux\|windows`, `--version <key>` | `new`, `scaffold`, `test`, `run` | Override the workspace's configuration (§8.2, §8.3) for this run. `new` also writes them to the new workspace: the engine to its own `.container.yaml`, the rest to `rac.toolchain.json`. |

Define each starter once in C#. For `minimal`, use `Echo(string value)`, `REQ-001`, `FEAT-ECHO` and `AC-ECHO-001` ("returns the input unchanged"). The product method throws and the test fails with that ID.

- With `--target all`, the C# workspace includes the editable `.Rac` project that drives later `scaffold` runs.
- A standalone non-C# starter gets a local ID catalogue. For ongoing authoring, create the C# starter too.
- `scaffold` rejects `--starter`.

Use `targets/<target>/<component>/` for every pack. Directory names are PascalCase for C# and PowerShell, and kebab-case for TypeScript, Rust, PHP and Python. With a single target, `--out` is the exact workspace directory. With `all`, `--out` replaces `targets/`.

**[added] Agent contract.** `--json` follows `meta/rac-scaffold-report.schema.json`, written in the style of the existing [meta/](meta/) schemas. The report lists:
- per-target actions: create, update, preserve, conflict;
- open decisions with the affected IDs;
- capability gaps;
- exactly one next command.

The exit code is 0 when the files were written or previewed, 1 when the batch was blocked by decisions or conflicts, and 2 on usage or input errors (matching the existing CLI). An agent can therefore chain `scaffold`, then build, then test, without parsing text.

## 2. One model, one template pack per language

```text
new       → starter factory ─┐
                             ├→ ScaffoldModel → each selected pack → file plans
scaffold  → trusted C# spec ─┘                                      ↓
                                      report ← preview or apply ← validate and render
```

Dispatch `new`, `scaffold` and `templates` before the trace is loaded in [Program.cs](src/RaC.Cli/Program.cs), and keep `summary`, `links` and `impact` unchanged. Add `src/RaC.Scaffold` to [RaC.slnx](RaC.slnx) with references to Compiler, Graph and Sdk. Loading packs, reporting and file writes stay out of the packs.

```text
src/RaC.Scaffold/          the engine, closed: it holds no language, and only the templates of Git's and RaC's files
  Scaffolder         the registered packs; plans a workspace with one profile
  TemplatePack, Profile, FileTemplate, PackWorkspace   what a pack is made of (§3.2)
  Templates/         GitAttributes, GitIgnore and ToolchainFile, which every pack uses
  Model/             SpecLoader, ModelBuilder, ScaffoldModel, NeutralType, Starters
  Rendering/         Code (escaped text, built by an interpolated-string handler), StringLiteral, Manifest (JSON, XML), Toml (values), Report
  Languages/         ILanguage (identifier and literal escaping) and Naming
  Verification/      PackVerifier (golden files, byte for byte) and StandardFixtures
src/RaC.Templates.CSharp/       the C# pack, MIT-0: CSharpLanguage, CSharpPack, csharp14/mstest/ and csharp15/mstest/ (§3.2)
src/RaC.Templates.PHP/          the PHP pack, MIT-0: PhpLanguage, PhpPack, php84/phpunit/ and php85/phpunit/ (§3.2)
src/RaC.Templates.PowerShell/   the PowerShell pack, MIT-0: PowerShellLanguage, PowerShellPack, powershell76/pester/ and powershell77/pester/ (§3.2)
src/RaC.Templates.Python/       the Python pack, MIT-0: PythonLanguage, PythonPack, and python315/pytest/ (§3.2)
src/RaC.Templates.Rust/         the Rust pack, MIT-0: RustLanguage, RustPack, and rust1100/nextest/ (§3.2)
src/RaC.Templates.TypeScript/   the TypeScript pack, MIT-0: TypeScriptLanguage, TypeScriptPack, and ts7/vitest/ (§3.2)
src/RaC.Templates.<Language>/   one pack per language, the same way
src/RaC.Toolchain/      the container runner (§8.1–8.2), already used by rac test and rac run
src/RaC.Concepts/       concepts, roles and shapes (§2)
src/RaC.Scaffold.Files/ FilePlan, FileWriter: no RaC reference (§7)
src/RaC.Scaffold.Rac/   [added] the scaffolder's own requirements (§7)
```

The packs are compiled code, and only their golden files are embedded, with stable, slash-separated names. A packaging test runs the published `rac` in an empty directory, with no checkout and no network. A new C# workspace gets RaC.Sdk as a package (§6.1).

### Reading a native specification

- **Input.** Accept a trusted `.Rac.csproj` or a built DLL. A project is built in the C# container for `--configuration` (default `Release`) and a framework that `rac` can load, and its output is written under `.rac/`. A build failure is reported with the compiler's messages. New C# projects default to `net10.0`.
- **Loading.**
  - Load the spec in an isolated `AssemblyLoadContext` that shares RaC.Sdk and RaC.Graph, and resolve its other dependencies with `AssemblyDependencyResolver`.
  - Select the single concrete `Specification`, or require `--spec-type`.
  - Constructors and metadata getters can run trusted code, even during a preview. Never call `Verify` or product operations.
- **Criteria.**
  - Use [NativeCompiler](src/RaC.Compiler/NativeCompiler.cs) and [RacId](src/RaC.Sdk/Model.cs), and enumerate criterion nodes once by qualified ID.
  - Follow `checks`, `belongsTo` and `verifies`, and keep `satisfies` separate from `boundTo`.
  - Keep Why, When, Where and How, the requirement statements, guards and missing capabilities.
  - Generic instantiations and configurations share one stub.
- **Public API.**
  - Walk the subject's reachable public API, leaving out synthesized record members.
  - Match closed `Operation.Bind` calls to their definitions, so that [Result.Map](examples/Result/Result.Rac/Result.Specification.cs) keeps `T`, `U` and `E`.
  - Report unbound members.
- **Kinds.**
  - Classify each criterion as contract, invariant, scenario, process, measure or planned by walking its base chain. Any other kind is kept as `native` with a diagnostic.
  - [Saga](examples/Saga/Saga.Rac/Saga.Specification.cs) keeps seven processes, two latency measures and two planned checks. Its measures and planned checks fail with the outstanding obligation.

### Concepts and transformers

A C# type cannot be translated mechanically. `Result` is one class with an `IsOk` flag, but TypeScript wants a discriminated union and Rust already has an enum for it. So the spec says which **concept** a type plays, and a **transformer** writes that concept the way each language would.

```text
C# spec ──declares──→ concept ──lowers to──→ shape ──transformer──→ idiomatic C# / TypeScript / PowerShell / Rust / PHP / Python
                         ↑                                                        │
                         └───────────────── reader (rac check, §9) ───────────────┘
```

**Declaring a concept.** The declaration lives in the `.Rac` project, never in the product. It names real members, like `Operation.Bind`, so a rename breaks the build. This form compiled against the earlier `Result.cs` on 2026-12-16 and resolved all six members to their open generic definitions:

```csharp
Outcome.Of(
    success: (int value) => Result<int, string>.Ok(value),
    failure: (string error) => Result<int, string>.Err(error),
    isSuccess: r => r.IsOk, value: r => r.Value, error: r => r.Error)
    .Map((Result<int, string> r, Func<int, int> f) => r.Map(f))
```

**[added] Decided on 2026-12-16.**

- **C# models the other languages.** A `.Rac` project always references its C# product. The links in the VS Code extension come from that reference.
- **A project is a projection.** A language's transformer carries the structure both ways: RaC ↔ transformer ↔ project.
- **A missing concept is simulated.** When a language lacks a concept, its transformer writes a class that simulates it. It does not block the plan. This replaces the last row of §4.1 for concepts.
- **Types need no declared concept to be projected.** `ProductModel` describes enumerations, interfaces, records and classes as C# has them, and covers the three examples. `Outcome.Of` and the other declarations below remain an option for output that is more idiomatic than the simulated class.

**[added] Built.** `CSharpTransformer`, in the C# pack, has both directions. `Read` takes compiled C# types and gives a `ProductModel`. It lists everything that the model cannot express, such as a struct or a `ref` parameter. `Project` writes the model as C#, whose bodies throw. For Result, Builder and Saga, the tests compile the projection without a warning, read it back as the same model, and compile the real `.Rac` sources against it.

**[added] Built on 2026-12-17: products in Rust.** `RustTransformer` writes a product as the crate `crates/<name>`, which the Rust pack adds to the workspace. The developer owns its files. A memberless interface becomes an enum, since `ProductModel` lists every type that implements it, so no declared `Choice` is needed. The README lists the other conventions. `ScaffoldModel.Product` carries the product to a pack, and `Profile.WritesProduct` says whether the pack uses it. The fixtures `builder` and `shapes` join `result`: `shapes` holds what the examples do not use. Their golden workspaces compile and pass Clippy and rustfmt, as does a workspace scaffolded from Saga. [Result.Rust](examples/Result/Result.Rust) and [Builder.Rust](examples/Builder/Builder.Rust) are complete, with the specification's checks written again in Rust. The TypeScript, PHP and Python packs do not project products yet.

**[added] Built on 2026-12-17: products in TypeScript.** `TypeScriptTransformer` writes a product as the npm package `packages/<name>`, with one module per type and `src/index.ts`. The developer owns its files. An enumeration becomes a constant object and a type, because `erasableSyntaxOnly` forbids `enum`; a memberless interface becomes the union of its members; a record becomes a class with `readonly` fields; extra constructors become static functions. In the workspace the package exports its sources. `prepack` compiles it to `dist` and exports that for `rac publish`, and `postpack` exports the sources again. A product that uses another one gets its tarball from `.rac/registry` in the root `package.json`, and `.npmrc` keeps `@rac-local` names off npmjs.org. The golden workspaces compile, and Prettier 3.10.3 accepts them, which found that the catalogue did not break long failure texts as Prettier does. [Result.TypeScript](examples/Result/Result.TypeScript) and [Builder.TypeScript](examples/Builder/Builder.TypeScript) are complete. The PHP and Python packs do not project products yet.

**[added] Built on 2026-12-17: products in Python.** `PythonTransformer` writes a product as the uv package `packages/<name>`, with one module per type, `__init__.py` and `py.typed`. The developer owns its files. An enumeration becomes an `Enum`; a memberless interface becomes a `type` alias of the union of its members; an interface with members becomes a `Protocol`; a record becomes a frozen `dataclass`; extra constructors become class methods. Imports and signatures follow Ruff's isort and formatter, so a new scaffold needs no reformatting. A product that uses another one names it in `[tool.uv.sources]` with the flat index `.rac/registry`, which is `explicit`, so PyPI is never asked for it. The golden workspaces pass Ruff 0.17.7 and mypy 2.5.0 `--strict`, which found that the test template separated `pytest` from the requirements package, as isort does not. [Result.Python](examples/Result/Result.Python) and [Builder.Python](examples/Builder/Builder.Python) are complete, and `scripts/Test-Example.ps1` runs the tests and linters of every example. The PHP pack does not project products yet.

**[added] Built on 2026-12-18: Result and Builder are the FrenchExDev libraries, in every language.** The earlier Result and Builder were too small to show what a transformer must carry. They are now copies of FrenchExDev's Result and Builder, whole, with async work and Builder's source generator. The plan of this work was a guide, not a contract.

- **C#.** [Result.CSharp](examples/Result/Result.CSharp) and [Builder.CSharp](examples/Builder/Builder.CSharp) hold the C# projects. They copy the libraries at a pinned commit, with their own tests, which the copies pass. Builder's generator is `Builder.CSharp.Generator`, an analyzer that Builder.CSharp's package carries. Both products are version 0.2.0, and Builder takes Result from `Registries/.nuget`. Their READMEs say how to copy a later version.
- **Specifications.** Result.Rac has 37 criteria and Builder.Rac 46, one per behaviour rather than one per test. `Operation.Named` gives an operation an ID where overloads would collide. `Specification.Names` gives neutral names to what the other languages cannot tell apart: C#'s three `Result` types become `Result`, `ValidatedResult` and `TypedResult`, and DataAnnotations' `ValidationResult` becomes `ValidationError`, a type that the product declares.
- **Model.** The reader takes every exported type of the product. `ProductModel` gained async work and cancellation, errors and the classes that derive from them, tuples, the list and map protocols, abstract classes and their protected and virtual members, modules of extension methods, constraints on type parameters, and default values. The fixture `library` holds all of them, and every pack has its golden workspace. The [README](README.md#scaffold-a-workspace-in-another-language) shows each projection.
- **PHP.** `PhpTransformer` writes a product as the Composer package `packages/<name>`, under the namespace of the component, with PSR-4 autoloading. The developer owns its files. A record becomes a `final readonly class`, a property a method, a type parameter a PHPStan `@template`, and async work an amphp `Future`. The golden workspaces pass PHPStan 2.4.0 at `--level max` and PHP-CS-Fixer 3.95.33 with `@PER-CS`.
- **Examples.** Result and Builder are complete in Rust, TypeScript, Python and PHP, each written by hand from the C# product. Each passes its criteria, its linters and `scripts/Test-Example.ps1`, and is published at 0.2.0, Result before Builder. Builder's generator is written again in each language: a derive macro in Rust, and a `builder-gen` command in TypeScript, Python and PHP, which the tests run before they start. `scripts/Test-Breakage.ps1` breaks each product on purpose and checks that the expected criteria catch it; every breakage of the eight examples is caught. A rerun of `rac scaffold --diff` keeps every file of every example.
- **Saga.** Saga is complete in the same four languages, also from the C# product, and published at 0.1.0. Its tests run each check in the scopes where it applies, and they skip the four pending criteria, with the missing capability as the reason. Eight breakages of each product are caught.
- **Not done.** The packs do not yet write the code that a test needs to run a generator, such as Composer's `post-autoload-dump` script: each example adds it by hand.

**[added] Built on 2026-12-20: products in PowerShell.** `PowerShellTransformer` writes a product as the module `modules/<Name>`. PowerShell declares classes and enumerations, but no interface, record, generic type, abstract or protected member, or property with a body. It compiles C# with `Add-Type`, though, so a concept that PowerShell lacks is still simulated by a class, and that class is real C#: the transformer writes, with `CSharpTransformer`, each type that PowerShell cannot declare and every type that one of those mentions, in `Types/` under the namespace `<Name>.PowerShell`, with the C# names. The other types are PowerShell classes and enumerations in `<Name>.psm1`, and extension methods become methods of the type that they extend. `<Name>.Types.psm1`, a nested module of the manifest, compiles `Types/` into a DLL in a cache per user, then loads it, so the C# types exist before PowerShell reads the classes. [Saga.PowerShell](examples/Saga/Saga.PowerShell), [Result.PowerShell](examples/Result/Result.PowerShell) and [Builder.PowerShell](examples/Builder/Builder.PowerShell) are complete and run on 7.6 and 7.7: Saga's messages are C# records and `OrderSaga` a PowerShell class; Result is all C#; Builder's core is C#, and its builders are PowerShell classes that override the C# hooks, which the module `BuilderGen` writes with PowerShell's parser. Their 8, 10 and 17 breakages are all caught. [PLAN-PowerShell-Examples.md](PLAN-PowerShell-Examples.md) holds what the probes found.

**Shapes keep the work small.** With six languages, one transformer per concept and language grows quickly. Each concept is instead lowered to a few shapes, and each language implements the shapes once. A language can still override a whole concept where it has a better idiom.

| Concept | Example | Lowers to |
| --- | --- | --- |
| Outcome | `Result<T,E>` | Choice of success or failure, plus functions |
| Message family | Saga `IEvent`, `ICommand` | Choice of the known records |
| Value | `Document`, `OrderPlaced` | Record |
| Builder | `DocumentBuilder` | Stateful object with chained operations |
| State machine | `OrderSaga` | Stateful object with one handler |
| Enumeration, optional, list, callback | `BuildError`, `string?` | The same shape |

**Expected TypeScript for `Result`.** It type-checks with `tsc --strict` and unused-parameter checks on:

```typescript
export type Result<T, E> =
  | { readonly ok: true; readonly value: T }
  | { readonly ok: false; readonly error: E };

export const ok = <T>(value: T): Result<T, never> => ({ ok: true, value });
export const err = <E>(error: E): Result<never, E> => ({ ok: false, error });

export function map<T, U, E>(result: Result<T, E>, transform: (value: T) => U): Result<U, E> {
  void [result, transform];
  throw new Error("Not implemented: RESULT:OP-MAP");
}
```

**Rules.**

- A concept has named roles. Every role must be bound once. A public member with no role is reported.
- A type with no declared concept blocks the plan, except for plain records, enums and the basic types, which are recognised automatically. RaC does not guess that a class is an outcome or a builder.
- A transformer writes structure: types, constructors and signatures. Bodies stay unimplemented, except those the concept fully defines, such as `ok` and `err`.
- **The way back recovers structure, not behaviour.** A reader finds the concept in existing code, which is what `rac check` needs. It does not turn an implementation back into C#.
- Each transformer needs reviewed expected output, code that compiles, and, once its reader exists, a round trip: reading what it wrote gives the same concept.

`src/RaC.Concepts` holds concepts, roles and shapes, and references only RaC.Sdk. Transformers live in the packs. A spec currently still needs a C# product to bind roles to. Concepts are the natural way to remove that limit later.

## 3. How a template becomes a file

A template is a C# class (§3.2). It plans one file, such as `tsconfig.json`, or one file per item, such as a test per criterion, as `PlannedFile` values: a path, the content, an ownership and an optional source ID. Everything is planned in memory into a `FilePlan` (§5) before anything is written. The test of each criterion is this class:

```csharp
public class ContractTest : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) =>
        workspace.Model.Criteria.Select(criterion => File(
            $"{workspace.TestsFolder}/tests/{Naming.Kebab(criterion.LocalId)}.test.ts",
            Content(workspace, criterion),
            workspace.Model.QualifiedId(criterion)));

    protected virtual Code Content(TypeScriptWorkspace workspace, AcceptanceCriterion criterion)
    {
        var id = Identifier(criterion.LocalId);
        return Code.Of($$"""
            import { test } from "vitest";
            import { {{id}} } from {{Literal(workspace.RequirementsPackage)}};

            test({{id}}.id, () => {
              throw new Error({{id}}.failure);
            });
            """);
    }
}
```

**Escaping is checked by the compiler.**
- Code is written with C# raw interpolated strings, passed to `Code.Of`. Its handler accepts only `Code` in a hole, never a `string`, so text from a specification cannot reach a file without a language's escaping: `Literal` (a quoted string of the language) or `Identifier` (a name, with reserved words escaped). A path is checked by `FilePlan`, and a name used in one goes through `Naming.Kebab`.
- `Code.Of` turns CRLF into LF, so the line endings of the C# file never reach a generated one. A text file ends with one line feed.
- JSON files, such as `package.json`, are written by a serializer from a `JsonObject`. Other manifests (XML, TOML, `.psd1`) will be written and validated the same way.
- A template is ordinary code: loops, conditions and shared helpers need no template language, and a refactoring tool renames across every template. What a template may not do is touch the file system: it only returns `PlannedFile` values.
- A name that cannot be written in the language fails before anything is written, with the name and the reason.

The workspace object of a pack, such as `TypeScriptWorkspace`, derives the names that its templates share: the package names, the folders and the version's settings. The model of §2 adds features, operations and types as the packs need them.

### One contract in all six languages

Each output below is what the real template class writes for the Result fixture.

The generated catalogue holds the failure message, for example `RESULT:AC-MAP-001 — Compare the result with the tabulated callback.` Editing a description therefore updates the message without touching user code.

**[added] Test name contract.** Every test carries the **qualified ID** (`RESULT:AC-MAP-001`), so one parser can match results in every language (§4.2). Where the runner allows it, the ID is the display name: MSTest, Vitest and Pester. pytest records it as a JUnit property. cargo-nextest and PHPUnit name tests by function or method, so for them the generated test index maps names to IDs. Catalogue entries expose `id` (qualified), `localId` and `failure`.

**C#** · `ContractTest` → `Result.Tests/AC_MAP_001.cs` (built, `csharp15/mstest`)

```csharp
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Criterion = Result.Requirements.AC_MAP_001;

namespace Result.Tests;

[TestClass]
public sealed class AC_MAP_001
{
    [TestMethod(DisplayName = Criterion.Id)]
    public void Check() => Assert.Fail(Criterion.Failure);
}
```

`Result.Requirements/Acceptance.g.cs` holds one static class per criterion, with `Id`, `LocalId` and `Failure` as constants, so that an attribute can use them. The workspace does not reference RaC: it builds alone, like the TypeScript one. **Later:** when the C# workspace comes from a `.Rac` project (`rac new --target all`), the catalogue also gets a global alias, `AC_MAP_001` → `global::Result.Rac.AC_MAP_001_Transform_Success`, and the test gets `[Id(typeof(...))]`, following [OrderSagaRetryTests.cs](tests/Saga.Tests/OrderSagaRetryTests.cs). Because the alias is regenerated, renaming the descriptive suffix never breaks the editable test.

**TypeScript** · `ContractTest` → `packages/result-tests/tests/ac-map-001.test.ts`

```typescript
import { test } from "vitest";
import { AC_MAP_001 } from "@rac-local/result-requirements";

test(AC_MAP_001.id, () => {
  throw new Error(AC_MAP_001.failure);
});
```

**PowerShell** · `ContractTest` → `tests/AC-MAP-001.Tests.ps1` (built, `powershell76/pester`)

```powershell
BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-001' -Tag 'AC-MAP-001' {
        throw $Criteria['AC-MAP-001'].Failure
    }
}
```

`requirements/Result.Requirements.g.psd1` holds one hashtable per criterion, by local ID, with `Id`, `LocalId` and `Failure`. Pester discovers the tests before `BeforeAll` runs, so the IDs are literals. `Describe` takes the specification ID, which every criterion has, where a feature can be missing. The file name is the local ID unchanged, so that `AC-1-2` and `AC-12` never share one. `Literal` writes single quotes, with `'` and U+2018 to U+201B doubled, because PowerShell reads all of them as quotes. Text with a control or invisible character takes double quotes and backtick escapes, which also cover `$`, `` ` ``, `"` and U+201C to U+201E.

**Rust** · `ContractTest` → `crates/result_acceptance/tests/acceptance/ac_map_001.rs` (built, `rust1100/nextest`)

```rust
use result_requirements::ids::AcMap001;

#[test]
fn check() {
    panic!("{}", AcMap001::FAILURE);
}
```

The symbol is a unit struct named `AcMap001`, because Clippy rejects `AC_MAP_001` as a type name. It has inherent `ID` and `FAILURE` constants. Passing the message as data keeps braces intact.

**[added] Rust test layout.** Every file in `tests/` is a separate test binary, so Saga would link 11 of them. Instead, generate `tests/acceptance/main.rs`, which holds one `mod` line per criterion file. Each criterion file is a scaffold, and `main.rs` is regenerated on every run, so a new criterion is added without editing user files. The `[[test]] name = "acceptance"` entry gives one binary. cargo-nextest's JUnit report names each test by its crate and binary (`classname="result_acceptance::acceptance"`) and its path (`ac_map_001::check`), and the generated test index (§4.2) maps `result_acceptance::acceptance::ac_map_001::check` to the ID.

**PHP** · `ContractTest` → `tests/Acceptance/AcMap001Test.php` (built, `php84/phpunit`)

```php
<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;

final class AcMap001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_MAP_001->value)]
    public function check(): void
    {
        self::fail(Ids::AC_MAP_001->failure());
    }
}
```

`Ids` is a generated backed enum with one case per criterion. Its file is `Ids.php`, with an ownership marker in the header: PSR-4 autoloading does not find the class in `Ids.g.php`. Its `localId()` and `failure()` methods return the local ID and the message. PHPUnit's JUnit log names a test by class and method, not by TestDox. The generated test index (§4.2), `rac.test-index.g.json`, therefore maps `Result\Tests\Acceptance\AcMap001Test::check` to `RESULT:AC-MAP-001`.

**Python** · `ContractTest` → `tests/acceptance/test_ac_map_001.py` (built, `python315/pytest`)

```python
import pytest

from result_requirements.ids_g import AC_MAP_001


@pytest.mark.rac(AC_MAP_001.id)
def test_ac_map_001() -> None:
    pytest.fail(AC_MAP_001.failure)
```

`ids_g.py` holds frozen dataclass instances. The `rac` marker is registered in `pyproject.toml` with `--strict-markers`. The generated `tests/conftest.py` has an autouse fixture that calls `record_property("rac_id", …)` with the marker's ID, so pytest's JUnit XML holds it as a `<property>`, no index is needed, and a test needs only its marker. `junit_family = "xunit1"`, because pytest warns that `record_property` does not fit the default `xunit2` format.

### 3.1 Choosing a template

- **Choosing a template.** Pick the test template by criterion kind: `contract`, `invariant` or `pending`.
  - Scenarios and processes reuse the contract body with their own metadata.
  - An invariant gets one runner test with a seeded property helper (FsCheck, fast-check, proptest, Hypothesis, `Generators.psm1` for PowerShell, and Eris or a seeded `Generators.php` for PHP; the version refresh (§6) picks whichever is maintained).
  - Measures, planned checks and unknown kinds use `pending`, with an explicit reason and a failing assertion. A criterion is never skipped silently.
- **`rac templates list`.** Shows the packs, their versions and profiles, each profile's generator version, and its templates with the assembly each comes from. `--json` gives the same as data.

### 3.2 Packs as code: the engine, the packs and their profiles

`RaC.Scaffold` is the engine. It is closed: it holds no language, only what every pack uses, and the only templates it holds are those of the files that belong to RaC or Git rather than to a language: `.gitattributes`, `.gitignore` and `rac.toolchain.json`. Each language is a pack in its own project, open to extension by ordinary C#.

| Type | Role |
| --- | --- |
| `TemplatePack` | A target, such as `typescript`: its name, its profiles and their defaults. `TemplatePack<TProfile>` merges the profiles that a team passes into the built-in ones. |
| `Profile` | One version and variant, such as `ts7/vitest`: its `PackVersion` and `Plan(model)`. |
| `Profile<TWorkspace>` | A profile made of templates, which all read one workspace object. `Replace<TOld>(templates, by)` swaps one template. |
| `FileTemplate<TWorkspace>` | One kind of file. `File` and `Json` build `PlannedFile` values. |
| `PackVersion` | The version's name, its `Generator` version and its `Output` digest (§6). A pack derives a record with its settings, such as `TypeScriptVersion` with Node, TypeScript, Vitest and the image. |
| `PackWorkspace<TVersion>`, `Runtime` | The base of each pack's workspace object: the model, the version, the target, and its runtimes, lowest first, each with the image and the Containerfile that `rac test` builds. |
| `ILanguage`, `Code`, `StringLiteral` | Escaping, enforced by the compiler (§3). `StringLiteral` reads whole Unicode characters, so an invisible one above U+FFFF, such as a tag character, is escaped too. |
| `ScaffolderBuilder` | Registers packs: `AddPack`, or `AddPacks(assembly)` for the packs an assembly declares with `[assembly: RacTemplatePack(typeof(...))]`. It checks names, versions, digests and defaults. |
| `PackVerifier`, `StandardFixtures` | Compares each profile's output with its golden files (below). |

A pack project mirrors its versions and profiles in folders. Each profile has its templates and its expected output:

```text
src/RaC.Templates.TypeScript/
  TypeScriptLanguage.cs, TypeScriptPack.cs, TypeScriptProfile.cs   the language, the pack, the workspace object
  ts7/vitest/
    Ts7VitestProfile.cs     TypeScript 7 with Vitest: its version and its list of templates
    Templates/              one class per kind of file: Workspace.cs, Requirements.cs, Tests.cs
    Golden/result/          the files it must generate for the Result fixture, byte for byte
src/RaC.Templates.CSharp/
  CSharpLanguage.cs, CSharpPack.cs, CSharpProfile.cs
  csharp14/mstest/          C# 14 on .NET 10: derives csharp15/mstest and changes only its version, with its own golden files
  csharp15/mstest/          C# 15 on .NET 11 with MSTest: a solution, a requirements project and a tests project
```

A golden C# workspace is inside a C# project, so the pack's project removes `**/Golden/**` from its own sources. `scripts/Update-Packages.ps1` and `scripts/Update-ToolchainImages.ps1` skip Golden folders: their versions and images come from the pack's code.

- **Golden files.** Each profile embeds `<version>/<profile>/Golden/<fixture>/` in its assembly. `PackVerifier.Verify(pack)` plans every case with its standard fixture, compares every file byte for byte, and names the first line and byte that differ. It also reports missing and extra files, and a profile without a case. It then recomputes each version's output digest (§6). The golden files are written by hand and reviewed. No command rewrites them. `RaC.Scaffold.Tests` runs the verifier on every built-in pack.
- **Standard fixtures.** `StandardFixtures` holds the models the golden cases are generated from, such as `result`, a copy of `examples/Result/Result.Rac`. A test checks that each copy still matches its example.
- **Trust.** A pack is code, like a build script. `rac` loads only its own packs and those given with `--pack`.

**Open for extension, closed for modification.** Everything below is done in a team's own C# project that references the pack. Nothing in RaC changes.

| To add | Do this |
| --- | --- |
| A language version, such as TypeScript 8 | A profile that derives `Ts7VitestProfile`, with a `TypeScriptVersion` for TypeScript 8 and `Replace<T>` for the templates whose output differs. Pass it to `new TypeScriptPack([...])`. The test `ANewLanguageVersionExtendsAnother` does this. |
| A team's own test file | A class that derives `ContractTest` and overrides `Content`, and a profile that derives the built-in one and replaces `ContractTest` with it. A profile with the version and name of a built-in one replaces it. |
| A part of a file | Override one virtual member, such as `Catalogue.Header` or `TsConfig.Content`. |
| A tool, such as ESLint or Stryker | A `FileTemplate` with its files, added to a derived profile's `Templates`. |
| A replacement, such as Jest instead of Vitest | Another profile, `ts7/jest`, with its own templates and golden files. |
| A language | A project `RaC.Templates.<Language>`: an `ILanguage`, a pack, its profiles and their golden files. |
| A concept transformer (§2) | A class in the pack, used by its templates. |

A profile that changes the output also needs its own golden files in its assembly, and its own `Output` digest.

**Not yet.** `rac test` still takes its steps (install, compile, test) from `Target.cs`. They will move into the packs and be written to the workspace's `rac.toolchain.json`, so that a profile that brings Jest also brings its test command. That changes the output, so it comes with a new generator version in step 4.

## 4. What each pack ships

Products build without RaC, the catalogue or the tests. Bindings live on the requirements side, and the tests consume both the product and the requirements.

| Pack | Product and requirements | Tests and tooling |
| --- | --- | --- |
| C# | `<Name>.slnx`, a local `Directory.Build.props` that does not import the repo's, the dependency guard from [Directory.Build.targets](Directory.Build.targets), CPM and `.editorconfig`. `new` creates `<Name>.CSharp` and `<Name>.Rac`, with typed `Operation.Bind` and a package reference to RaC.Sdk (§6.1). `scaffold` references the existing spec and product projects. | `<Name>.Tests`: MSTest, Microsoft.NET.Test.Sdk, FsCheck, coverlet.collector, a local dotnet-stryker manifest and config, `dotnet format`. |
| TypeScript | Strict ESM npm workspaces. `packages/<name>` exports free functions (subject first), classes for state and discriminated unions. `<name>-requirements` holds `src/ids.g.ts` (branded IDs) and an editable `bindings.ts` using `typeof`. | `<name>-tests`: Vitest (default and JUnit reporters), fast-check, V8 coverage, Stryker with its Vitest runner, typescript-eslint and Prettier. Project references are built in dependency order. |
| PowerShell | `requirements/<Name>.Requirements.g.psd1` holds the catalogue (built). Later, the `src/<Name>` manifest and module: approved verbs, typed parameters, classes, scriptblocks, `CompatiblePSEditions = 'Core'`, with bindings in a separate editable module. | `tests/<ID>.Tests.ps1` and `build.ps1`, whose `Analyze` and `Test` tasks run PSScriptAnalyzer with formatting rules and Pester 6 with a JUnit report (built). Later, seeded generators and JaCoCo coverage. Mutation is reported as unsupported. |
| Rust | An edition 2024 workspace: `crates/<name>`, `<name>_requirements` (generated `ids.rs`, local ID traits, editable bindings) and `<name>_acceptance`. | Built-in tests run by cargo-nextest (JUnit), proptest, rustfmt, Clippy (`[workspace.lints]`), cargo-llvm-cov, cargo-mutants. Test libraries stay out of the product. |
| PHP | A Composer root with path repositories: `packages/<name>` (product, `require` only `php`), `packages/<name>-requirements` (generated `Ids.php` backed enum, editable `Bindings.php` using first-class callables such as `map(...)`, with functions loaded through Composer's `files` autoload). PSR-4 autoload, `declare(strict_types=1)`, `final readonly` classes for records, a sealed interface plus final classes for unions, and `@template` docblocks for generics. Bodies throw `\LogicException('Not implemented')`. | `tests/` in the root package: PHPUnit (JUnit log), Eris or a seeded generator, PCOV coverage (Clover and Cobertura), Infection mutation, PHPStan at max level, and PHP-CS-Fixer (PER-CS). The test and quality tools are `require-dev` in the root only. |
| Python | A uv workspace: `packages/<name>` (product, `src/` layout, no dependencies) and `packages/<name>-requirements` (generated `ids_g.py`, editable `bindings.py`). PEP 695 generics (`class Result[T, E]`), frozen `dataclass(slots=True)` records, `type Event = A \| B` unions, `Callable` callbacks, and `py.typed`. Bodies raise `NotImplementedError`. | `tests/` in the root project: pytest (JUnit XML), Hypothesis, pytest-cov, mutmut, Ruff (lint and format) and mypy (strict). They are dev dependency groups in the root `pyproject.toml`, so the product wheel carries none of them. |

**[added] Pinned toolchains** state what each workspace needs, and are themselves scaffold files. The container image provides them (§8.1), and the runner checks it against them. Use the latest stable version of each at the first release.

| Pack | Pin |
| --- | --- |
| C# | `global.json` (SDK band, `rollForward: latestFeature`) |
| TypeScript | `engines.node`, `packageManager`, `.nvmrc` (current Node LTS) |
| PowerShell | `#requires -Version 7.6` in `build.ps1` (7.7 for `powershell77`), which imports Pester and PSScriptAnalyzer at the exact versions that `toolchains/powershell-<version>.Containerfile` installs. `PowerShellVersion` goes into the module manifest, when there is one. |
| Rust | `rust-version` in `[workspace.package]` and the image of `toolchains/rust-<version>.Containerfile`. No `rust-toolchain.toml`: in the container, rustup would download the toolchain it names instead of using the image's. |
| PHP | `"require": {"php": ">=8.4"}` and `config.platform.php` in `composer.json` |
| Python | `.python-version` and `requires-python = ">=3.14"` |

Product bodies throw a native not-implemented error or use `todo!()`. A skeleton must pass its own linter, so unfinished bodies also use their parameters. In Rust that is `let _ = value; todo!()`. Without it, Clippy rejects the unused parameter. API decisions are pack code. For example, Rust uses `&mut self` for a mutable operation and `FnOnce` only when the callback contract allows it. The report lists what each target loses:

- dynamic or generic typing in PowerShell;
- generics that PHP can express only in docblocks and therefore checks only with PHPStan;
- Python unions that exist only for the type checker.

### 4.1 Cases that need a decision before rendering

| Situation | Required behavior |
| --- | --- |
| [Builder](examples/Builder/Builder.CSharp/Builder.CSharp/Code.cs) uses Result's types | **Built for every language:** Builder takes Result as a package from the local registry of its language (§6.1). If the package is missing, say how to publish it. Test both cases. |
| [Saga](examples/Saga/Saga.CSharp/OrderSaga.cs) uses open message interfaces | Discover concrete records by assignability. Keep `IEvent`, `ICommand` and the nullable `IMessage`. Report the assumption when the known variants become a closed union. |
| C# needs project references | `new` uses the RaC.Sdk package. A DLL-only input cannot produce a C# workspace, so explain how to supply the `.csproj`. |
| A type has no concept or buildable mapping (§2), or two identifiers collide (e.g. Rust `Result` vs `std::result::Result`) | Name the source symbol, the target and the mapping needed, and block the plan. A lossy but buildable convention requires an explicit diagnostic. Keep the external RaC ID when escaping keywords. |

### 4.2 [added] Results flow back to RaC

The C# runner already imports TRX into the trace ([RaC.Checks](tests/RaC.Checks/Program.cs)). Every other pack writes JUnit XML to `.rac/test-results/<target>/` under its workspace. Vitest, Pester 6, cargo-nextest, PHPUnit and pytest all produce JUnit natively. One `JUnitResults` reader in RaC.Scaffold.Tests matches the qualified IDs, and the toolchain checks (§8) use it. A test is matched in this order:

1. its `rac_id` property;
2. its display name, when that is the qualified ID or ends with it. Pester 6 puts the `Describe` name first: `FEAT-MAP.RESULT:AC-MAP-001`;
3. the generated `rac.test-index.g.json`, which maps runner names to IDs for Rust and PHP. It sits at the workspace root and is committed, because Git ignores every `.rac/` folder.

It is also the seed of the planned `rac collect`. Wiring non-C# results into the trace graph and the VS Code diagram is out of scope here, and is listed in §9.

## 5. Safe reruns and predictable output

- **Validate before writing.** Render all selected packs in memory first. Then validate paths, ownership, required dependencies and collisions across the batch. Reject:
  - absolute destinations;
  - paths that escape the workspace, including through symlinks;
  - reserved names such as `CON` and `aux.rs` on Windows;
  - duplicates that differ only by case.

  Any blocking issue stops the batch before a single write.
- **Write.** Write each file atomically: a temporary file, then a rename. On an I/O failure, report the partial progress.

| Ownership | Examples | Rerun |
| --- | --- | --- |
| Scaffold | Projects, product sources, starter spec, bindings, config, toolchain pins, `rac.toolchain.json`, one test per criterion ID | Create missing files and keep existing ones byte for byte. A new criterion gets its own file. `--diff` shows suggested edits, such as a new operation in an existing product. |
| Generated | ID catalogues, failure constants, aliases, Rust `tests/acceptance/main.rs`, `rac.test-index.g.json` | Replace changed bytes only when an ownership marker or a recorded hash matches. An unrelated file is reported as a conflict. |

Output uses stable ordering, UTF-8, LF line endings, one final newline and relative paths, with no timestamps. `.rac-scaffold.json` records the component ID, the profile and its generator version (§6), the template digests, the mapping from criterion to file and the hashes of generated files. It is committed with the workspace. Another component that claims the same workspace is rejected.

Each workspace gets a `.gitattributes` with `* text=auto eol=lf`, and the repository gets one for `targets/` and the golden files. Git converts line endings on Windows otherwise, which would break byte comparisons and recorded hashes.

A retired criterion that still has a test blocks removal of its generated ID until the author resolves it. User files are never deleted. A change of feature, formalism or public signature is flagged, including a stale PowerShell feature tag. `--diff` creates nothing. A second identical run writes nothing.

## 6. Dependency updates

The versions of each pack (§3.2) hold exact, tested package versions and images. `new` and `scaffold` work offline. Installing a workspace's dependencies is a separate step.

**Versions and profiles.** Each pack has one or more versions, such as `typescript/ts7`, `csharp/csharp14` and `csharp/csharp15`, and each version one or more profiles, such as `vitest`. Each pack has a default. `--profile` chooses one. A version fixes everything that changes the generated files, in C#:

```csharp
public static TypeScriptVersion Ts7 { get; } = new("ts7", "1.0.0", "sha256:…",
    Node: "26", Target: "esnext",
    new("docker.io/library/node:26-slim", "sha256:…"),
    TypeScript: "7.0.2", Vitest: "5.1.2");
```

- `Generator` is the version of what this version of the pack generates. Each version has its own, so a fix for `csharp15` alone leaves `csharp14` at its version. `.rac-scaffold.json` records the profile and this version, so a later run knows what made the files.
- `Output` is the digest of the files that the version's profiles generate for their golden cases. `PackVerifier` recomputes it. When the output changes and `Output` does not match, it names the new digest and asks for a new `Generator` version, so no change of output goes without one. Major: existing workspaces need a change. Minor: new files or options. Patch: fixes.
- Each profile has its own golden files, in `<version>/<profile>/Golden/<fixture>/` of its pack project, and the verifier reports a profile without them.
- The update script (below) adds a profile, or a new `generator` version, when it moves `packages` or `image`. It never changes an existing profile's output silently.

**Lockfiles.** `rac` does not generate them, because that needs the network. The first `rac test` creates the missing lockfile in the container and puts it in the workspace (`package-lock.json`, `Cargo.lock`, `composer.lock`, `uv.lock`, `packages.lock.json`). It is meant to be committed. Later runs install from it in locked mode and fail if it no longer matches the manifest. `rac test --update-lock` refreshes it.

`scripts/Update-ScaffoldVersions.ps1` (`-WhatIf`, `-Apply`), run in the `rac` container with `rac run --target rac --write src`:

- queries NuGet, npm, crates.io, PSGallery, Packagist and PyPI, without previews;
- keeps Pester on the 6.x line, at 6.3.0 or later;
- checks peer dependencies (Stryker against Vitest, typescript-eslint against TypeScript and ESLint, Infection against PHPUnit, pytest plugins against pytest) and the supported runtimes (each package's minimum PHP and `Requires-Python` against the pins in §4);
- records the container base images and tags used by §8.1. Images named in a `rac.toolchain.json` (§8.2) belong to their owners: the script never changes them, and reports a tag that has moved away from its pinned digest;
- reports incompatible updates.

Extract `Compare-QuietSemVer` from [Update-Packages.psm1](scripts/lib/Update-Packages.psm1) into a shared helper, and use each ecosystem's own version rules. **[added]** Run the script with `-Apply` during implementation, so the first release starts on the latest stable set. Changes to the repository's own package versions stay separate.

### 6.1 Publishing RaC as NuGet packages

[scripts/New-LocalNuGetFeed.ps1](scripts/New-LocalNuGetFeed.ps1) already packs RaC.Sdk, RaC.Graph and RaC.Compiler into the local registry, `Registries/.nuget/feed`, which Git ignores. It packs in a container and gives each run a new version. [nuget.config](Registries/.nuget/nuget.config) takes `RaC.*` only from that feed. A test project outside this repository restored and used RaC.Sdk from it. [scripts/Test-LocalNuGetFeed.ps1](scripts/Test-LocalNuGetFeed.ps1) repeats that check for RaC.Compiler, which brings RaC.Sdk, RaC.Graph and Roslyn.

| Package | State | Work left |
| --- | --- | --- |
| RaC.Sdk, RaC.Graph | Pack and restore, with MIT license, author and description | Readme and repository link |
| RaC.Compiler | Packs since 2026-12-18, with the same metadata. It takes Roslyn from the `Microsoft.CodeAnalysis.CSharp` package, which the package declares, and depends on RaC.Sdk and RaC.Graph at the version of the same run | Readme and repository link |
| `rac` | Not packable yet | Pack it as a .NET tool, beside the standalone executable of §8.1 |
| RaC.Concepts, RaC.Scaffold, RaC.Scaffold.Files | Do not exist yet | Make them packable from the start |

[Directory.Build.props](Directory.Build.props) sets `IsPackable` to false by default. Each published project sets it to true. The example products do too, but only for the local registry (see the next part): they are never published to nuget.org. `rac new --target csharp` writes a `nuget.config` that points to the local feed until the packages are public. Before the first public release, check that the package names are free on nuget.org. Publishing stays a manual step.

**[added] Products as packages: one registry per language.** Decided on 2026-12-16: a product that uses another one takes it as a package from a local registry under `Registries/`. A container then needs the registry, not the neighbouring workspaces, and Result is written once per language.

C# is built, and the [README](README.md#package-registries) explains it. `rac test` gives the container an empty feed, which its build fills, so the one on the host does not change.

**The other languages are built too**, on 2026-12-17: `rac publish` fills the registry, and `rac test` and `rac run` copy it to `.rac/registry`. The README describes each one. They are folders rather than a service such as Nexus: every package manager reads one, nothing has to run, and a new clone needs no account. A service becomes useful when several computers share packages.

| Language | Choice | Why |
| --- | --- | --- |
| Rust | A `directory` source with unpacked crates, in place of a registry whose address never exists | A `local-registry` needs an index, and cargo keeps its unpacked crates by version, so a crate published again would stay old |
| TypeScript | The root names the tarball, and the packages name only the version | npm has no folder registry: a scope such as `@rac-local` takes only an HTTP address. `.npmrc` gives it one that never exists, so npm cannot take a local name from npmjs.org |
| Python | A flat index. `rac` adds `--refresh-package` to `uv sync` | uv keeps wheels by file name, so a wheel published again stayed old |
| PHP | `path` repositories. Packagist excludes `rac-local/*` | No archive and no cache. The templates already use them |
| PowerShell | Module folders in `PSModulePath` | A repository of `.nupkg` files must be registered in the user's settings, with one path for all workspaces |

Work left, with the products of step 4 in §8: the packs write the manifest lines of [tests/Registries](tests/Registries) when a product uses another one, with `publish` in `rac.toolchain.json`, and publish in the order of the dependencies. For npm and uv, the root lists indirect local packages too: without that, npm asked npmjs.org for them.

### 6.2 Licenses

RaC is licensed under [MIT](LICENSE). [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists the software it uses. What must be done depends on how that software reaches the user:

| Case | Rule |
| --- | --- |
| Shipped inside a RaC artifact | Include its license text and notices, and a source link for EPL and MPL. The VS Code extension does this now. |
| The standalone `rac` executable | It carries the .NET runtime (MIT). Ship the `LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT` of the runtime package beside it, with the license of any other library it contains. |
| Declared as a NuGet dependency, such as Roslyn | NuGet downloads it with its own license. Record it in the notices file. |
| Named in a scaffolded workspace, such as Vitest or PHPUnit | RaC does not ship it. The profile records its SPDX license, and `rac new` and `rac scaffold` list the licenses in their report. |
| Container images | Pulled from their registry, never republished by RaC. |

- **Automatic check.** `Update-ScaffoldVersions.ps1` reads the license of each new version from its registry. It stops when the license changed or is not on the reviewed list. The extension build already stops in the same way.
- **Tools and products.** Test and quality tools stay out of the product's dependencies (§4), so their licenses do not reach the product. A dependency added to a product itself must have a permissive license.
- **Generated code.** The templates are under MIT-0, which is MIT without the duty to keep the copyright notice. A user's project therefore owes RaC nothing. The template folder gets its own `LICENSE` file that says so. The few templates that `RaC.Scaffold` holds, for `.gitattributes`, `.gitignore` and `rac.toolchain.json`, are part of the engine, which is MIT, but their output is MIT-0 too, as their source says.

## 7. [added] RaC describes the scaffolder

[PLAN.md §12.1](PLAN.md) already names `FEAT-SCAFFOLD` and `AC-SCAFFOLD-001` ("If the target file of a scaffold exists, the tool shall leave it unchanged"). Add `src/RaC.Scaffold.Rac`, following the `.Rac` pattern:

- `ScaffoldSpecification` has `Subject = FileWriter` and binds its `Preview` and `Apply` methods.
- Four requirements and their criteria:
  - preserve scaffold files;
  - rewrite only owned generated files;
  - `--diff` writes nothing;
  - a rerun is idempotent.

The MSTest methods in `tests/RaC.Scaffold.Tests` carry `[Id(typeof(AC_SCAFFOLD_…))]`, like the Saga tests.

Registering this spec in [RaC.Checks](tests/RaC.Checks/Program.cs) needs these changes:

- **The subject cannot depend on RaC.** RaC.Checks rejects a product that references RaC.Sdk, and RaC.Scaffold does. `FilePlan` and `FileWriter` therefore live in `RaC.Scaffold.Files`, which references nothing from RaC.
- **Project locations.** [Manifest.Discover](src/RaC.Frontend/Manifest.cs) looks in `examples/`, `src/` and `tests/`, and under `artifacts/` when the sources are mounted read-only.
- **Build records.** [Directory.Build.targets](Directory.Build.targets) writes `rac.inputs` only for `.CSharp`, `.Rac` and test projects. Include `RaC.Scaffold.Files`.
- **Fixed lists.** RaC.Checks expects exactly three specifications, and [SagaTestRun](tests/RaC.Checks/SagaTestRun.cs) runs only the Saga fixture. Generalize both.
- **Golden files.** Exclude `Golden/**/*.cs` from the test project's compilation and from the source list in [TraceReport](tests/RaC.Checks/TraceReport.cs).

## 8. Implementation order and exit tests

1. **Containers and template contract.** Add `scripts/Initialize-Rac.ps1`, `scripts/initialize-rac.sh`, `src/RaC.Toolchain`, `rac.toolchain.json` with its schema, `rac test` and `rac run` (§8.1–8.4), `.container.yaml` and `scripts/Update-ToolchainImages.ps1`. The first exit test is RaC building and checking itself in a container, on a `PATH` without any language tool. Then create `tests/RaC.Scaffold.Tests` (MSTest, in `RaC.slnx`). Render the TypeScript contract template from one Result fixture (each later language adds its own) and compare them with reviewed golden files. Test:
   - missing values and quoting;
   - Unicode, braces, `$`, backticks and multiline text;
   - duplicate and reserved paths, and invalid overrides;
   - that a preview leaves an absent directory absent.

   **State on 2026-12-16: step 1 is done.** `rac test` builds and checks RaC in a container on both frameworks, on a `PATH` with no .NET or Node, on Windows and on native Linux. `tests/RaC.Scaffold.Tests` has 64 tests and passes in the container and on the Windows host. What exists:
   - `RaC.Scaffold.Files`: `FilePlan` refuses absolute, escaping, reserved and duplicate paths, and lists every problem at once. `FileWriter.Preview` reads only. Writing comes with step 3.
   - `RaC.Scaffold`: the template renderer and the TypeScript literal and identifier escaping.
   - The TypeScript pack generates a whole workspace that compiles: npm workspaces, `tsconfig.json`, the Vitest configuration with JUnit output, `rac.toolchain.json`, the requirements package with its generated catalogue `ids.g.ts`, and one test per criterion. `tsc` only checks types and Vitest runs the sources, so nothing is written inside a source folder (§8.1). The product package and its bindings come with step 4.
   - The TypeScript pack has one profile, `typescript/node26`, at generator version 1.0.0 (§6).
   - [scripts/Test-GoldenWorkspace.ps1](scripts/Test-GoldenWorkspace.ps1) copies each golden workspace to `.rac/golden` and runs `rac test` on it in its container. Each test must fail with its qualified ID and reason, and the compiler must report no error. For Result: TypeScript 7.0.2, Vitest 5.1.2 and Node 26.15.0, six failing tests, in 1.5 minutes.
   - The golden files are in `tests/RaC.Scaffold.Tests/Golden/<target>/<profile>/<fixture>/`, and their tree must match the plan exactly. They were written by hand, then compared. `.gitattributes` keeps it and the templates in LF.
   - Template names such as `contract.ts.tmpl` look like a culture to MSBuild, which would move them into a satellite assembly for `ts`. The project sets `WithCulture="false"`.
2. **Packs as code** (§3.2). Split the engine from the templates: `RaC.Scaffold` holds no template, and the TypeScript pack becomes `RaC.Templates.TypeScript`, whose templates are C# classes. Each profile embeds its golden files, and the tests run `PackVerifier` on every pack. The golden files must stay byte for byte the same.

   **State on 2026-12-16: step 2 is done.** The golden files did not change, so `ts7` stays at generator version 1.0.0. Its output digest was set once, because the digest now includes the profile's name. `tests/RaC.Scaffold.Tests` has 74 tests, on both frameworks. They cover escaping, the golden files of every pack, the fixture against its example, a changed byte, an extra and a missing file, a profile without golden files, invalid packs, a replaced template, a changed part of one, an added file, and a TypeScript 8 profile that derives `ts7/vitest`. A first design read text templates (`.tmpl`, `pack.json`, `module.json`) from template directories. It was replaced by C# classes, which the compiler checks, refactoring tools rename, and a team extends by inheritance.

   **The C# pack, on the same day.** `RaC.Templates.CSharp` has one version, `csharp15`: C# 15, the default and latest language version of the .NET 11 SDK (11.0.101 in `mcr.microsoft.com/dotnet/sdk:11.0`), on `net11.0`, with MSTest 4.5.3 and Microsoft.NET.Test.Sdk 18.13.0, the latest stable versions. Its profile `mstest` writes `global.json`, `Directory.Build.props`, central package versions, `<Name>.slnx`, `rac.toolchain.json`, the requirements project with `Acceptance.g.cs`, and one test class per criterion. Project files are written with an XML serializer, `Manifest.Xml`. `dotnet test` writes TRX to `.rac/test-results/csharp`, and `rac test` now runs C# workspaces: restore, build, test. The golden files were written by hand and matched the generator on the first run. `scripts/Test-GoldenWorkspace.ps1 -Name 'csharp/*'` builds them in the container: the six tests fail with their qualified IDs and reasons. The repository's dependency guard now uses `IsRacProduct`, so `RaC.Templates.CSharp` is not taken for a product. `tests/RaC.Scaffold.Tests` has 97 tests.

   **`csharp14`**, then: C# 14, the default of the .NET 10 SDK (10.0.405 in `mcr.microsoft.com/dotnet/sdk:10.0`), on `net10.0`, with the same packages. Its profile derives `CSharp15MSTestProfile` and overrides only `Version`, so its golden files differ in `global.json`, `Directory.Build.props` and `rac.toolchain.json` alone. `csharp15` stays the default.
3. **Self-spec and writer.** Add `RaC.Scaffold.Rac` and the ownership and rerun tests linked to its criteria.

   **State on 2026-12-16: the writer and `rac scaffold` are built**, without `RaC.Scaffold.Rac`. `FileWriter.Apply` follows the ownership rules of §5 and keeps its record in `.rac-scaffold.json`. `RaC.Modeling` loads a built specification in its own load context and gives each criterion its kind, feature, toggle guards and missing capability. `rac scaffold` takes `--spec`, `--target`, `--profile`, `--out`, `--diff` and `--json`, and `rac model` shows what was read. These differ from the sections above:
   - Workspaces go beside the specification, such as `examples/Builder/Builder.Rust`, not to `targets/`.
   - `--target all` leaves C# out, because the specification is written against the C# product.
   - RaC does not build the specification. It stops with the `dotnet build` command when the output is missing or older than the sources.
   - `--pack`, `--spec-type` and the report schema are not built. The report does not list licenses (§6.2).

   `scripts/Test-GoldenWorkspace.ps1 -Path` checks workspaces that `rac scaffold` wrote. `tests/RaC.Scaffold.Tests` has 194 tests.
4. **TypeScript, end to end.** Add `RaC.Concepts` with the concepts that Result, Builder and Saga need, and the TypeScript transformers. Write the expected output for the three examples by hand and review it before any generator code. Then implement `rac new Sample` and the three scaffolds with projects, IDs, bindings, the JSON report and `rac selftest` (§8.5). Exit tests:
   - Builder works with Result present, and explains what to do when it is missing.
   - Adding, rewording and retiring a criterion leaves an edited test's hash unchanged.
   - Coverage and mutation testing find a known defect.
5. **PHP, with two versions.** It proves that the model, concepts and runner do not depend on TypeScript, and that one workspace can test two images.

   **State on 2026-12-16: the PHP pack is built**, ahead of step 4's concepts. `RaC.Templates.PHP` has the versions `php84` and `php85`, each with the profile `phpunit`: a Composer root, the requirements package `packages/<name>-requirements` from a path repository with the generated `Ids.php`, PHPUnit 13.5.3 (the latest stable, which needs PHP 8.4.1 or later), and one test class per criterion. `php84` is written for PHP 8.4 and lists both 8.4 and 8.5 in `rac.toolchain.json`, so one workspace runs on two images. `php85` derives it, requires PHP 8.5 and runs on 8.5 only. `scripts/Test-GoldenWorkspace.ps1` runs each version of a workspace in turn: all 12 tests of `php84` and the 6 of `php85` fail with their IDs and reasons.

   **Every workspace carries its Containerfiles.** `rac.toolchain.json` names `toolchains/<target>-<version>.Containerfile` with `build`, and the Containerfile pins its images by digest, so a workspace needs nothing outside itself to run. For PHP it adds Composer from `composer:2` (`COPY --from`) and `unzip`, which Composer needs. C# and TypeScript have only their pinned `FROM`. Their output changed, so `ts7`, `csharp14` and `csharp15` are now at generator version 1.1.0. `Image.Reference` in the engine checks each image before it is written.

   **`scripts/Update-PackDigest.ps1`** runs the golden file test and writes each changed version's output digest into its declaration. It writes nothing while a golden file differs, and warns when a version's generator is still the committed one. `tests/RaC.Scaffold.Tests` has 112 tests.
6. **C#, on Linux and Windows.** It adds the `windows` platform, two .NET versions and the NuGet packages (§6.1). Build the C# starter, then scaffold from it again: the IDs and paths must not change.
7. **Python, Rust and PowerShell.** Every pack must produce exactly the same ID set. Compare a `--target all` run with single-target runs. Then add the extra starters, `templates list` and `templates export`.

   **State on 2026-12-16: the Python pack is built.** `RaC.Templates.Python` has the version `python315`: Python 3.15, the latest line of the official images (`python:3.15-slim`), with uv 0.13 copied from `ghcr.io/astral-sh/uv:0.13` and pytest 9.2.0, the latest stable. Its profile `pytest` writes a virtual uv workspace root, whose dev group holds pytest and the requirements package `packages/<name>-requirements` (built by `uv_build`, with `ids_g.py` and `py.typed`), the tests in `tests/acceptance`, and `.python-version`. pytest's settings are native TOML (`[tool.pytest]`). The engine's `Toml` class writes TOML values, as Rust's `Cargo.toml` will need too. `rac test` runs `uv sync`, then `uv run --no-sync pytest`. The golden workspace's six tests fail with their IDs, which the JUnit report holds as `rac_id` properties. `tests/RaC.Scaffold.Tests` has 134 tests.

   **State on 2026-12-16: the Rust pack is built.** `RaC.Templates.Rust` has the version `rust1100`: Rust 1.100 and edition 2024, in `rust:1.100-slim`, whose Containerfile adds clippy and rustfmt and builds cargo-nextest 0.9.154 once, with the image. Its profile `nextest` writes a Cargo workspace (resolver 3, shared `[workspace.package]`) with two crates: `crates/<name>_requirements`, whose generated `ids.rs` has one unit struct per criterion with `ID`, `LOCAL_ID` and `FAILURE`, and `crates/<name>_acceptance`, whose single `acceptance` test binary has a generated `main.rs` and one editable file per criterion. `.config/nextest.toml` puts the JUnit report in `.rac/test-results/rust`. `rac test` runs `cargo fetch`, then `cargo nextest run --no-fail-fast`, with a named volume as `CARGO_HOME` and `target` kept out of the mounted workspace. The golden workspace's six tests fail with their IDs, through the test index. The engine's `Toml` class writes the manifests' values. `tests/RaC.Scaffold.Tests` has 151 tests.

   **State on 2026-12-19: the PowerShell pack is built.** `RaC.Templates.PowerShell` has the versions `powershell76`, written for PowerShell 7.6 and run on 7.6 and 7.7, and `powershell77`, the default, which derives it and runs on 7.7 only. The images are the .NET SDK images by digest, `sdk:10.0` with pwsh 7.6.11 and `sdk:11.0` with pwsh 7.7.1, and their Containerfiles install Pester 6.3.0 and PSScriptAnalyzer 1.25.0 for all users, with `$ErrorActionPreference = 'Stop'` so that a failed install fails the build. The profile `pester` writes the catalogue `requirements/<Name>.Requirements.g.psd1`, one test file per criterion, `build.ps1` and `PSScriptAnalyzerSettings.psd1`: errors and warnings, the formatting rules, and two rules left out with their reasons, `PSUseBOMForUnicodeEncodedFile`, because the catalogue holds `—` and pwsh reads UTF-8 without a BOM, and `PSUseDeclaredVarsMoreThanAssignments`, which does not follow a variable from `BeforeAll` to `It`. `build.ps1` exits with 1 when a test fails, not with Pester's count of failures, which Linux cuts to 8 bits. `rac test` runs its `Analyze` and `Test` tasks as two checks. All 12 tests of `powershell76` and the 6 of `powershell77` fail with their IDs and reasons, and the analyzer finds nothing.

   Before it, the code that the five packs had copied moved into `RaC.Scaffold` without changing a byte of their output: `TemplatePack<TProfile>`, `Runtime`, `PackWorkspace<TVersion>`, the templates of `.gitattributes`, `.gitignore` and `rac.toolchain.json`, `StringLiteral` and `Naming.FileName`. `StringLiteral` fixed a defect of every language: an invisible character above U+FFFF, such as a tag character, was copied as it is. The runner now writes `Failed with exit code N: <command>` after a failed step, and `scripts/Test-GoldenWorkspace.ps1` accepts a failure in the last step only, the tests, for every language: a failed lint step, such as `Analyze`, is named. `tests/RaC.Scaffold.Tests` has 296 tests.

   **State on 2026-12-20: the PowerShell pack writes a product.** `WritesProduct` is true, and both versions are at generator version 1.1.0. The profile adds the module's manifest, `<Name>.Types.psm1`, `Types/GlobalUsings.g.cs` and `<Name>.psm1`, and `build.ps1` puts `modules/` and `.rac/registry` first in `PSModulePath`. The golden cases `builder`, `shapes` and `library` join `result`: `builder` uses the module of `result`, so its C# references another module's DLL, and `library` overrides an abstract C# member in PowerShell. `rac test` runs the workspaces' `Analyze` and `Test` tasks, and `dotnet format whitespace` checks the C# of `modules/`. Saga, Result and Builder are written in PowerShell from the C# products (§2). `tests/RaC.Scaffold.Tests` has 326 tests.
8. **Release.** Run `rac selftest` with Podman and with Docker. Document the commands, customization and ownership in [README.md](README.md). Update Part I of [PLAN-CSharp.md](PLAN-CSharp.md) only once these checks pass.

Each language extends [.gitignore](.gitignore) for its own outputs: `node_modules/`, `coverage/`, `vendor/`, `.phpunit.cache/`, `infection.log`, `StrykerOutput/`, `.venv/`, `__pycache__/`, `.pytest_cache/`, `.ruff_cache/`, `.mypy_cache/`, `mutants/`, `target/` and `mutants.out/`, under `targets/**/`.

**Expected failures.** Each fixture starts from a clean workspace, and Builder gets Result. The expected failing test counts are 1 for the minimal Sample, 6 for Result, 3 for Builder and 11 for Saga. Each qualified ID and its reason must appear exactly once in the TRX or JUnit results. A failed restore, compile, import, discovery or setup counts as a failed toolchain check. A nonzero exit code alone proves nothing.

| Target | Build and inspect | Collect the intentional failures |
| --- | --- | --- |
| C# | Build the solution, check project and assembly references, run `dotnet format --verify-no-changes` | MSTest TRX, per framework |
| TypeScript | `npm ci` (`npm install` on the first run, §6), `tsc -b`, eslint, `prettier --check` | Vitest JUnit |
| PowerShell | Import the module and data, run PSScriptAnalyzer | Pester 6 JUnit XML |
| Rust | `cargo build --all-targets`, `cargo clippy --all-targets -- -D warnings`, `cargo fmt --check`, product dependency check | `cargo nextest run --no-fail-fast` JUnit |
| PHP | `composer validate --strict`, `composer install`, `composer dump-autoload -o --strict-psr`, PHPStan, `php-cs-fixer check` | `phpunit --log-junit` |
| Python | `uv sync --all-packages`, `ruff check`, `ruff format --check`, `mypy --strict`, build the product wheel and check it has no dependencies | `pytest --junitxml` |

Check the dependency direction in every workspace, then inject a forbidden product dependency and confirm the check fails. Run coverage and mutation against a separate, implemented fixture with a known defect. That run needs an actual coverage report, and detection of the defect where the pack supports mutation.

### 8.1 Linux runs in containers

The host needs two things: Docker or Podman, and the `rac` executable. Host tools are used only when a workspace asks for the `windows` platform (§8.2). RaC never falls back to them silently.

| Who needs tools | Where they run |
| --- | --- |
| A scaffolded workspace: restore, build, lint, test, coverage, mutation | Its target's image |
| `rac scaffold --spec X.Rac.csproj` | The spec is built in the C# image, into `.rac/`, and loaded from there by `rac` |
| RaC itself: solution build, RaC.Checks, its MSTest projects, the VS Code extension build, the update scripts | The `rac` image |
| `rac` | The host, as a self-contained executable that carries its own .NET runtime |

`rac` runs on the host so that it can drive the engine. Running it in a container would mean mounting the engine's socket, which gives that container full control of the engine. `scripts/Initialize-Rac.ps1` and `scripts/initialize-rac.sh` publish `rac` in a container and copy it to `.rac/bin/`. They use only the engine and the shell that ships with the system (Windows PowerShell 5.1 or `sh`).

**Sources are mounted read-only, and the output folder writable.** For each run, `ToolchainRunner`:

1. resolves the configuration (§8.2), checks that the engine answers, and builds or pulls the image;
2. creates a container with `/work` as its own folder. Each item at the top of the workspace is bind-mounted there read-only, except `.git` and the host's dependency and build folders;
3. mounts `.rac/` writable. It receives test results, coverage and the trace. `.rac/bin/` stays read-only, so that a container cannot replace the `rac` that the host runs;
4. adds named volumes for the package caches (`rac-cache-nuget`, `-npm`, `-cargo`, `-composer`, `-uv`);
5. checks the tools, then runs each command with `<engine> exec`;
6. removes the container, even after a failure or Ctrl+C.

`rac run --write <path>` also mounts one file or folder of the workspace writable, for example for a formatter.

**Build files and dependencies stay in the container.** `node_modules/`, `vendor/`, `.venv/` and `target/` at the top of `/work` land there by themselves. .NET writes `bin` and `obj` next to each project, so the container sets `UseArtifactsOutput` and `ArtifactsPath=/work/artifacts`. Windows and Linux runs therefore never share build files, and can run at the same time. What this asks of the packs:

- Every tool writes its output at the top of the workspace or in `.rac/`, never inside a source folder. TypeScript needs `outDir` and `tsBuildInfoFile` there.
- A lockfile (§6) cannot replace its read-only original. The tool writes it in the container, and the run copies it to `.rac/`, from where `rac` puts it in place.
- A C# workspace also needs the spec and product projects it references, and the local package feed, mounted at the same relative paths.

A container can read the whole workspace, including a secret kept in it. The engine must run on this computer, or in its Podman machine or Docker Desktop: a remote engine cannot mount local files.

Tried on 2026-12-16 with Podman 6.2.1, from Windows:

| Run of this repository | Time |
| --- | --- |
| `rac test`, with the sources read-only and build files in the container: build, tests and RaC.Checks on both frameworks | 192 s |
| The same, with the files copied in instead | 209 s |
| First build only, with one writable mount of the whole folder | 394 s |
| `rac run` of a trivial command | 6 to 7 s |

These are single runs on a computer that was also doing other work, so only large differences mean something. The writable mount is slow because `bin` and `obj` then go through the bridge between Windows and WSL.

Also proven: the trace has the same counts as the host's, a self-contained `rac` loads a spec assembly and shares RaC.Sdk with it, and one workspace runs PHP 8.4 and 8.5 from two images.

**Default images.** `src/RaC.Scaffold/Toolchains/<target>.Containerfile` describes each one. Tags and tool versions come from the profiles (§6).

| Target | Base image | Adds |
| --- | --- | --- |
| C# | `mcr.microsoft.com/dotnet/sdk:11.0` | .NET 10 runtime |
| TypeScript | `node:<LTS>-slim` | none |
| PowerShell | `mcr.microsoft.com/dotnet/sdk:10.0` for pwsh 7.6 and `sdk:11.0` for pwsh 7.7, which ship it | Pester 6.3.0 and PSScriptAnalyzer 1.25.0, for all users |
| Rust | `rust:<stable>-slim` | clippy, rustfmt, llvm-tools, cargo-nextest, cargo-llvm-cov, cargo-mutants |
| PHP | `php:<stable>-cli` | Composer, PCOV |
| Python | `python:<stable>-slim` | uv |
| `rac` | `mcr.microsoft.com/dotnet/sdk:11.0` | .NET 10 runtime, Node LTS |

Images are tagged `rac-toolchain-<target>:<digest of Containerfile and versions>` and reused until that digest changes.

**Limits to know about.**

- A Linux container does not catch Windows-only bugs. A workspace that must work on Windows adds the `windows` platform (§8.2).
- A run can exceed the engine's memory, for example during mutation tests. The runner then reports the memory the engine really has (§8.3).
- The `windows` platform, `rac selftest` and `rac test` for languages other than `rac` come with their steps in §8.
- Editors still need language tools for completion and navigation. A dev container that uses the same image is listed in §9.

### 8.2 Configuration for each workspace

Every scaffolded workspace has its own `rac.toolchain.json`, and the Containerfiles it builds (§8, step 5). Both are scaffold files: RaC creates them once and never overwrites them. `meta/rac-toolchain.schema.json` defines it. It can hold several versions of a language, each with its own image:

```json
{
  "target": "csharp",
  "platforms": ["linux", "windows"],
  "default": "net11.0",
  "versions": {
    "net10.0": { "image": "mcr.microsoft.com/dotnet/sdk:10.0", "digest": "sha256:…" },
    "net11.0": { "image": "mcr.microsoft.com/dotnet/sdk:11.0", "digest": "sha256:…" }
  }
}
```

A file with the same name at the repository root is optional. It holds shared defaults, and its `targets` section sets them per language, including RaC's own `rac` image.

| Field | Values | Meaning |
| --- | --- | --- |
| `target` | a language, or `rac` | What this workspace is. The root file has `targets` instead. |
| `platforms` | `linux` (default), `windows`, or both | Where the tests run. See below. |
| `default` | a key of `versions` | The version used when none is given. |
| `versions.<key>.image` | an image reference with a tag | The image for this version. |
| `versions.<key>.digest` | `sha256:…` | The exact image. Written by the update script. |
| `versions.<key>.build` | a Containerfile path, relative to this file | Build this image instead. Cannot be combined with `image`. |
| `versions.<key>.setup` | a list of commands | Added as root in a cached derived image, so they run once. |
| `publish` | a list of package names | The products that `rac publish` puts in the local registry (§6.1). Only in a workspace's own file. |
| `pull`, `arch`, `env` | | Pull policy (`missing` by default), architecture such as `arm64`, and names of host variables to forward. Their values never appear in a file or a report. |

**Order.** Each field is resolved separately. Command-line options win, then the workspace file, then the root file, then the pack's defaults. If a workspace defines `versions`, it replaces the whole inherited set. The engine has its own order (§8.3). `rac new` writes the options it was given to the new file. `--json` reports each resolved value and where it came from.

**Linux and Windows on the same machine.**

- `linux` always means a container.
- `windows` means tools installed on the Windows host. It is never chosen automatically, and it is an error on another system.
- With both, each platform is a separate run with separate results, in `.rac/test-results/<target>/<platform>-<version>/`. Windows runs work on a copy in `.rac/work/`, so both platforms and several versions can run at the same time without sharing `obj/` or `node_modules/`.
- `rac doctor` lists the Windows tools each workspace needs, the versions found, and the command that installs a missing one. RaC does not install anything itself.
- When two versions of a tool are installed, a variable such as `RAC_TOOL_PHP_8_5` points to the folder of one of them. Local paths do not belong in the committed file.

**Versions.**

- The .NET 10 SDK image cannot build a project that also targets .NET 11. The C# pack therefore builds only the framework of the chosen version. This repository passed its net10.0 checks that way in `sdk:10.0`, with `-p:TargetFrameworks=net10.0`.
- **A version can change the generated code, not only the image.** The PHP templates use enums and first-class callables (8.1), readonly classes (8.2) and attributes (8.0), so they cannot run on older versions. Each language level is a profile (§3.2, §6), with its own tool versions and generator version. The PHP pack has the versions `php84` and `php85` only, each with the profile `phpunit`.
- A workspace's source is written for its lowest version. Raising or lowering that later is reported by `--diff`, never applied to existing files.

**Checks before the first command.** After `setup`, the runner asks for the tool versions (`php --version`, `composer --version`) and compares them with the chosen version and §4. It stops if a tool is missing or wrong, and names the image, the tool and both versions. The plain `php:8.5-cli` image has no Composer, so it needs a `setup` command or a `build`. An image without a digest gives a warning.

**Trust.** This file chooses which images and commands run, like a build script. The extension follows it only in a trusted VS Code workspace. A pack never supplies one.

**Updating images.** `scripts/Update-ToolchainImages.ps1` (`-WhatIf`, `-ListNew`, `-Workspace`) reads every `rac.toolchain.json` in the repository, and the Containerfiles they build:

- For each version, it asks the registry for the current digest of the tag, without downloading the image, and writes it if it changed. It never moves a version to another tag line, so `net10.0` stays on 10.0.
- `-ListNew` asks the registry for newer lines, such as PHP 8.6, and prints the entry to add. Adding or removing a version stays your decision.
- It keeps the rest of the file as it is, and returns the old and new digest of each image. `rac test --all` then checks the result.

### 8.3 Engine and machine: `.container.yaml`

`.container.yaml` says where containers run. It works for Podman and Docker, and `engine` is required:

```yaml
engine: podman     # or docker
machine:           # optional
  name: podman-machine-default   # a Podman machine, or a Docker context
  cpus: 6          # the least that is needed; more is fine
  memory: 16GiB
  disk: 100GiB     # Podman only, like the next two
  rootful: false
  provider: wsl    # or hyperv, applehv, libkrun
```

- The nearest file applies, searching upwards without leaving the Git repository. A workspace that needs another engine has its own file, which replaces the shared one as a whole.
- `.container.local.yaml`, beside it and ignored by Git, holds one computer's changes. It changes the shared file key by key, and `machine` field by field. `machine: my-machine` is short for `machine: { name: my-machine }`. If the local file changes the engine, the shared machine no longer applies. Each value reports the file it came from. Both files may say `schema: 1`.
- `--engine` and `--machine` win, then `RAC_ENGINE` and `RAC_MACHINE`, then the file. Without any of them, `rac` takes the first engine that answers, Podman then Docker.
- `machine` applies only when the file's own engine is in use, because a Podman machine means nothing to Docker.
- `rac doctor` compares `cpus` and `memory` with what the engine really has, for both engines. `rac machine` manages Podman machines only.

| Command | Effect |
| --- | --- |
| `rac machine status` | Compare the file with the real machine |
| `rac machine create` | Show the `podman machine init` command, ask, then run it and start the machine |
| `rac machine apply` | Show the `podman machine set` commands for what differs, ask, then run them |

- Every engine command names the machine with `--connection`, so your default machine is never changed. To use an existing one, name it, for example `podman-machine-default`.
- `rac` never deletes or recreates a machine. A disk can only grow.
- **On WSL, `cpus` and `memory` cannot be set per machine.** All WSL systems share one virtual machine. Here, Podman has 6 CPUs and 2 GiB on record for `podman-machine-default`, but it really has 12 CPUs and 16.7 GB. `rac` therefore checks the real values and reports a shortage, with the lines to add to `%UserProfile%\.wslconfig`. It does not edit that file, because it affects every WSL system. With Hyper-V, `rac machine apply` sets the values.
- On Linux, Podman runs without a machine, so `name` is ignored.

### 8.4 Commands

| Command | Effect |
| --- | --- |
| `rac test [--workspace <dir>] [--target <t>]` | Restore, build, check and test one workspace, then print one line per criterion ID |
| `rac test --target rac [--framework net11.0]` | Build this repository, run RaC.Checks and write the trace to `.rac/` |
| `rac publish [--workspace <dir>]` | Pack the products that the workspace names in `publish`, and put them in the local registry (§6.1) |
| `rac test --all` | Every version on every platform the workspace lists |
| `rac doctor` | Check the engine, the Podman machine, the images and the Windows tools |
| `rac run [--workspace <dir>] [--write <path>] -- <command>` | Run any command in the workspace's container. `--write <path>` lets it change that file or folder, for example for `prettier --write` |
| `rac selftest [--target <t>]` | Scaffold the fixtures into a temporary folder, run each one, and compare the results with the expected IDs |

Exit codes of `rac test`: 0 when every test passed, 1 when tests failed (including the intended failures of a new scaffold), 2 for usage errors, 3 when the engine, image, restore or build failed.

### 8.5 Testing the toolchains

`rac selftest` runs on the host because it drives the engine. The MSTest projects run in the `rac` image and need no engine. `rac selftest` also tests the file writer on the real host system. It is the future CI entry point; the repository has no CI yet.

Cover these cases for §8.1 and §8.2:

- the order of sources, field by field, with two workspaces that use different engines and images;
- two versions in one workspace, and Linux and Windows at the same time, with separate results;
- the Windows platform with a missing tool, and on a system that is not Windows;
- `.container.yaml` against a machine that matches, one that is too small and one that does not exist;
- no engine, a stopped engine, and an engine that fails during a run: no host tool is used and no container is left behind;
- a `PATH` without any language tool: every Linux run still works;
- an image with a missing or old tool, with and without `setup`;
- a forwarded secret that must not appear in the output;
- the same fixtures with Podman and with Docker. Docker is not installed on this computer, so Docker support is not confirmed until this passes on one that has it.

```powershell
./scripts/Initialize-Rac.ps1             # needs only Docker or Podman
rac test --target rac                    # build RaC, run RaC.Checks on both frameworks
rac run --target rac -- dotnet test tests/RaC.Scaffold.Tests -c Release
rac selftest                             # all six targets
./scripts/Test-GoldenWorkspace.ps1       # until rac selftest exists: every golden workspace in its container
rac test --workspace targets/php/result
```

## 9. [added] Out of scope, next

- `rac collect` for non-C# JUnit results into the trace graph and the VS Code diagram (§4.2).
- `rac check --target …`, which compares the spec with each implementation: generated signature witnesses compiled by each target, and public-surface readers for both directions. PHP would use PHPStan, and Python mypy with `ast`, alongside the TypeScript compiler API, rustdoc JSON and the pwsh parser.
- The right-click menu in the diagram editor, in [PLAN-DiagramMenu.md](PLAN-DiagramMenu.md).
- The `rac_scaffold_*` MCP tools, and a VS Code command that shows `--diff` before writing (PLAN.md §9.5).
- Translating `Verify` bodies into target tests. That needs the portable IR (PLAN-CSharp.md §5).
- Binding non-C# products from a C# spec. `Operation.Bind` needs a C# subject, so porting starts from an existing C# product until the IR exists.
- A dev container in each workspace that uses the image from `rac.toolchain.json`, so editors get completion and navigation without host tools.
