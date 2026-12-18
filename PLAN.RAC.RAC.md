# RaC.Rac: RaC described in RaC

**Proposal.** Write RaC's own specification in C#, in `src/RaC.Rac`, the way the examples are written. It gives RaC's requirements, features, toggles and criteria, the tests linked to them, and their evidence: test results, coverage and mutation. Every link is a symbol. From a requirement, C# navigation and RaC's tools both reach the RaC code that keeps it and the test that shows it, and come back. Describing RaC shows gaps in RaC. Each gap is fixed in RaC itself, and RaC.Rac uses the fix.

Nothing in this plan is implemented yet. It follows [PLAN-CSharp.md](PLAN-CSharp.md) §12.1 (RaC described in RaC) and milestone 3 ("Describe RaC's own gate as C# requirements"). It builds on the static reader of [PLAN-Bidirectional.md](PLAN-Bidirectional.md).

## Context

RaC describes Result, Builder and Saga, but not itself. Its own promises live in the README and in loose assertions: about 60 lines of `Check(...)` at the end of [tests/RaC.Checks/Program.cs](tests/RaC.Checks/Program.cs), and the asserts of [GraphChecks.cs](tests/RaC.Checks/GraphChecks.cs). Examples of those promises: stable IDs, reading never runs code, scaffold never changes your files, a pending obligation is never a pass. No promise has an ID, and nothing links a promise to the code that keeps it or to the test that shows it.

RaC.Rac has a point only if it can be navigated in both directions:

- **C# alone.** From a requirement you reach its feature, the RaC method that the feature binds, the criterion and the test with Go to Definition, and Find All References goes back. Every link is a symbol. No string IDs.
- **RaC tools.** `rac links`, `rac impact`, the hover and the diagram work on RaC's own sources, such as `src/RaC.Frontend/StaticReader.cs`, as they work on `OrderSaga.cs` today.

Writing it shows gaps in RaC: a product made of several assemblies, toggles that do not expire, constructors as operations, and coverage and mutation that exist only for Saga.

## Decisions

Taken on 2026-12-18.

1. **One specification, `RAC`, whose product is made of components.** The SDK gains `Specification.Components`. The IDs look like `RAC:REQ-012`.
2. **Coverage and mutation come from RaC's own engine.** SagaMutations and CoverageProbes become a reusable component that works on any product from its `rac.inputs`, scoped to the bound operations, with results per test.
3. **The scope is all of RaC.** That covers the C# components, the VS Code extension, the PowerShell scripts, the containers and the template packs. Parts that are not C# are linked by records and by test results imported by criterion ID.
4. **Toggles are both release and operational.** Release toggles, with an expiry date, guard in-flight features. A new kind of toggle, without expiry, covers today's switches. Both read typed option records that RaC owns.

## 1. What "navigable" requires

These rules apply to the whole plan, and the exit tests of §7 check them.

- Each concept is a type, and each relation is a marker interface, `[Id(typeof(...))]` or an `Operation.Bind` lambda. A record points to a file by `Path`, and a new check requires that the file exists.
- Each operation binds a real RaC method. Ctrl+click in the lambda opens RaC's source. RaC's sources get navigation sites, so the hover and `rac links file:line:col` work inside `src/`.
- Each test that is a witness names its criterion: `[TestMethod, Id(typeof(AC_SCAF_001_...))]` in C#, and the criterion ID in the test title elsewhere (§5.5).
- Fixtures that criteria use live in the internal namespace `RaC.Rac.Fixtures`. Both readers only register exported types of the namespace of the specification, so fixtures never become RAC concepts.

## 2. Gaps in RaC, fixed in RaC

### 2.1 A product made of components (SDK, both readers, graph)

- [Specification.cs](src/RaC.Sdk/Specification.cs): add `public virtual IReadOnlyList<Type> Components => [Subject];`, with one marker type per assembly.
- [NativeCompiler.cs](src/RaC.Compiler/NativeCompiler.cs) and [StaticReader.cs](src/RaC.Frontend/StaticReader.cs):
  - When more than one component is declared, each one becomes a node `RAC:COMPONENT:<assembly>`, linked to `RAC:PRODUCT` by a new relation, `componentOf`.
  - An operation is `declaredOn` its component.
  - `usesType` edges are also drawn between components.
  - The static reader reads `Components` as a collection of `typeof(...)`. Anything else gives RAC307.
  - A specification without `Components` gives today's graph exactly, so parity holds for the examples.
- Runner check: an operation's method belongs to one of the components. Today it must belong to `Subject.Assembly` ([Program.cs:51](tests/RaC.Checks/Program.cs#L51)).
- `rac scaffold` and `rac model` refuse a specification with several components, and say why ([ModelBuilder.cs](src/RaC.Modeling/ModelBuilder.cs)).

### 2.2 RaC is its own product

- The rule "a product does not depend on RaC" ([Program.cs:44](tests/RaC.Checks/Program.cs#L44)) becomes: no product references a `.Rac` assembly, and only RaC's own components (`RaC.*`) may reference RaC.Sdk. The build's `CheckProductDependencies` stays as it is, because RaC's projects are not `IsRacProduct`.
- RaC.Rac references every component. No component references RaC.Rac. The test projects reference RaC.Rac for the `AC_` types. The project graph stays acyclic.

### 2.3 RaC's projects record their build inputs

- [Directory.Build.targets](Directory.Build.targets): `RecordSemanticInputs` also runs for `src/RaC.*` projects, through a new `RacRecordInputs` property that is separate from `IsRacProduct`. Without it, RaC's sources have no navigation site.
- [Manifest.ForSpecifications](src/RaC.Frontend/Manifest.cs#L82) already follows the references from RaC.Rac to every component. Measure how much longer `rac graph` takes and record it in the README.

### 2.4 A runner extracted from RaC.Checks: `src/RaC.Runner`

Operations can only bind code that sits in a library, and the runner is in top-level statements today. Create `RaC.Runner` with these pieces:

| Piece | Content |
| --- | --- |
| `CheckRunner.Run(specs, RunOptions)` | The generic loop of Program.cs, lines 20 to 133 |
| `TestImport` | SagaTestRun, generalized: every test assembly that has `[Id]` methods is run with VSTest and its TRX file is imported. The Result tests (xunit) are included |
| `TraceReport` | Moved here |
| `RunOptions` | RequireComplete, plus the evidence and release switches of §4.2 |
| `ITraceCheck` | Criteria that verify the merged graph, run before export, with their results recorded as evidence. The generic asserts of GraphChecks move here |

RaC.Checks becomes a thin host: this repository's specifications and nothing else. Its Saga-specific asserts, Program.cs lines 135 to 192, become RAC criteria with internal fixtures.

### 2.5 Toggle kinds (SDK)

- Add `public abstract class OperationalToggle<TContext> : Toggle<TContext>`, which seals `Expires` to `DateOnly.MaxValue` and documents that it never expires. The existing `Toggle<TContext>` stays the release toggle, so `RetrySwitch` does not change.
- New runner check: a release toggle whose expiry date has passed fails the run.

### 2.6 Constructors as operations (SDK, both readers)

`Operation.Bind(() => new NativeCompiler(...))` is accepted, as a `NewExpression` and as an `ObjectCreationExpressionSyntax`. Its default ID is `OP-NEW-<TYPE>`. NativeCompiler does all its work in its constructor, so it needs this.

### 2.7 Coverage and mutation as typed requirements (SDK)

- Append `Method.Coverage` and add `Verification.Coverage`. It is appended, so the numeric values of the enum do not change.
- `CoverageRequirement` (`MinimumStatementRatio`) and `MutationRequirement` (`MinimumKillRatio`) are `QualityRequirement`s with `Quality.Maintainability`, modelled on `LatencyRequirement`.
- `CoverageMeasure<F, R>` and `MutationMeasure<F, R>` are criteria that the runner fills from the engine of §5.4, as `LatencyMeasure` is filled.

### 2.8 Requirement evaluation (a first, local gate)

- `RaC.Runner.Evaluator` computes a `RequirementEvaluation` ([Verification.cs](src/RaC.Sdk/Verification.cs)) for each requirement and scope:
  - **Required methods.** `RequirementPolicy.RequiredEvidence`.
  - **Observed methods**, from the evidence of the tests that check its criteria:
    - a passed `Process` gives Process; other passed criteria and tests give Test;
    - fuzz and property scores give Fuzzing and Property;
    - a met mutation threshold gives Mutation, and a met coverage threshold gives Coverage;
    - an `Inspection` record that verifies the requirement gives Inspection.
  - **Status.** The requirement is Satisfied only when the evidence is current (same product build), complete, passed, and `IsMetBy` holds. Otherwise the evaluation names what is missing.
- Store it as an optional `evaluations` field of the snapshot. The schema stays at 2, as for `basis` in PLAN-Bidirectional §6.
- `rac summary` counts the statuses. `rac explain <id>` lists the missing methods by scope.

## 3. The project `src/RaC.Rac`

- `RaC.Rac.csproj` references RaC.Sdk and every component. It is added to [RaC.slnx](RaC.slnx).
- Components that bind internal methods get `<InternalsVisibleTo Include="RaC.Rac" />`, as RaC.Cli does.
- `[Spec("0.1.0", Style.Industrial, Assurance.High)]`. Industrial style requires a source or a parent for every requirement. Use `Origin.Decision` with PLAN-CSharp §n, PLAN-Bidirectional §n or the README.

```text
src/RaC.Rac/
  RaC.Specification.cs   RacSpecification: Subject, Components, Scopes, Operations (grouped by component)
  RaC.Toggles.cs         the 7 toggles of §4.2
  RaC.Risks.cs           RISK_001..005, ART_* records, PRE_* preconditions
  Identity.cs  Reading.cs  Navigation.cs  Checks.cs  Evidence.cs
  Scaffold.cs  Toolchain.cs  Editor.cs  Build.cs
                         one file per area: its requirements, features, AC_ records and native criteria
  Fixtures/              internal namespace RaC.Rac.Fixtures
```

```csharp
[Spec("0.1.0", Style.Industrial, Assurance.High)]
public sealed class RacSpecification : Specification
{
    public override Type Subject => typeof(RacTool);   // new public entry point of RaC.Cli; Program.cs calls it
    public override IReadOnlyList<Type> Components =>
    [
        typeof(RacId), typeof(TraceGraph), typeof(StaticReader), typeof(NativeCompiler), typeof(CheckRunner),
        typeof(EvidenceEngine), typeof(ModelBuilder), typeof(Scaffolder), typeof(FileWriter), typeof(CSharpTransformer),
        typeof(RustTransformer), typeof(TypeScriptTransformer), typeof(PythonTransformer), typeof(PhpTransformer),
        typeof(Toolchain), typeof(RacTool)
    ];
    // Two scopes: every toggle at its default, then every toggle flipped. Each toggle gets an enabled and a disabled
    // witness (PLAN-CSharp §6). Add a scope only when two toggles interact.
    public override IReadOnlyList<ExecutionScope> Scopes(DateOnly date) => RacScopes.DefaultsAndFlipped(date);
    public override IReadOnlyList<Operation> Operations =>
    [
        Operation.Bind((Type marker) => RacId.Format(marker)).Named("ID-FORMAT").For<FEAT_IDENTITY>(),
        Operation.Bind((ManifestWorkspace w, CancellationToken t) => StaticReader.ReadAsync(w, true, null, t),
            new PRE_TRUSTED_BUILD()).Named("STATIC-READ").For<FEAT_STATIC_READ>().For<FEAT_NAVIGATION>(),
        // ... the table of §4.1
    ];
}
```

## 4. Catalogue

### 4.1 Components and bound operations

| Component | Operations (method, then OP ID) | Features |
| --- | --- | --- |
| RaC.Sdk | `RacId.Format` → ID-FORMAT, `Applicability.AppliesTo`, `FeatureContext.Validate` → VALIDATE-CONTEXT, `RequirementPolicy.Validate`/`RequiredEvidence`, `VerificationStrategy.IsMetBy`, `LatencyPlanner.Plan` | IDENTITY, SCOPES, POLICY |
| RaC.Graph | `TraceGraph.Link`, `Validate` → VALIDATE-GRAPH, `Impact`, `Related`, `Export`, `Snapshot.Read`, new `TraceQuery.At` (taken out of the CLI's Program.cs) | NAVIGATION, IMPACT, TRACE |
| RaC.Frontend | `StaticReader.ReadAsync`, `StaticTrace.ReadAsync`, `Manifest.Discover`/`ForSpecifications`, `ManifestWorkspace.Load`, `SymbolKeys.Key` | STATIC-READ, NAVIGATION, BUILD-INPUTS |
| RaC.Compiler | `new NativeCompiler(...)` (§2.6), `TraceBuilder.Merge`/`Differences`, `Observe` | TRACE, CHECKS |
| RaC.Runner (new) | `CheckRunner.Run`, `TestImport.Import`, `TraceReport.Save`, `Evaluator.Evaluate` | CHECKS, TEST-EVIDENCE, EVALUATION |
| RaC.Evidence (new) | `EvidenceEngine.MeasureAsync`, `Mutator.Mutants`, `Probes.Instrument` | COVERAGE, MUTATION |
| RaC.Modeling, RaC.Scaffold, RaC.Scaffold.Files | `ModelBuilder.Model`, `SpecLoader.Load`, `Scaffolder.Plan`, `PackVerifier.Verify`, `FileWriter.Preview`/`Apply` | SCAFFOLD, TEMPLATE-PACKS |
| RaC.Templates.* | `<Language>Transformer.Project` → PROJECT-RUST, PROJECT-TYPESCRIPT and so on, plus `CSharpTransformer`'s reading direction | TRANSFORM |
| RaC.Toolchain | `Toolchain.Resolve`, `EngineSettings.Resolve`, `WorkspaceMounts.Create`, `ToolchainRunner.RunAsync`/`InstallAsync`, `PackageRegistry.CopyTo`, `HostLinks.RestoreAsync`, `Machine.Compare` | CONTAINER-RUN, MACHINE, REGISTRIES |
| RaC.Cli | `RacTool.RunAsync` (dispatch and exit codes), `QueryCommands.Links`/`Impact`/`Summary`/`Explain` (taken out of Program.cs) | NAVIGATION, IMPACT, CLI |

The VS Code extension, the scripts and the containers have no C# method. They are `Design` records that point to their files, and their tests are linked as in §5.5.

### 4.2 Toggles

Each toggle reads a property of an option record that RaC owns. The CLI builds these records from its arguments. Each witness checks `Toggle.Matches(context, scope)`, as `OrderFixture` does.

| Toggle | Kind | Reads | Default | Expires | Guards |
| --- | --- | --- | --- | --- | --- |
| `RequireCompleteSwitch` | operational | `RunOptions.RequireComplete` (RaC.Runner) | off | — | REQ-019 |
| `VerifySourcesSwitch` | operational | `ReadOptions.Verify` (RaC.Frontend, replaces the `verify` parameter) | on | — | REQ-010 |
| `ScaffoldPreviewSwitch` | operational | `ScaffoldOptions.Preview` (RaC.Scaffold, `--diff`) | off | — | REQ-031 |
| `InstallSwitch` | operational | `RunRequest.Install` (RaC.Toolchain, `--no-install`) | on | — | REQ-037 |
| `SharedEvidenceEngineSwitch` | release | `RunOptions.SharedEvidenceEngine` | off | 2027-03-31 | Saga moves to the engine of §5.4. Delete SagaMutations and the toggle once they agree |
| `LiveServerSwitch` | release | `EditorOptions.LiveServer` (RaC.Cli, `rac lsp`) | off | 2027-06-30 | FEAT_LIVE_SERVER, REQ-044 |
| `BasisSwitch` | release | `RunOptions.RecordBasis` (PLAN-Bidirectional §6) | off | 2027-06-30 | FEAT_BOX_STALENESS, REQ-045 |

### 4.3 Requirements by area

Each requirement is a class named `REQ_NNN_Descriptive_Name`. Each feature satisfies the requirements of its area. Each criterion is a record named `AC_<AREA>_NNN_...`. "Native" means a criterion in RaC.Rac that RaC.Checks runs.

**Identity, scopes and policy.** FEAT_IDENTITY, FEAT_SCOPES and FEAT_POLICY, on RaC.Sdk.

| REQ | Statement | Class / verification | Witnesses |
| --- | --- | --- | --- |
| 001 | A concept's ID comes from its declaration. A numbered prefix survives descriptive renames | Functional / Test | Native, from Program.cs: PayOnce gives AC-RES-002, REQ-008 |
| 002 | Reflection and the sources give the same IDs and edges | Constraint / Test | Native: `TraceBuilder.Differences` is empty for every specification |
| 003 | Two declarations with one ID are reported, and no trace is written | Functional / Test | Native (GraphChecks sample), Frontend.Tests |
| 004 | A requirement applies exactly in the scopes its applicability selects | Functional / Test+Property | Native: the retry case, plus a property over generated scopes |
| 005 | A risk rule adds obligations and never removes declared ones | Functional / Test | Native, from Program.cs (riskPolicy) |
| 006 | Style rules are enforced: statement, rationale, owner, source or parent, assurance never lowered | Functional / Test | Native, with fixtures on `RequirementPolicy.Validate` |
| 007 | A release toggle past its expiry fails the checks. An operational toggle never expires | Functional / Test | Native |

**Reading, navigation and impact.** FEAT_STATIC_READ, FEAT_NAVIGATION and FEAT_IMPACT.

| REQ | Statement | Class / verification | Witnesses |
| --- | --- | --- | --- |
| 008 | The structure is read without loading or running the specification | Security / Test | Frontend.Tests: no `.Rac` assembly in the AppDomain |
| 009 | A declaration that only running could read gets RAC307 at its span, and no edge | Functional / Test | Frontend.Tests: an Applicability returned by a helper |
| 010 | Where verification is on, a source changed since the build is refused | Functional / Test | Frontend.Tests, in both states |
| 011 | Each declaration and reference in repository sources has a site. Generated and external files have none | Functional / Test | ITraceCheck from GraphChecks, Frontend.Tests |
| 012 | A file, line and column resolves to one concept, or to a clear error | Interface / Test | Native on `TraceQuery.At` |
| 013 | Impact lists each node once, with a shortest path, and never crosses `satisfies` to sibling criteria | Functional / Test+Property | ITraceCheck (REQ-009 latency, toggle impact), plus a property on random DAGs |
| 014 | Dependency relations form no cycle | Functional / Test | Native |
| 015 | Queries refuse a trace whose source hashes changed | Functional / Test | Native on `QueryCommands` |
| 016 | A requirement without a criterion stays in the graph | Functional / Test | ITraceCheck |

**Checks and evidence.** FEAT_CHECKS, FEAT_TEST_EVIDENCE, FEAT_COVERAGE, FEAT_MUTATION and FEAT_EVALUATION.

| REQ | Statement | Class / verification | Witnesses |
| --- | --- | --- | --- |
| 017 | A failing criterion makes the run exit with 1, and its reason is recorded | Functional / Test | Runner.Tests, on a fixture specification |
| 018 | A criterion without a native pass path is pending, with its missing capability, and never passed | Functional / Test | Runner.Tests |
| 019 | Where completeness is required, a pending obligation fails the run | Functional / Test | Runner.Tests, in both states |
| 020 | A criterion runs in every scope where its feature is on and its guards match, and in no other | Functional / Test | Native, from Program.cs |
| 021 | A criterion that is orphaned, or that verifies something its feature does not satisfy, fails | Functional / Test | Runner.Tests |
| 022 | Each linked test gets the result of a run of this build. A wrong result count is refused | Functional / Test | Runner.Tests (TRX import) |
| 023 | The statements of bound operations that each linked test runs are recorded. Product files are never touched | Functional / Test | Evidence.Tests |
| 024 | Mutants of bound operations are compiled in memory. Each test's kills are recorded over one denominator | Functional / Test | Evidence.Tests, Saga parity |
| 025 | If the plain or probed build fails a passing test, the engine stops and grants nothing | Reliability / Test | Evidence.Tests |
| 026 | Without current, complete, passed evidence that meets the strategy, a requirement is never satisfied | Reliability / Test+Mutation | Runner.Tests, with injected stale, pending, failed and absent evidence |
| 027 | Raw counts are published. No mutants, no eligible mutants, a missing capability and an absent report are told apart | Interface / Test | Evidence.Tests |
| 028 | Linked tests run at least N% of the statements that RAC operations reach | CoverageRequirement / Coverage | `CoverageMeasure` criterion |
| 029 | At least M% of the mutants of RAC operations are killed | MutationRequirement / Mutation | `MutationMeasure` criterion |

N and M are set to the first measured baseline, rounded down, and only ever raised (§7, phase 4).

**Scaffold.** FEAT_SCAFFOLD, FEAT_TRANSFORM and FEAT_TEMPLATE_PACKS.

| REQ | Statement | Class / verification | Witnesses |
| --- | --- | --- | --- |
| 030 | A file that RaC did not write, or that was edited, is never replaced. The conflicts are listed, nothing is written, exit code 1 | Reliability / Test | FileWriterTests: `AFileThatRacDidNotWriteIsNotReplaced`, `AnEditedGeneratedFileBlocksEveryWrite`, `ARetiredCriterionIsTheUsersDecision` |
| 031 | Where preview is on, nothing is written | Functional / Test | `FileWriterTests.PreviewWritesNothing` |
| 032 | One failing test per criterion. A rerun adds only the tests of new criteria | Functional / Test | `ANewCriterionLeavesWrittenTestsAlone`, LanguageTests |
| 033 | Each transformer writes the product's structure, or refuses and says why | Functional / Test | The five *TransformerTests |
| 034 | A pack's output equals its golden files byte for byte, and its digest matches | Constraint / Test | PackTests |
| 035 | Template packs are MIT-0: generated files owe RaC nothing | Constraint / Inspection | `ART_TEMPLATE_LICENSES` (Inspection record) |

**Toolchain.** FEAT_CONTAINER_RUN, FEAT_MACHINE and FEAT_REGISTRIES.

| REQ | Statement | Class / verification | Witnesses |
| --- | --- | --- | --- |
| 036 | A container sees the workspace read-only and without `.git`. It writes only to `.rac` and `--write` paths | Security / Test | RunnerTests and WorkspaceMounts |
| 037 | Where installing is on, `rac test` and `rac run` install the dependencies first | Functional / Test | RunnerTests, in both states |
| 038 | `rac test` exits with 0, 1, 2 or 3 as the README documents | Interface / Test | A new CLI test |
| 039 | `.container.local.yaml` overrides `.container.yaml` key by key | Functional / Test | ConfigurationTests |
| 040 | `machine create` and `machine apply` show their commands and ask first | Functional / Test | MachineTests |
| 041 | A product republished under the same version is seen by the products that use it | Functional / Demonstration | RegistryTests, then a PlannedCheck for Test-Registry.ps1 (§5.5) |

**Editor.** FEAT_EDITOR, FEAT_DIAGRAM_EDIT, FEAT_LIVE_SERVER and FEAT_BOX_STALENESS.

| REQ | Statement | Class / verification | Witnesses |
| --- | --- | --- | --- |
| 042 | A relation drawn or removed in the diagram becomes the matching base-list edit. Undo restores the bytes | Functional / Test | ConceptEditsTests in tests/RaC.Frontend.Tests and host-test.js (JUnit, §5.5) |
| 043 | No graph content is sent to a remote service. Only reviewed licenses are bundled | Security / Inspection | Inspection record, and the license gate of build.cjs |
| 044 | Where the live server is on, a relation typed in C# shows within 1 s, without a build | Latency / Measure | `LatencyMeasure`, pending until the host-test timing is imported |
| 045 | Where basis recording is on, only tests whose basis changed show as stale | Functional / Test | PlannedCheck until PLAN-Bidirectional step 6 |

**Build and architecture.** FEAT_BUILD_INPUTS and FEAT_PRODUCT_BOUNDARY.

| REQ | Statement | Class / verification | Witnesses |
| --- | --- | --- | --- |
| 046 | Each product, specification, test and RaC project records its compiler inputs | Functional / Test | Frontend.Tests (Manifest) |
| 047 | A product references neither RaC nor a specification. RaC's components may reference RaC.Sdk, never a `.Rac` | Constraint / Test | A fixture product that fails to build, and the assembly check |
| 048 | RaC.Sdk references no other component. Component dependencies follow the declared direction | Constraint / Analysis | ITraceCheck on the `usesType` edges between COMPONENT nodes |

### 4.4 Risks, records and preconditions

**Risks.** Each risk is reduced by the requirements that declare `IAddresses<>` on it.

| Risk | Reduced by |
| --- | --- |
| RISK_001_False_Green | REQ-024, 026, 029 |
| RISK_002_Running_Untrusted_Code | REQ-008, 036 |
| RISK_003_Overwriting_User_Work | REQ-030 |
| RISK_004_Stale_Evidence_Shown_Current | REQ-015, 026 |
| RISK_005_Id_Drift | REQ-001, 002 |

**Records.**

- `ART_EXTENSION` points to [tools/vscode-rac/README.md](tools/vscode-rac/README.md).
- `ART_BIDIRECTIONAL` points to [PLAN-Bidirectional.md](PLAN-Bidirectional.md).
- `ART_TEMPLATE_LICENSES` is an Inspection record that points to a new review file.
- New check: every record's `Path` exists. Saga's records point to `docs/...` files that do not exist: write them or remove the records.

**Preconditions.**

- `PRE_TRUSTED_BUILD`: analyzers and generators run in the process.
- `PRE_BUILT_FIRST`: `rac.inputs` exists.

## 5. Witnesses and evidence

### 5.1 Native criteria

The ad hoc asserts of Program.cs, lines 135 to 192, and the generic asserts of GraphChecks become RAC criteria: `Contract<F>`, `Invariant<F>`, or `ITraceCheck` for the merged graph. A criterion keeps the assert's meaning and gains an ID, a feature, a requirement and navigation.

### 5.2 Existing MSTest tests

RaC.Scaffold.Tests (111 tests) and RaC.Toolchain.Tests (49) get `[Id(typeof(AC_...))]` where a test witnesses a criterion, and a reference to RaC.Rac. Tests that witness nothing stay untagged. They still count for coverage and mutation.

### 5.3 New test projects

| Project | What it tests |
| --- | --- |
| `tests/RaC.Frontend.Tests` | Fixture workspaces with `Manifest` objects built in code: RAC307, verification, no assembly loaded, duplicates |
| `tests/RaC.Runner.Tests` | Fixture specifications in their own namespaces, over a tiny `tests/Fixtures/Fixture.CSharp` product: failure, pending, require-complete, orphans, TRX import, evaluation |
| `tests/RaC.Evidence.Tests` | The engine on Fixture.CSharp and on Saga |
| `tests/RaC.Rac.Tests` | One `DynamicData` row per (native criterion, applicable scope) of RacSpecification. Native criteria then also run under VSTest, so the engine measures their coverage and mutants |

### 5.4 The evidence engine: `src/RaC.Evidence`

It generalizes [SagaMutations.cs](tests/RaC.Checks/SagaMutations.cs) and [CoverageProbes.cs](tests/RaC.Checks/CoverageProbes.cs), which stay as the reference until `SharedEvidenceEngineSwitch` is removed.

1. **Scope.** The statements that each bound operation reaches inside its component: the transitive closure of the calls, resolved by Roslyn in the compilation of [ManifestWorkspace](src/RaC.Frontend/ManifestWorkspace.cs).
2. **Build.** Each component in scope is compiled again from its `rac.inputs`, with the `CoverageProbes` rewriter extended to every file in scope, and with mutant schemata: every mutant sits behind `RaCEvidence.Active == id`. The output goes to a shadow copy of each linked test project's output, under `.rac/evidence/<fw>/`. Product files are never written.
3. **Baseline.** VSTest runs on the shadow copy with no mutant active. A small in-process data collector (`InProcDataCollection`, from Microsoft.TestPlatform.ObjectModel, MIT) resets and saves the probes at each test's start and end, which gives coverage per test. A test that passed before and fails now stops the run (REQ-025).
4. **Mutants.** For each mutant, only the tests that reach its site are run, with `--filter` and `RAC_MUTANT=<id>`. A failed test kills the mutant. A timeout kills it too and is reported separately. The operators are relational, equality, logical, boolean literal, negated condition, arithmetic, removal of a void call, and the empty string. Each mutant is named `operator @ file:line:column`, so the extension can open its location.
5. **Results.**
   - `TestScores` gains optional coverage per file. Killed and Survived keep their type, `string[]`.
   - The engine adds aggregates per operation and per feature for `CoverageMeasure` and `MutationMeasure`.
   - The schema stays at 2, and trace.js ignores unknown fields until the extension shows them.
6. **Saga.**
   - Its generated cases become MSTest `DynamicData` rows, because the engine runs tests out of process.
   - The 8 hand-picked mutants stay as a fixture: each one must be produced by an operator, or be declared as a seeded mutant of the specification.
   - Once coverage and kills agree on both frameworks, delete SagaMutations, CoverageProbes and the toggle.
7. **Cost.** Opt-in, with `RaC.Checks --evidence coverage,mutation`. Coverage runs on every push, mutation every night.

### 5.5 Parts in other languages

- **Extension.**
  - Tests name their criterion, as in `test('RAC:AC-EDIT-001 ...')`.
  - `node --test --test-reporter=junit` writes `.rac/test-results/vscode-rac.junit.xml`.
  - `TestImport` reads JUnit XML. A test node is `RAC:TEST:vscode-rac:<file>:<title>`, linked by `checks` to the named criterion. An unknown ID fails the run. The site is found by searching for the title in the file.
- **Scripts.** Pester tests for the modules of `scripts/lib`, in `tests/Scripts/*.Tests.ps1`. A new `scripts/Test-Scripts.ps1` facade and its module write NUnit XML, which is imported the same way. Pester is Apache-2.0: add it to THIRD-PARTY-NOTICES.md.
- **Containers and CI demonstrations.** Test-Registry, Test-GoldenWorkspace and Test-LocalNuGetFeed stay PlannedChecks, with the missing capability "import of CI demonstration results", until their scripts write a result file that TestImport reads.

### 5.6 Who checks the checker

RaC.Checks verifies RaC, so a broken runner could pass itself. Three independent layers cover it:

1. RaC.Runner.Tests runs under VSTest, not under the runner, against fixtures with injected defects: a criterion that always fails, a pending criterion, stale evidence (PLAN-CSharp §12.2).
2. The engine mutates RaC.Runner and the Evaluator. A mutant that turns a failure into a pass must be killed (REQ-026, 029).
3. GraphChecks' structural invariants still run before every export.

## 6. Files to change

- **SDK**: [Specification.cs](src/RaC.Sdk/Specification.cs) (Components, Bind with constructors), [FeatureContext.cs](src/RaC.Sdk/FeatureContext.cs) (OperationalToggle), [Verification.cs](src/RaC.Sdk/Verification.cs) (Method.Coverage), [Requirements.cs](src/RaC.Sdk/Requirements.cs) and [Measurements.cs](src/RaC.Sdk/Measurements.cs) (coverage and mutation requirements and measures).
- **Readers**: [StaticReader.cs](src/RaC.Frontend/StaticReader.cs), [NativeCompiler.cs](src/RaC.Compiler/NativeCompiler.cs) (components, constructors), [TraceGraph.cs](src/RaC.Graph/TraceGraph.cs) (TraceQuery, optional evaluations, coverage per file).
- **Build**: [Directory.Build.targets](Directory.Build.targets) (RacRecordInputs), [RaC.slnx](RaC.slnx), [Directory.Packages.props](Directory.Packages.props) (Microsoft.TestPlatform.ObjectModel).
- **New projects**: `src/RaC.Rac`, `src/RaC.Runner`, `src/RaC.Evidence`, `tests/RaC.Frontend.Tests`, `tests/RaC.Runner.Tests`, `tests/RaC.Evidence.Tests`, `tests/RaC.Rac.Tests`, `tests/Fixtures/Fixture.CSharp`.
- **RaC.Checks**:
  - [Program.cs](tests/RaC.Checks/Program.cs) becomes a host.
  - SagaTestRun and TraceReport move to RaC.Runner.
  - GraphChecks splits into ITraceCheck criteria.
- **CLI**:
  - [Program.cs](src/RaC.Cli/Program.cs) becomes `RacTool` and `QueryCommands`, plus `explain`.
  - [ScaffoldCommands.cs](src/RaC.Cli/ScaffoldCommands.cs) builds `ScaffoldOptions`.
  - [ToolchainCommands.cs](src/RaC.Cli/ToolchainCommands.cs) builds `RunRequest`.
- **Scripts**:
  - [scripts/lib/Test-Solution.psm1](scripts/lib/Test-Solution.psm1) and its facade gain `-Evidence`.
  - Test-Extension writes JUnit.
  - Add Test-Scripts.ps1 and its module.
- **CI**: ci.yml (coverage) and containers.yml (nightly mutation).
- **Documentation**:
  - [README.md](README.md): a RaC row in the product table, RaC.Rac in the mermaid graph, "What the checks establish".
  - PLAN-CSharp §12.1 points to `src/RaC.Rac`.
  - The extension README describes the evaluations and the mutant locations.

## 7. Implementation order

Each phase ends green with `scripts/Test-Solution.ps1 -Checks`.

**0. Navigable RaC.**

- Work: RacRecordInputs (§2.3), components (§2.1), the independence rule (§2.2), constructors (§2.6). Extract `RacTool`, `QueryCommands` and `TraceQuery`.
- Exit test: parity is unchanged for the three examples.

**1. Skeleton.**

- Work:
  - RaC.Rac with the specification, the components, every requirement, feature, record, risk and operation of §4, and every `AC_` record.
  - Every criterion starts as a `PlannedCheck` with "witness not written".
  - RaC.Checks loads it.
- Exit tests:
  - The trace holds the RAC nodes.
  - `rac links src/RaC.Frontend/StaticReader.cs:71:43` gives `RAC:OP-STATIC-READ`.
  - Ctrl+click works in both directions in VS Code.

**2. Runner and witnesses.**

- Work:
  - RaC.Runner (§2.4).
  - Port Program.cs and GraphChecks into criteria (§5.1).
  - Tag the MSTest tests (§5.2).
  - Write Frontend.Tests and Runner.Tests (§5.3).
- Exit test: every RAC criterion has a witness that runs, or a PlannedCheck whose reason names a real missing capability.

**3. Toggles.**

- Work: OperationalToggle, the expiry check, the option records, the two scopes, the criteria guarded by `IWhenEnabled` and `IWhenDisabled`.
- Exit tests:
  - Each toggle has an enabled and a disabled witness.
  - A release toggle dated yesterday fails a fixture run.

**4. Evidence engine.**

- Work:
  - RaC.Evidence and RaC.Rac.Tests.
  - Coverage and mutation requirements and measures.
  - Saga behind `SharedEvidenceEngineSwitch`.
- Exit tests:
  - Saga's coverage equals CoverageProbes on both frameworks.
  - The 8 named mutants are produced and killed as today.
  - N and M of REQ-028 and REQ-029 are set from the measured baseline.
  - Then delete the legacy engine and the toggle.

**5. Evaluation.**

- Work: the Evaluator (§2.8), `rac summary`, `rac explain`, and the requirement status in the diagram.
- Exit test: injected stale, pending, failed and absent evidence each block satisfaction, and name why.

**6. Non-C# parts.**

- Work: JUnit and NUnit import, the tags in the extension's tests, Pester.
- Exit test: REQ-042 is satisfied from imported results.

**7. Documentation and CI.**

- Work: §6 documentation, the two workflows, the timings measured in the README.

## 8. Verification

```powershell
./scripts/Test-Solution.ps1 -Checks                       # both frameworks; RAC appears in the summary line
./scripts/Test-Solution.ps1 -Checks -Evidence              # adds coverage and mutation (phase 4)
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- graph               # 0 loaded .Rac assemblies, no diagnostic
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- links RAC:FEAT-STATIC-READ
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- links src/RaC.Frontend/StaticReader.cs:71:43
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- impact RAC:REQ-030 # lists FileWriterTests methods
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- explain RAC:REQ-029
./scripts/Test-Extension.ps1                               # extension tests, JUnit in .rac/test-results
```

Manual check in VS Code:

1. Ctrl+click `StaticReader.ReadAsync` in RaC.Specification.cs.
2. Find All References from StaticReader.cs back to the binding.
3. Hold Shift and hover `ReadAsync` in StaticReader.cs for the diagram.
4. Ctrl+click the `AC_SCAF_001_...` type of `[Id(...)]` in FileWriterTests.
5. Explore `RAC:FEAT-MUTATION` and open a surviving mutant at its line.

## 9. Risks

- **Workspace size.** The `rac graph`, `rac lsp` and trace times grow with every recorded RaC project. Measure them in phase 0. If they are too long, index RaC's components only when RaC.Rac is among the specifications that are read.
- **Mutation time.** Selecting tests by coverage, and running mutation only at night, keep it bounded. Time limits per mutant are mandatory.
- **Self-verification.** §5.6. A runner that is green on itself proves nothing without the independent layers.
- **ID churn.** Phase 1 fixes the numbers. Later renames must keep the prefixes (REQ-001).
- **Scope creep from PLAN-Bidirectional.** REQ-044 and REQ-045 stay pending behind their release toggles until those steps land. This plan does not implement them.
