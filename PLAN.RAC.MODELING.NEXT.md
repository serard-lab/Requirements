# The rest of the modeling path: M5, M6 and the gaps of the design path

**Proposal.** This plan finishes [PLAN.RAC.MODELING.md](PLAN.RAC.MODELING.md): the reverse reading of the remaining languages and the payloads that the plans exchange (M5), behavior and the editor (M6), and what the design path still lacks. Each stage ends with its tests green on net10.0 and net11.0 and with the scripts that check it against tools that RaC did not write. Nothing is committed until someone asks.

Decisions that hold for the whole plan, taken on 2026-12-20:

- Each language is read by its own parser, run by the workspace's toolchain: the installed tool on Windows when there is one, the container otherwise. PowerShell is read with its own parser, and its companion C# with Roslyn.
- A reader maps what it read back to the design through the projection that the design expects. What it cannot express is reported as unread, never dropped. RaC never matches by name: a change with two readings is ambiguous and writes nothing.
- The editor is the VS Code extension, RaC Links, and its language server.

## Where it stands

| Done | Evidence |
| --- | --- |
| PHP reader (PHP's tokenizer, [declarations.php](src/RaC.Templates.PHP/Reader/declarations.php), [PhpReader](src/RaC.Templates.PHP/PhpReader.cs)) | [PhpInspectionTests](tests/RaC.Modeling.Tests/PhpInspectionTests.cs); `Test-DesignGeneration.ps1 -Target php` (PHPStan, PHP-CS-Fixer, pending check) and `Test-DesignInspection.ps1 -Target php` (private, ambiguous, field, operation, apply, empty round trip) |
| Rust reader (syn, [Reader/main.rs](src/RaC.Templates.Rust/Reader/main.rs), [RustReader](src/RaC.Templates.Rust/RustReader.cs)) | [RustInspectionTests](tests/RaC.Modeling.Tests/RustInspectionTests.cs); the same two scripts with `-Target rust` (Clippy, rustfmt) |
| PowerShell reader (PowerShell's parser, [declarations.ps1](src/RaC.Templates.PowerShell/Reader/declarations.ps1), [PowerShellReader](src/RaC.Templates.PowerShell/PowerShellReader.cs), with Roslyn for `Types/`): N1 | [PowerShellInspectionTests](tests/RaC.Modeling.Tests/PowerShellInspectionTests.cs); both scripts with `-Target powershell` (PSScriptAnalyzer, Pester) |
| Python and TypeScript in the Saga fixture: Payments targets `python`, Orders `typescript`: N2 | [plans.yaml](tests/RaC.Modeling.Tests/Fixtures/Saga/models/plans.yaml); [AllocationTests](tests/RaC.Modeling.Tests/AllocationTests.cs), [GenerationTests](tests/RaC.Modeling.Tests/GenerationTests.cs) |
| Python reader (Python's `ast`, [declarations.py](src/RaC.Templates.Python/Reader/declarations.py), [PythonReader](src/RaC.Templates.Python/PythonReader.cs)); a local Python older than the toolchain's 3.15 gives way to the container: N3 | [PythonInspectionTests](tests/RaC.Modeling.Tests/PythonInspectionTests.cs); both scripts with `-Target python` (mypy, Ruff, pytest) |
| TypeScript reader (TypeScript's parser, [declarations.mjs](src/RaC.Templates.TypeScript/Reader/declarations.mjs), [TypeScriptReader](src/RaC.Templates.TypeScript/TypeScriptReader.cs)). The workspace's TypeScript 7 gives its syntax tree only through an unstable API, so the reader pins `typescript` 6.0.3 with its own lock file, as the Rust reader pins syn; the generator now breaks a long enumeration type as Prettier does: N4 | [TypeScriptInspectionTests](tests/RaC.Modeling.Tests/TypeScriptInspectionTests.cs); both scripts with `-Target typescript` (tsc, Prettier, Vitest) |
| Generation for every language, with `.rac-design.json` whatever the file names of a language | `Test-DesignGeneration.ps1 -Target <language>` |
| Messages on the wire: the reference [Wire](src/RaC.Scaffold/Model/Wire.cs), the payloads of the fixture, a codec and a test per payload in each language's shared package; the PowerShell catalogue is left out of a workspace without criteria, which PSScriptAnalyzer took for a broken module manifest: N5 | [PayloadTests](tests/RaC.Modeling.Tests/PayloadTests.cs); `Test-PayloadExchange.ps1` (the six languages, their linters and their tests) |
| Behavior: the SysML reader 1.2.0 reads `state def`, `exhibit state`, `entry; then`, `transition` with `accept` and `if`, `message` and `first a then b`; the rules 1.2.0 derive a state machine of the component and an interaction per scenario, with state and sequence views and the scenario in the trace: N6 | [DerivationTests](tests/RaC.Modeling.Tests/DerivationTests.cs) (state machine, views, the five blocking cases), [IndependentUmlReaderTests](tests/RaC.Modeling.Tests/IndependentUmlReaderTests.cs) (uml4net reads both); `Test-ModelInterchange.ps1` (SysML2Tools agrees on 244 facts) |
| Editor: `rac design serve` ([DesignServer](src/RaC.Modeling.Design/Server/DesignServer.cs)) derives the designs from the SysML files and the unsaved text of the editors, and serves the views, the trace of a requirement to its design, code and tests and back, and renames as reviewed proposals; RaC Links 0.11.0 shows the views, navigates the trace and applies a confirmed rename as one edit: N7 | [DesignServerTests](tests/RaC.Modeling.Tests/DesignServerTests.cs); [design.test.js](tools/vscode-rac/design.test.js) (the helpers, and the real server over the Saga fixture) |
| N8: the UML agreement record `.rac-uml.json`; the reverse rules `field-to-attribute` and `multiplicity-to-multiplicity`; `--decide <subject>=rename`; the payload warning of an inspection | [InspectionTests](tests/RaC.Modeling.Tests/InspectionTests.cs) (an export before a change of the system, a moved record, a new field, `int?` then a list, a decided rename, also with a new type, the payloads of `int` to `string`), and the same new field, multiplicities and decided rename in [PhpInspectionTests](tests/RaC.Modeling.Tests/PhpInspectionTests.cs), [PowerShellInspectionTests](tests/RaC.Modeling.Tests/PowerShellInspectionTests.cs), [PythonInspectionTests](tests/RaC.Modeling.Tests/PythonInspectionTests.cs), [RustInspectionTests](tests/RaC.Modeling.Tests/RustInspectionTests.cs) and [TypeScriptInspectionTests](tests/RaC.Modeling.Tests/TypeScriptInspectionTests.cs), through [ReverseRules](tests/RaC.Modeling.Tests/ReverseRules.cs); `Test-DesignInspection.ps1` for the six languages (regeneration of RaC's files only, and the four changes with each real parser) |
| `rac publish` packs C#: `dotnet pack` in the container of the toolchain into `Registries/.nuget/feed`, which `rac test` copies to `.rac/registry`; a C# product workspace names its product in `rac.toolchain.json` (csharp15 generator 1.4.0): N8 | [RegistryTests](tests/RaC.Toolchain.Tests/RegistryTests.cs) (NuGet file names); `Test-DesignGeneration.ps1 -Container` (Contracts published, Orders restored from it, both pending checks fail with their reasons) |

## Stages

### N1 · PowerShell and its companion C#

PowerShell declares enumerations and classes in `<Module>.psm1`; every type that it cannot declare is C# under `Types/`, which the module compiles when it is imported ([PowerShellTransformer](src/RaC.Templates.PowerShell/PowerShellTransformer.cs)).

- `src/RaC.Templates.PowerShell/Reader/declarations.ps1`: parses the `.psm1` files of `modules/<Module>` with `[System.Management.Automation.Language.Parser]::ParseFile`, never imports them, and writes the enumerations, classes, constructors, methods, properties and their locations as JSON, with the parse errors at their line and column.
- `PowerShellReader`: maps the PowerShell types back to the design (`[long]` is Int64, `IReadOnlyList[T]` a list, `Nullable[T]` an optional value, a parameter named `inputValue` is `input`), and reads `Types/*.cs` with the C# reader of RaC.Interchange.CSharp under the namespace `<Module>.PowerShell`. One model results; a type that is both is reported.
- CLI: `rac design inspect --from powershell`, through [CodeReaders](src/RaC.Cli/CodeReaders.cs).
- Evidence: `PowerShellInspectionTests` with the parser's output as a fixture, and `Test-DesignInspection.ps1 -Target powershell` on Payments: PSScriptAnalyzer and Pester through `Test-DesignGeneration.ps1 -Target powershell`, a private change (a hidden method), an ambiguous change (a renamed field of a C# record of Contracts), a changed field type and a public method of the PowerShell class.

### N2 · Python and TypeScript in the fixture

No plan of the Saga fixture selects Python or TypeScript, and generation refuses a target that a plan does not select. Payments gets `python` and Orders `typescript` in [plans.yaml](tests/RaC.Modeling.Tests/Fixtures/Saga/models/plans.yaml), and the tests that list the languages of a plan follow.

### N3 · Python

- `src/RaC.Templates.Python/Reader/declarations.py`: parses with `ast` (no import, no run), writes classes, dataclasses, enums, protocols, functions, annotations as text and locations.
- `PythonReader`: maps back through the projection (`int` is the width of the design, `list[T]` and `Sequence[T]` are the design's list, `T | None` an optional value, snake_case names back to the design's), and reports what it cannot read.
- Evidence: `PythonInspectionTests` with a fixture; both scripts with `-Target python` (Ruff or the checks of the profile, pytest) on Payments.

### N4 · TypeScript

- `src/RaC.Templates.TypeScript/Reader/declarations.cjs`: loads the `typescript` package that the workspace installs, parses with `ts.createSourceFile` (no type check, no emit) and writes the exported declarations.
- `TypeScriptReader`: maps back through the projection (`number` is the number of the design, `readonly T[]` a list, `T | undefined` an optional value).
- Evidence: `TypeScriptInspectionTests` with a fixture; both scripts with `-Target typescript` (tsc, Vitest) on Orders.

### N5 · Payloads between Orders and Payments

Matching type names give no transport guarantee. The agreed wire representation is JSON, one object per message, whose keys are the names of the attributes in the system (`orderId`), in their order, and whose values are strings, booleans, integers and numbers. A program refuses a non-object, a missing key, a value of another type and an integer that is not a whole number from -2³¹ to 2³¹-1; `3.0` is the integer 3, since JavaScript cannot tell them apart. It ignores an unknown key. Arrays and nested objects are left for when a message holds one.

- [Wire](src/RaC.Scaffold/Model/Wire.cs) is the reference: which records are messages, `Refusal` (why every program refuses a payload) and `Expected` (what a program writes back).
- Generation: a shared package's model is a message set, with the payloads of `models/payloads/<Message>/valid/*.json` and `invalid/*.json`. A payload that its folder contradicts, or whose name is not lower-case words joined by `-`, is an error that blocks the generation.
- Each pack writes a codec (`encode`, `decode`), which RaC rewrites and inspection skips, and one test per payload: Python `_wire.py` (not imported by `__init__`), TypeScript `wire.ts` (exported as `./wire`), Rust `pub mod wire` with serde_json, PHP class `Wire`, C# `Wire.g.cs`, PowerShell `Types/Wire.g.cs` (the C# pack's codec). A valid payload decodes and encodes back to the JSON value of `Expected`; an invalid one is refused.
- `scripts/Test-PayloadExchange.ps1`: generates Contracts in each language from a copy of the fixture, runs its linters and its tests, which must all pass. As every language agrees with the same reference on the same payloads, any two exchange them. No message travels between two running programs.

### N6 · Behavior: states and interactions of the Saga

- SysML subset: `state def` with states and no actions inside them, `exhibit state`, `entry; then <state>;`, `transition` with `accept <parameter> : <message>` and an `if` guard kept as text, and an ordered scenario of `message` usages in a verification case (`first a then b;`). An `entry` or `do` action, and a `succession` that is not `first a then b`, stay in the source and are reported.
- UML: the state machine is the `ownedBehavior` of the component of the part that exhibits it; a transition is triggered by the `CallEvent` of the operation that receives what it accepts, and owns its guard as an `OpaqueExpression` in SysML. A verification case with messages is an `Interaction` in each plan that realizes what it verifies. Every element has its correspondence. What the designs cannot hold blocks the plan: `unreceived-trigger`, `unsupported-transition`, `multiple-entries`, `unordered-scenario`, `unsupported-lifeline`.
- Generation: the verification case stays one pending test, named by its ID, which fails until someone writes it. RaC writes no test from a scenario.
- Evidence: the Saga fixture has the retry state machine and three scenarios: one retry then the same rejection (AC-RETRY-001), release at once with retry disabled (AC-RETRY-002), and a rejection that names its attempt (AC-REJECT-001, in Payments). The stale rejection that the coordinator ignores has no scenario: the state machine has no transition for it. SysML2Tools agrees on the facts, except the metadata in the body of a message or a transition, which it drops; uml4net reads the state machine and the interactions, and leaves a guard out of the owned elements of its transition, which the test walks on its own.

### N7 · Editor: views and trace navigation in RaC Links

- `rac design serve <manifest>` is a server of its own, beside `rac lsp`: it reads no C# and builds nothing, so it starts at once and runs on the computer. It derives with `DesignWorkspace.Load` and the texts of the open editors, a moment after the last change, and publishes the views (the components with what is outside, the classes of each design, the state machines and the sequences), the state of the derivation, and the diagnostics on their lines. When the system cannot be read, the last views stay, marked stale.
- Trace navigation: `design/at` gives the element under the cursor, the requirements whose trace it is part of and its design elements; `design/trace` gives a requirement with what satisfies it, the operation that realizes it at its line in `.rac/models`, its verification cases with their scenarios and interactions, and the lines of the generated workspaces that name the operation it binds (code) or a verification case (tests). `design/locate` goes back from such an ID, or from an `xmi:id`, to the element of the system.
- Edits: `design/rename` proposes the edits of every place that names an element and what they change in the designs, with a token; `design/confirm` tells whether the current texts still give that token. The extension asks, confirms, and applies the edits with one `WorkspaceEdit`, which one undo takes back. Nothing is saved.
- Not done: the GLSP diagram does not draw the design views (they are Mermaid, drawn by beautiful-mermaid in a webview), the server does not run in the container, and no edit other than a rename is offered from the editor. The editor test of `Test-Extension.ps1` does not drive the new commands yet.

### N8 · The gaps of the design path

- **`rac publish` packs C#** (done): `dotnet pack` in the container into the nearest `Registries/.nuget/feed`, which `rac test` copies to `.rac/registry`, where the generated `nuget.config` reads it, so that a C# plan gets its packages as the other languages do. `Test-DesignGeneration.ps1 -Container` takes that way; without the switch it still packs with the .NET SDK of the computer, so that the C# check needs no container.
- **An agreement record for exported UML** (done): `rac design derive --out <dir>` writes `.rac-uml.json`, the name and the type of every element that the export holds, with `DesignAgreement` as for code. An inspection of that folder lays it over the baseline: a change that only the system made since the export is out of sync, not a proposal to undo it. An applied inspection moves the record of the elements that agree. A folder without the record is compared with the baseline alone, as before.
- **Reverse rules**:
  - (done) a new field of a value in code becomes a new attribute of its item in the system (`field-to-attribute`), before the `}` of the item, with the ID `<item>-<attribute>`;
  - (done) a list or an optional value of the same type becomes a multiplicity of the attribute (`multiplicity-to-multiplicity`): `[0..1]`, `[*]` or `[1]`;
  - (done) a rename in code is ambiguous until someone decides it with `--decide <subject>=rename` on `rac design inspect` and `rac design apply`; the token covers the decision, the element keeps its ID and takes the name through `name-to-name`;
  - (done, after N8) the same three rules are tested in the five other languages, with the parsers' declarations in the unit tests and with the real parsers in `Test-DesignInspection.ps1`. On the way: a reader binds what its language does not say (the integer of a TypeScript `number`, of a Python or PHP `int`) to the design's type at the same place, also from an optional value to a list (`TypeRef.ItemOf`, `TypeRef.ValueOf`); a decided rename reads the code again against the design as the rename makes it; and a rename that also changes the type proposes both, where the type change was lost before;
  - (not done) a new type in a plan's code becomes a class of its refinement file: a refinement holds operations only, and a class there needs its own forward rule, its views and its generation.
- **Payloads follow a change of a message** (done, found on the way): an inspection that changes a field of a message warns about each payload that the change contradicts (`payload`), as generation would judge it. `Test-DesignInspection.ps1` corrects the payloads with the change, expects the regeneration to rewrite only RaC's files (codec, payload tests, `.rac-scaffold.json`), and builds the C# after it, since the old codec no longer compiles against the changed record.
- **A patcher** (not done): a text edit at the declaration that the reader locates would rename a member without its uses, so code that compiled would no longer compile. It needs the semantic rename of each language (Roslyn's `Renamer` for C#, over the plan and the packages that it imports), confirmed by a fresh read. Until then an out-of-sync finding shows the change to make.

## Checks at the end

`scripts/Test-Solution.ps1`, `Test-ModelInterchange.ps1`, `Test-DesignGeneration.ps1` and `Test-DesignInspection.ps1` for every language, `Test-PayloadExchange.ps1`, `Test-ReqifExchange.ps1`, `Test-RacServer.ps1` and `Test-Extension.ps1`. README and SUPPORT files say what each rule guarantees, per language.
