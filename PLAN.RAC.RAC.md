# RaC.Rac: RaC described in RaC, starting from what exists

**Proposal.** Write RaC's own specification in C#, in `src/RaC.Rac`, by retro-planning: start from what the repository holds today and work back to the requirements. Each requirement states a promise that RaC already makes, in the README, in a diagnostic or in a comment of the code. Each operation binds a method that exists. Each criterion names a test or an assert that already runs. A promise that nothing checks stays a requirement with a pending criterion, and that is a finding of the plan, not a defect of it. RaC itself changes only where the description cannot be written without the change, and each change names the fact that forces it.

Nothing in this plan is implemented yet. It replaces the plan of 2026-12-18, which changed RaC first (components, a runner, an evidence engine) and described it afterwards. The four decisions of that plan stand (§3). It follows [PLAN-CSharp.md](PLAN-CSharp.md) §12.1 (RaC described in RaC), milestone 3 ("Describe RaC's own gate as C# requirements") and §7 ("Observations must never silently become requirements").

The inventory of §2 and §6 was taken on 2026-12-20, on the branch `language/php`, with the PowerShell work of the working tree included.

## 1. Method

These rules apply to every step. The exit tests of §7 check them.

1. **A promise makes a requirement.** A requirement is written only when the repository already states it: a sentence of the README, the message of a diagnostic or of a check, a documentation comment. Its `Sources` names that place, such as `new(Origin.Decision, "README.md", "Query the graph")`. The industrial style refuses a requirement without a source or a parent ([Verification.cs:94](src/RaC.Sdk/Verification.cs#L94)), so the runner enforces this rule.
2. **An observation is not a requirement.** What the code does and nobody promised is left out. A reviewer can promote it later. A statement of a plan, such as "within a second" in PLAN-Bidirectional, is not a promise of the product either.
3. **An existing method makes an operation.** `Operation.Bind` names a method that compiles today. A behaviour that sits where it cannot be bound, such as top-level statements, is moved, not rewritten (§4, G4).
4. **An existing witness makes a criterion.** A test stays where it is and gains `[Id(typeof(AC_...))]`. An assert of RaC.Checks moves into a criterion with the same condition. Part A writes no test for what RaC already does. A change to RaC brings the tests of the change.
5. **A promise without a witness stays visible.** It gets a `PlannedCheck` whose `MissingCapability` says which test is missing. The count of pending obligations is then the measure of what RaC promises and does not check.
6. **A change to RaC needs a fact.** Each gap of §4 cites the line that blocks the description. Nothing else changes in parts A and B.
7. **The examples do not move.** After each step, the part of the trace that describes Result, Builder and Saga is the same as before, apart from the start time. A new script, `scripts/Compare-Trace.ps1` with `scripts/lib/Compare-Trace.psm1`, compares two traces and ignores the IDs under `RAC:`.

## 2. What exists

### 2.1 Components

"Accepted today" means: the rules of the runner accept the assembly as a product, because it references neither RaC.Sdk nor a `.Rac` assembly ([Program.cs:44](tests/RaC.Checks/Program.cs#L44)).

| Assembly | Accepted today | Holds | Tested by |
| --- | --- | --- | --- |
| RaC.Sdk | yes | Identity, relations, scopes, policy, latency planning | Asserts of RaC.Checks, on the examples |
| RaC.Graph | yes, no reference at all | `TraceGraph`, `Snapshot`, impact | `GraphChecks` |
| RaC.Frontend | yes | Static reader, manifests, basis, edits, `rac lsp` server | RaC.Frontend.Tests |
| RaC.Compiler | no, references RaC.Sdk | `NativeCompiler`, `TraceBuilder` | Each RaC.Checks run |
| RaC.Modeling | no | `ModelBuilder`, `SpecLoader` | RaC.Scaffold.Tests |
| RaC.Scaffold.Files | yes | `FilePlan`, `FileWriter`, `ScaffoldRecords`. Its project file already says "RaC specifies this project, so it must not reference RaC" | RaC.Scaffold.Tests |
| RaC.Scaffold | yes | Packs, profiles, `PackVerifier`, escaping | RaC.Scaffold.Tests |
| RaC.Templates.CSharp, PHP, PowerShell, Python, Rust, TypeScript | yes | One transformer and one pack each | RaC.Scaffold.Tests |
| RaC.Toolchain | yes | Settings, mounts, runner, registries, machine, fingerprint | RaC.Toolchain.Tests |
| rac (RaC.Cli) | no | Commands. Every type is internal, and the queries are top-level statements | Nothing in .NET |
| RaC.Checks (tests) | not a library | The runner loop, test import, mutation, coverage, trace file | Itself |

### 2.2 Witnesses

| Where | Count | Linked to a criterion today |
| --- | --- | --- |
| [tests/RaC.Frontend.Tests](tests/RaC.Frontend.Tests) | 25 test methods | no |
| [tests/RaC.Scaffold.Tests](tests/RaC.Scaffold.Tests) | 134 test methods | no |
| [tests/RaC.Toolchain.Tests](tests/RaC.Toolchain.Tests) | 69 test methods | no |
| [tests/Saga.Tests](tests/Saga.Tests/OrderSagaRetryTests.cs) | 3 | yes, the only ones |
| [RaC.Checks/Program.cs](tests/RaC.Checks/Program.cs) | Lines 28 to 131: structural checks on each specification. Lines 135 to 191: asserts on the SDK, with Saga's types | no ID |
| [GraphChecks.cs](tests/RaC.Checks/GraphChecks.cs) | 15 asserts on the merged trace, 3 on a sample graph | no ID |
| [tools/vscode-rac](tools/vscode-rac) | diagram.test.js (8), layout.test.js (4), trace.test.js (6), host-test.js in VS Code | no |
| Scripts in CI | Test-Example, Test-Registry, Test-GoldenWorkspace ([containers.yml](.github/workflows/containers.yml)) | no result file |
| Scripts run by hand | Test-Breakage, Test-LocalNuGetFeed, Test-RacServer, Compare-Formatting | no result file |

### 2.3 Switches

Every switch found is operational: it chooses a behaviour and does not guard a feature in flight. No release toggle exists in RaC today.

| Switch | Where it is read today | Readable by `Toggle<TContext>.Read` |
| --- | --- | --- |
| `--rebuild-on-change` | The property `LanguageServer.RebuildOnChange` | yes |
| `--require-complete` | `args.Contains(...)` at [Program.cs:196](tests/RaC.Checks/Program.cs#L196) | no, top-level statement |
| verification of the sources | The parameter `verify` of `ManifestWorkspace.Load` and `StaticTrace.ReadAsync` | no, a parameter |
| `--diff` | A local at [ScaffoldCommands.cs:62](src/RaC.Cli/ScaffoldCommands.cs#L62) | no |
| `--no-install` | The parameter `install` of `ToolchainRunner.RunAsync` | no |

### 2.4 What the plan of 2026-12-18 no longer matches

- tests/RaC.Frontend.Tests exists. It was listed as a new project.
- `rac lsp` and the evidence basis are implemented and nothing guards them, so `LiveServerSwitch` and `BasisSwitch` had nothing to guard.
- There are six template packs. PowerShell was missing.
- RaC.Cli has no `InternalsVisibleTo`. Only RaC.Toolchain has one, for its tests.
- The test counts were 111 and 49. They are 134 and 69 test methods.
- A new entry point `RacTool` was the subject. An existing type can be (§5).

## 3. Decisions

The decisions of 2026-12-18 stand. Starting from what exists changes when each one is needed, not what it says.

1. **One specification, `RAC`, whose product is made of components.** IDs look like `RAC:REQ-012`. The first step needs no component: it describes RaC.Graph, which today's rules accept. `Specification.Components` arrives in step 3, when the description reaches a second assembly.
2. **Coverage and mutation come from RaC's own engine.** First the engine that exists, SagaMutations and CoverageProbes, is described as it is (REQ-032, REQ-033). Making it work on RaC itself is new capability, so it is part C.
3. **The scope is all of RaC.** The parts without C# are `Design` records that satisfy requirements, as `ART_ORDER_DATA_MODEL` does in Saga, because a feature needs an operation ([Program.cs:40](tests/RaC.Checks/Program.cs#L40)).
4. **Toggles are both release and operational.** The five switches of §2.3 are operational. The first release toggle will guard the first feature in flight, which is the shared evidence engine of part C.

Two more are taken with this plan:

- **Decision 5. Tests name their criterion** with `[Id(typeof(AC_...))]`, as Saga.Tests does, so the test projects reference RaC.Rac. The link is a symbol in both directions.
- **Decision 6. The subject is `TraceGraph`**, an existing type that every component meets. No type is created to be the subject.

## 4. Where today's RaC stops

Each gap is a fact found while placing §6 on today's code. The step is the first one that needs the change.

| Gap | Fact | Change | Step |
| --- | --- | --- | --- |
| G1 Sites in RaC's sources | `RecordSemanticInputs` runs for products, `.Rac` and test projects only ([Directory.Build.targets:17](Directory.Build.targets#L17)). Without `rac.inputs`, a RaC project is a metadata reference: its operations get IDs and edges, and no site | A property `RacRecordInputs` for `src/RaC.*`, separate from `IsRacProduct` | 2 |
| G2 Several assemblies | The runner wants each operation in the subject's assembly ([Program.cs:51](tests/RaC.Checks/Program.cs#L51)) and refuses a product that references RaC.Sdk ([Program.cs:44](tests/RaC.Checks/Program.cs#L44)). RaC.Compiler, RaC.Modeling and rac do. Neither reader checks the assembly of a bound method ([NativeCompiler.cs:73](src/RaC.Compiler/NativeCompiler.cs#L73), [StaticReader.cs:265](src/RaC.Frontend/StaticReader.cs#L265)) | `Specification.Components`, component nodes, and the two runner rules (§7, step 3) | 3 |
| G3 Constructors | `Operation.Bind` accepts a method call only ([Specification.cs:94](src/RaC.Sdk/Specification.cs#L94)). `new NativeCompiler(specs)` does all its work in its constructor, and `new FilePlan(files)` refuses unsafe paths in its own | Accept `NewExpression` and `ObjectCreationExpressionSyntax`. Default ID `OP-NEW-<TYPE>` | 3 |
| G4 Code outside a library | The runner loop and the queries `summary`, `links` and `impact` are top-level statements ([RaC.Checks/Program.cs](tests/RaC.Checks/Program.cs), [RaC.Cli/Program.cs:10](src/RaC.Cli/Program.cs#L10)). SagaTestRun, SagaMutations, CoverageProbes, TraceReport and GraphChecks are internal classes of a test executable | Move them: `src/RaC.Runner`, and `QueryCommands` next to the three command classes of RaC.Cli. `InternalsVisibleTo` RaC.Rac in RaC.Cli | 4 |
| G5 A criterion witnessed by tests | A criterion class is an `IAcceptanceCheck`, an `ILatencyBinding` or a `PlannedCheckInfo` ([Program.cs:96](tests/RaC.Checks/Program.cs#L96)). A criterion needs one class, for its feature and its requirements ([NativeCompiler.cs:90](src/RaC.Compiler/NativeCompiler.cs#L90)), and only one ([ModelBuilder.cs:60](src/RaC.Modeling/ModelBuilder.cs#L60)). So a criterion that only MSTest tests witness can only be pending | SDK: `TestCriterion<F>`. It passes in a scope when every test that names it passed there, and is pending when no test names it | 5 |
| G6 Tests of other projects | SagaTestRun registers and imports one class ([SagaTestRun.cs:13](tests/RaC.Checks/SagaTestRun.cs#L13)). The static reader registers every `[Id]` method of every project ([StaticReader.cs:424](src/RaC.Frontend/StaticReader.cs#L424)). The first tagged RaC test makes the two graphs differ, and no trace is written. The import also expects one result per method ([SagaTestRun.cs:41](tests/RaC.Checks/SagaTestRun.cs#L41)), and many RaC tests have `DataRow`s | `TestImport`: every test assembly that the host gives, one result per method from all its rows, and the scope that the test class names | 5 |
| G7 A test project that must not load RaC | `ReadsTheExamplesWithoutLoadingThem` asserts that RaC.Sdk is not loaded ([StaticReaderTests.cs:93](tests/RaC.Frontend.Tests/StaticReaderTests.cs#L93)), and the project avoids the reference on purpose. MSTest loads the attributes of a test method, so `[Id(typeof(AC_...))]` loads RaC.Sdk and RaC.Rac | The test compares the loaded assemblies before and after the read, for the examples it reads. A test that starts `rac graph` and reads "Loaded .Rac assemblies: 0" ([EditorCommands.cs:57](src/RaC.Cli/EditorCommands.cs#L57)) is the witness for the whole process (step 7) | 5 |
| G8 Criteria on the trace | 15 asserts of GraphChecks need the merged snapshot. `Verify(scope)` receives a scope only | `ITraceCheck`: a criterion that the runner calls with the snapshot before it is written | 6 |
| G9 Records | Nothing checks `Record.Path`. Saga's two records point to `docs/...`, and there is no `docs` folder | A runner check: the file exists. Write Saga's two files or remove the records | 6 |
| G10 Toggles | `Toggle.Expires` is abstract ([Model.cs:66](src/RaC.Sdk/Model.cs#L66)), and a switch that stays has no date. `Read` needs a member of a type, and four switches of §2.3 are parameters or locals | SDK: `OperationalToggle<TContext>`. Option records in RaC: `RunOptions` comes with the move of step 4, the three others here | 8 |
| G11 Witnesses outside .NET | The extension's tests and the scripts write no result that the runner reads | Import of JUnit and NUnit XML, by the criterion ID in the test's title | 9 |
| G12 `rac model` and `rac scaffold` | `ModelBuilder.Product` reads the subject's assembly ([ModelBuilder.cs:40](src/RaC.Modeling/ModelBuilder.cs#L40)) | Both refuse a specification with several components, and say why | 3 |

## 5. The project `src/RaC.Rac`

The name ends with `.Rac`, so the build already records its inputs and copies its references to its output ([Directory.Build.props:15](Directory.Build.props#L15)). It references RaC.Sdk and, step by step, each component it describes. No component references it. The test projects and RaC.Checks do.

```text
src/RaC.Rac/
  RaC.Rac.csproj
  RaC.Specification.cs   RacSpecification: Subject, Components (step 3), Scopes (step 8), Operations by component
  RaC.Risks.cs           RISK_*, ART_* records, PRE_* preconditions
  RaC.Toggles.cs         step 8
  Model.cs  Graph.cs  Reading.cs  Editing.cs  Checks.cs  Queries.cs  Scaffold.cs  Toolchain.cs  Delivery.cs
                         one file per area of §6: its requirements, features, AC_ records and criteria
  Fixtures/              internal namespace RaC.Rac.Fixtures
```

Both readers register only the exported types of the specification's namespace, so the fixtures never become RAC concepts. Inside the namespace `RaC.Rac`, the name `Toolchain` means the namespace `RaC.Toolchain`, not its record of the same name: write `using ToolchainSettings = RaC.Toolchain.Toolchain;`.

This is step 1. It compiles against today's SDK, and the two asserts come from [GraphChecks.cs:40](tests/RaC.Checks/GraphChecks.cs#L40):

```csharp
namespace RaC.Rac;

[Spec("0.1.0", Style.Industrial, Assurance.High)]
public sealed class RacSpecification : Specification            // RacId.Format gives RAC
{
    public override Type Subject => typeof(TraceGraph);
    public override IReadOnlyList<Operation> Operations =>
    [
        Operation.Bind((TraceGraph graph, Node node) => graph.Add(node)).For<FEAT_TRACE_GRAPH>(),
        Operation.Bind((TraceGraph graph, string from, string relation, string to) => graph.Link(from, relation, to)).For<FEAT_TRACE_GRAPH>(),
        Operation.Bind((TraceGraph graph) => graph.Validate()).Named("VALIDATE-GRAPH").For<FEAT_TRACE_GRAPH>(),
        Operation.Bind((string path) => Snapshot.Read(path)).Named("READ-SNAPSHOT").For<FEAT_TRACE_GRAPH>(),
        Operation.Bind((TraceGraph graph, string id) => graph.Impact(id)).For<FEAT_IMPACT>(),
        Operation.Bind((TraceGraph graph, string id) => graph.Related(id)).For<FEAT_IMPACT>()
    ];
}

public sealed class REQ_008_Refuse_An_Invalid_Graph : FunctionalRequirement
{
    public override string Statement =>
        "If a graph holds two concepts with one ID, an edge to an unknown concept or a cycle of dependencies, then the tool shall refuse it.";
    public override Intent Intent => new(Why: "A trace that is not a graph of the declarations would give links and impacts that do not exist.");
    public override ImmutableArray<Source> Sources => [new(Origin.Decision, "src/RaC.Graph/TraceGraph.cs", "Add, Link, Validate")];
}

[Id(typeof(AC_GRAPH_003_Refuse_A_Dependency_Cycle))]
public sealed class RefuseACycle : Contract<FEAT_TRACE_GRAPH>, IVerifies<REQ_008_Refuse_An_Invalid_Graph>
{
    public override void Verify(ExecutionScope scope)
    {
        var graph = new TraceGraph();
        graph.Add(new("a", "feature", "First"));
        graph.Add(new("b", "feature", "Second"));
        graph.Link("a", "requires", "b");
        graph.Link("b", "requires", "a");
        Expect(Refuses.With<InvalidDataException>(graph.Validate));   // Refuses is a helper of RaC.Rac.Fixtures
    }
}
```

From step 5, a test that exists gains one attribute and nothing else:

```csharp
[TestMethod, Id(typeof(AC_FILES_001_Keep_A_File_That_RaC_Did_Not_Write))]
public void AFileThatRacDidNotWriteIsNotReplaced()
```

## 6. Catalogue: what RaC already promises

Each requirement is a class `REQ_NNN_Descriptive_Name`. Each criterion is a record `AC_<AREA>_NNN_...`. The column "Witness today" names what already runs. "None" is a finding: step 7 writes the test. A test name alone is a method of the test projects of §2.2.

**Model: identity, scopes and policy.** RaC.Sdk. Features FEAT_IDENTITY, FEAT_SCOPES, FEAT_POLICY, FEAT_LATENCY_PLAN. Operations: `RacId.Format`, `Operation.Named`, `Applicability.AppliesTo`, `FeatureContext.Validate` (VALIDATE-CONTEXT), `FeatureContext.Enabled`, `FeatureContext.Matches`, `RequirementPolicy.Validate` (VALIDATE-REQUIREMENT), `RequiredEvidence`, `RequiredReview`, `VerificationStrategy.IsMetBy`, `LatencyPlanner.Plan`.

| REQ | Statement | Promise made in | Witness today |
| --- | --- | --- | --- |
| 001 | A concept's ID shall come from its declaration, and its numbered prefix shall survive a change of the descriptive suffix | README, "Identity and bindings" | [Program.cs:135](tests/RaC.Checks/Program.cs#L135) to 139. `RenamesAndReportsWhatHappensToTheId` |
| 002 | If two declarations of a specification give one ID, then the tool shall report it and write no trace | README, same section. RAC300 "Duplicate RaC ID" | Positive only: every run registers every ID. No specification with a duplicate is read |
| 003 | A requirement shall apply exactly in the scopes that its applicability selects | `Applicability.AppliesTo` | Program.cs:145 to 150. `ReadsConstantApplicability` |
| 004 | If a scope enables a feature without one that it requires, or with one that it excludes, then the tool shall refuse the scope | `FeatureContext.Validate` | Positive only, on the examples' scopes |
| 005 | The tool shall refuse a requirement that breaks the rules of its style: a statement, a rationale, an owner, a source or a parent, an assurance that is never lowered | `RequirementPolicy.Validate` | Program.cs:66 on every example requirement, and one refusal at line 191 |
| 006 | A risk rule shall add verification obligations and never remove a declared one | [Verification.cs:67](src/RaC.Sdk/Verification.cs#L67) | Program.cs:173 to 190 |
| 007 | A latency requirement shall create one obligation in each scope where it applies, bound to a measure or not, and a run in another environment shall not count | [Measurements.cs:92](src/RaC.Sdk/Measurements.cs#L92). PLAN-CSharp §8, milestone 1 | Program.cs:152 to 171 |

**Graph.** RaC.Graph. Features FEAT_TRACE_GRAPH, FEAT_IMPACT. Operations: see §5.

| REQ | Statement | Promise made in | Witness today |
| --- | --- | --- | --- |
| 008 | If a graph holds two concepts with one ID, an edge to an unknown concept or a cycle of dependencies, then the tool shall refuse it | The three messages of [TraceGraph.cs](src/RaC.Graph/TraceGraph.cs) | [GraphChecks.cs:40](tests/RaC.Checks/GraphChecks.cs#L40) to 47 |
| 009 | When a concept changes, the tool shall list each affected concept once, with one shortest path, and shall not reach the other criteria of a feature through a requirement that the feature satisfies | README, "Query the graph" | GraphChecks.cs:20 to 25 and 28, on the examples' trace |
| 010 | If a trace has another schema, then the tool shall refuse it and ask for a new run | `Snapshot.Read` | None |

**Reading.** RaC.Frontend and RaC.Compiler. Features FEAT_STATIC_READ, FEAT_PARITY, FEAT_NAVIGATION, FEAT_BUILD_INPUTS, FEAT_STALENESS. Operations: `StaticReader.ReadAsync` (STATIC-READ), `StaticTrace.ReadAsync` (STATIC-TRACE), `Manifest.Read`, `Manifest.Discover`, `Manifest.ForSpecifications`, `ManifestWorkspace.Load`, `SymbolKeys.Key`, `new NativeCompiler(...)` (G3), `TraceBuilder.Differences`, `TraceBuilder.Merge`, `EvidenceBasis.Of`, `EvidenceBasis.Record`.

| REQ | Statement | Promise made in | Witness today |
| --- | --- | --- | --- |
| 011 | The tool shall read the structure of a specification from its sources without loading or running it | README, "Query the graph" | `ReadsTheExamplesWithoutLoadingThem`. `rac graph` prints the number of loaded `.Rac` assemblies, and nothing reads it |
| 012 | If only running a declaration could read it, then the tool shall report RAC307 at its position and draw no edge for it | README, same section | `ReportsApplicabilityThatOnlyRunningCouldRead` |
| 013 | If reflection and the sources read a specification differently, then the tool shall write no trace | README, same section. `TraceBuilder.Merge` | Positive only: every run compares them |
| 014 | Where verification of the sources is on, the tool shall refuse a source that changed since the build | "Changed since compilation" in [ManifestWorkspace.cs](src/RaC.Frontend/ManifestWorkspace.cs) | None |
| 015 | Each declaration of a concept and each reference to it in a source of the repository shall have one site. A generated or external file shall have none. A position shall name one concept at most | README, "Query the graph" | GraphChecks.cs:8 and 37. trace.test.js, "semantic index" |
| 016 | A test's call to an operation shall be a `calls` edge, and a product's use of another product's type a `usesType` edge. A feature binding shall not be a call | [TraceBuilder.cs:13](src/RaC.Compiler/TraceBuilder.cs#L13) | GraphChecks.cs:14 and 26 to 33 |
| 017 | A requirement without criterion and a record shall stay in the graph | The messages at GraphChecks.cs:34 to 36 | The same lines |
| 018 | Each product, specification and test project shall record what its compiler read | [Directory.Build.targets:16](Directory.Build.targets#L16) | Every static read. `MountedSourcesDoNotMixHostAndContainerManifests` |
| 019 | A test result shall be marked stale only when a declaration that it rests on changed. Formatting and comments shall change nothing | [EvidenceBasis.cs](src/RaC.Frontend/EvidenceBasis.cs). README, "Follow a feature in VS Code" | `DigestsIgnoreTrivia`, `EvidenceRestsOnTheDigestsOfWhatItChecksAndCalls`. host-test.js, "stale test boxes" |

**Live server and edits.** RaC.Frontend. Features FEAT_LIVE_GRAPH, FEAT_EDITS, FEAT_REBUILD. Operations: `LanguageServer.RunAsync`, `ConceptEdits.ApplyAsync`, `ConceptEdits.IdsAfterRename`, `EditRules.Of`, `ManifestChanges.Projects`, `ManifestChanges.Shape`, `ScaffoldRecords.Specifications`, `SpecificationTests.Find`.

| REQ | Statement | Promise made in | Witness today |
| --- | --- | --- | --- |
| 020 | The server shall serve the graph of the text in the editor, saved or not | README, "Query the graph" | `FollowsUnsavedText`. host-test.js, "typed relation in the live graph" |
| 021 | A relation added or removed in the diagram shall become one edit of a base list. Adding then removing it shall give back the same bytes | README, "Follow a feature in VS Code" | `AddingThenRemovingGivesBackTheBytes`, `RemovesAnEntryWhateverItsSpelling`, `AddsToThePartialDeclarationThatHasABaseList`, `MovesARelationInPlace`, `EditsTheEditorsTextAndUndoesExactly` |
| 022 | If the rules do not allow an edit, then the server shall refuse it and say why | `EditRules` | `RefusesWhatTheRulesDoNotAllow` |
| 023 | A created concept shall get its real ID, and a rename shall report what happens to the ID | [ConceptEdits.cs](src/RaC.Frontend/Edits/ConceptEdits.cs) | `CreatesAConceptWithItsRealId`, `RenamesAndReportsWhatHappensToTheId`, `RenamesTheFileNamedAfterTheType` |
| 024 | Where rebuilding on change is on, the server shall build again the projects of a file that changed on disk, and read what the build added | README, "Query the graph" | `BuildsAgainTheProjectOfAChangeOnDiskAndReadsWhatTheBuildAdded`, ManifestChangesTests (6) |
| 025 | The server shall build and read only the specifications that the workspaces name, with their test projects | README, same section | `BuildsAndReadsOnlyTheNamedSpecifications`, `FindsEachProjectOnceWithTheWorkspacesThatNameIt`, SpecificationTestsTests (3) |

**Checks and evidence.** RaC.Checks today, RaC.Runner from step 4. Features FEAT_CHECKS, FEAT_TEST_RESULTS, FEAT_SCORES, FEAT_TRACE_FILE, FEAT_PRODUCT_BOUNDARY. Operations: `NativeCompiler.Observe`, `NativeCompiler.RegisterTest`, then the methods that step 4 moves.

| REQ | Statement | Promise made in | Witness today |
| --- | --- | --- | --- |
| 026 | If a criterion fails, then the run shall record its reason and exit with 1 | README, "Follow a feature in VS Code" | None: no run has a failing criterion |
| 027 | A criterion without a native pass path shall be pending, with the capability that it misses, and never passed | [FeatureContext.cs:62](src/RaC.Sdk/FeatureContext.cs#L62). README, "What the checks establish" | GraphChecks.cs:23. `APlannedCheckSaysWhatItNeeds` |
| 028 | Where completeness is required, a pending obligation shall fail the run | README, `--require-complete` | None |
| 029 | A criterion shall run in every scope where its feature is on and its guards match, and in no other | README, "What the checks establish" (Saga) | Every run prints the count and asserts nothing. `AToggleGuardsItsCriteria` on the model |
| 030 | If a criterion is an orphan or verifies what its feature does not satisfy, or a feature has no operation or lacks a criterion for a requirement that it satisfies, then the run shall stop | The messages at Program.cs:40, 84, 85 and 131 | Positive only |
| 031 | Each linked test shall get the result of a run of this build. A missing or extra result shall stop the import | README, "Build and run" | GraphChecks.cs:18. trace.test.js: three Saga tests, passed |
| 032 | Generated cases shall be reproducible: a fixed seed, and the number of the first failing case | README, "Fuzz, property, coverage and mutation scores" | trace.test.js: seed 1729, 256 of 256, 128 of 128 |
| 033 | Mutants and probed builds shall be compiled in memory, and product files shall never change. A build that does not compile, or that fails a passing test, shall stop the run | README, same section | trace.test.js: eight mutants accounted for, coverage totals. None for the stop |
| 034 | The trace shall be written whole or not at all, with the hash of each source. A query shall refuse a trace whose sources changed | [TraceReport.cs:53](tests/RaC.Checks/TraceReport.cs#L53). "Stale trace" at [RaC.Cli/Program.cs:37](src/RaC.Cli/Program.cs#L37) | trace.test.js, for the extension's own check. None for the CLI |
| 035 | A product shall reference neither RaC nor a specification | README, "Project references" | Every build and run, positive only. No product that does is built |

**Queries.** RaC.Cli. Feature FEAT_QUERY. Operations from step 4: `QueryCommands.Summary`, `Links`, `Impact`, and `ToolchainCommands.RunAsync`.

| REQ | Statement | Promise made in | Witness today |
| --- | --- | --- | --- |
| 036 | A query shall take a qualified ID, a unique name or a position in a file, and shall name one concept or say why it cannot | README, "Query the graph" | None in .NET. trace.test.js checks the extension's own lookup |
| 037 | `rac test` shall exit with 0, 1, 2 or 3 as the README says | README, "Build and check in a container" | `AFailedCheckContinuesAndAFailedPreparationStops` gives what separates 1 from 3. None for the codes |

**Scaffold.** RaC.Scaffold.Files, RaC.Scaffold, RaC.Modeling and the six packs. Features FEAT_FILE_SAFETY, FEAT_FILE_PLAN, FEAT_MODEL, FEAT_TRANSFORM, FEAT_PACKS, FEAT_GENERATED_TEXT. Operations: `FileWriter.Preview`, `FileWriter.Apply`, `new FilePlan(...)` (G3), `ModelBuilder.Model`, `Criteria`, `Product`, `SpecLoader.Load`, `CSharpTransformer.Read`, each `<Language>Transformer.Project` (PROJECT-RUST and so on), `Scaffolder.Plan`, `PackVerifier.Verify`, `PackVerifier.Digest`, each `<Language>Language.Literal` and `Identifier`.

| REQ | Statement | Promise made in | Witness today |
| --- | --- | --- | --- |
| 038 | The tool shall never replace a file that it did not write or that was edited since. With a conflict, it shall list every conflict and write nothing | README, "Scaffold a workspace in another language" | `AFileThatRacDidNotWriteIsNotReplaced`, `AnEditedGeneratedFileBlocksEveryWrite`, `ARetiredCriterionIsTheUsersDecision`, `AFolderAndAFileInTheWayAreConflicts`, `LineEndingsFromGitAreNotAnEdit` |
| 039 | Where preview is on, the tool shall write nothing | README, `--diff` | `PreviewWritesNothing` |
| 040 | The tool shall write one failing test per criterion, and a later run shall add only the tests of new criteria | README, same section | `ANewCriterionLeavesWrittenTestsAlone`, `ASecondRunWritesNothing`, `EachCriterionHasItsTest` |
| 041 | If a planned path leaves the workspace or collides with another, then the tool shall refuse the plan and list every problem | [FilePlan.cs](src/RaC.Scaffold.Files/FilePlan.cs) | FilePlanTests (4) |
| 042 | A workspace shall record its component, its target and the specification project that it comes from. A record of another component, or a broken one, shall be reported | README, `.rac-scaffold.json` | `AWorkspaceHasOneComponentAndOneTarget`, `ABrokenRecordIsReported`, ScaffoldRecordsTests (3) |
| 043 | The tool shall read a C# product as a model that belongs to no language, and shall name what the model cannot express | README, `rac model` | ModelTests (6), `AProductIsReadAsAModel`, `WhatTheModelCannotExpressIsNamed` |
| 044 | The C# transformer shall write a model as C# that reads back as the same model, and against which the specification compiles | README, "works in both directions" | `AProjectedProductGivesTheSameModel`, `TheSpecificationCompilesAgainstAProjectedProduct`, `EveryShapeSurvivesTheRoundTrip`, `TheLibraryFixtureSurvivesTheRoundTrip` |
| 045 | Each transformer shall write the structure of a product in its language, or refuse the product and say why | README, "Each refuses a product that it cannot write" | `EveryPackWritesEveryExample`, `WhatRustCannotExpressIsNamed`, `WhatTypeScriptCannotExpressIsNamed`, `WhatPythonCannotExpressIsNamed`, `AnInterfaceHasNoStaticFunction`, `AClassCannotExtendATypeThatIsNotAProductsOrAnError` |
| 046 | A pack's output shall equal its golden files byte for byte, and its digest shall match | README, "Build and check in a container" | `OutputMatchesTheGoldenFiles`, `AChangedByteIsFound`, `AnExtraOrAMissingFileIsFound`, `AProfileWithoutGoldenFilesIsFound` |
| 047 | Text of a specification shall reach a generated file only through the escaping of the file's language, and text that is not an identifier shall be refused as one | [Code.cs:6](src/RaC.Scaffold/Rendering/Code.cs#L6) | LanguageTests (33) |
| 048 | Generated files shall owe RaC nothing: the template packs are under MIT-0 | README, "License" | None. Verification by inspection, and no inspection is recorded |

**Toolchain.** RaC.Toolchain. Features FEAT_CONTAINER_RUN, FEAT_SETTINGS, FEAT_MACHINE, FEAT_REGISTRIES, FEAT_KEPT_BUILD. Operations: `WorkspaceMounts.Create`, `ToolchainRunner.RunAsync`, `InstallAsync`, `Toolchain.Resolve`, `EngineSettings.Resolve`, `ContainerFile.Parse`, `ToolchainFile.Parse`, `Machine.Compare`, `CreateCommand`, `ApplyCommands`, `PackageRegistry.CopyTo`, `PackageRegistry.Add`, `HostLinks.RestoreAsync`, `BuildFingerprint.Compute`.

| REQ | Statement | Promise made in | Witness today |
| --- | --- | --- | --- |
| 049 | A container shall see the workspace read-only and without `.git`, and shall write only to `.rac` and to the paths given | README, "Build and check in a container" | `SourcesAreReadOnlyAndOnlyTheOutputFolderIsWritable`, `ACommandCanBeAllowedToChangeChosenPaths`, `AFolderThatTheBuildWritesToIsReplacedByAnEmptyOne` |
| 050 | Each run shall use a new container and remove it at the end, also when the run is stopped or the engine fails | README, same section | `StoppingARunRemovesItsContainer`, `AnEngineThatFailsDuringTheRunLeavesNoContainer`, `AContainerWhoseServerEndedGoesAwayWithoutTheRunner` |
| 051 | Where installing is on, a run shall install the dependencies first, and a failed install shall stop it before the checks | README, same section | `TheDependenciesAreInstalledFirstWhenAsked`, `AFailedInstallStopsTheRunBeforeTheChecks` |
| 052 | A failed check shall let the next checks run. A failed preparation shall stop the run. The failed step shall be named | README, exit code 3 | `AFailedCheckContinuesAndAFailedPreparationStops`, `AFailedStepIsNamedAfterItsOutput` |
| 053 | Each setting shall come from the nearest layer, the command line first, and the local file shall change the shared one key by key | README, the table of files | `EngineOrderIsCommandLineThenEnvironmentThenNearestFile`, `ALocalFileChangesTheSharedOneKeyByKey`, `EachSettingComesFromTheNearestLayer` |
| 054 | The value of a forwarded variable shall never appear on a command line or in the output | [ToolchainRunner.cs:227](src/RaC.Toolchain/ToolchainRunner.cs#L227) | `ForwardedVariablesAreNamedButTheirValuesNeverShown` |
| 055 | The tool shall compare a machine with its settings, and shall show its commands and ask before it creates or changes one | README, `rac machine` | MachineTests (4) for the comparison and the commands. None for the question |
| 056 | A workspace shall get an exact copy of its language's registry before each run, and a product published again under the same version shall be seen | README, "Package registries" | `AWorkspaceGetsAnExactCopy`, `ARunGetsTheRegistryAndReadsItsPackagesAgain`, `ALinkMadeByAContainerIsNeverFollowed`. Test-Registry.ps1 in CI, not imported |
| 057 | A kept build shall be skipped when the fingerprint of what it reads is the same, and only then | README, "Query the graph" | `AKeptBuildWhoseFingerprintIsTheSameIsSkipped`, `AnotherFingerprintIsKeptOnceTheBuildSucceeds`, `AFailedBuildKeepsNoFingerprint`, BuildFingerprintTests (6) |

**Delivery: the parts without C#.** No feature (decision 3). Each requirement is satisfied by a `Design` record that points to the file that keeps it, and its witness is outside .NET until step 9. The promises are in the README, where it describes each script, and in the extension's README.

| REQ | Statement | Record points to | Witness today |
| --- | --- | --- | --- |
| 058 | The golden workspaces and the examples shall build, pass their tests and pass the linters of their language in their containers | scripts/Test-GoldenWorkspace.ps1, scripts/Test-Example.ps1 | The two scripts, in containers.yml |
| 059 | Each breakage listed for an example shall be caught by the criteria named for it | scripts/Test-Breakage.ps1 | The script, run by hand |
| 060 | RaC's packages shall restore and run in a project that sees only the local feed | scripts/Test-LocalNuGetFeed.ps1 | The script, run by hand |
| 061 | The extension shall draw each relation with its name and direction, and each test with its results | tools/vscode-rac/README.md | diagram.test.js (8) |
| 062 | Box positions shall stay in a local file, by stable ID, outside the specification | meta/rac-layout.schema.json | layout.test.js (4). host-test.js, "position saved" |
| 063 | The extension shall send no graph content to a remote service, and shall bundle only packages whose license was reviewed | tools/vscode-rac/README.md, tools/vscode-rac/build.cjs | The license gate stops the build. No inspection is recorded for the first half |

**Risks.** Each is reduced by the requirements that declare `IAddresses<>` on it.

| Risk | Reduced by |
| --- | --- |
| RISK_001_False_Green | REQ-026, 027, 028, 033 |
| RISK_002_Running_Untrusted_Code | REQ-011, 049 |
| RISK_003_Overwriting_User_Work | REQ-038, 039, 041 |
| RISK_004_Stale_Evidence_Shown_Current | REQ-014, 019, 034 |
| RISK_005_Id_Drift | REQ-001, 002, 013 |
| RISK_006_Secret_In_Output | REQ-054 |

**Preconditions.** `PRE_BUILT_FIRST` (a `rac.inputs` exists: "Build first" in [StaticTrace.cs:15](src/RaC.Frontend/StaticTrace.cs#L15)). `PRE_TRUSTED_BUILD` (analyzers and generators run in the process: [ManifestWorkspace.cs](src/RaC.Frontend/ManifestWorkspace.cs)). `PRE_TRUSTED_SPECIFICATION` (constructors and metadata run: README, "Build and run").

**What the inventory already shows.** Of 63 promises, 13 have no witness for all or part of what they say. REQ-010, 014, 026, 028, 036 and 048 have none. REQ-011, 029, 033, 034, 037, 055 and 063 lack one for a part. Five more are checked only on valid input: REQ-002, 004, 013, 030 and 035. Two of the promises that guard against a false green, REQ-026 and REQ-028, are among those that nothing tests.

## 7. Steps

Each step ends green with `./scripts/Test-Solution.ps1 -Checks`, and `./scripts/Compare-Trace.ps1` shows the examples unchanged (§1, rule 7).

### Part A: describe RaC as it is

**1. One component, nothing changed in RaC.**

- Work: `src/RaC.Rac` as in §5, with the graph area: REQ-008 to 010, two features, six operations. Three native criteria from GraphChecks.cs:40 to 47. Two planned checks: REQ-009 (its asserts need the trace, G8) and REQ-010 (no test). RaC.Checks lists a fourth specification ([Program.cs:11](tests/RaC.Checks/Program.cs#L11) to 16), and [RaC.slnx](RaC.slnx) lists the project. `scripts/Compare-Trace.ps1`.
- Exit tests:
  - RaC.Checks prints `RAC: 3 requirements, 2 features, 5 criteria, 3 native checks passed`, and 8 pending obligations instead of 6.
  - Reflection and the sources agree on RAC, since the trace is written.
  - `rac links RAC:FEAT-IMPACT` lists `RAC:OP-IMPACT` and `RAC:REQ-009`.

**2. Sites in RaC's sources (G1).**

- Work: `RacRecordInputs` for `src/RaC.*`. Measure `rac graph`, the start of `rac lsp` and the write of the trace before and after, and record the times in the README.
- Exit tests:
  - `rac links src/RaC.Graph/TraceGraph.cs:102:30` gives `RAC:OP-IMPACT`.
  - In VS Code, Ctrl+click on `graph.Impact` in RaC.Specification.cs opens TraceGraph.cs, Find All References comes back, and the Shift hover on `Impact` in TraceGraph.cs draws the diagram.

**3. The other libraries (G2, G3, G12).**

- Work in RaC:
  - `Specification.Components`: `public virtual IReadOnlyList<Type> Components => [Subject];`, one existing public type per assembly, such as `RacId`, `StaticReader`, `FileWriter`.
  - With more than one component, each is a node `RAC:COMPONENT:<assembly>`, linked to `RAC:PRODUCT` by a new relation, `componentOf`. An operation is `declaredOn` its component. `usesType` edges are drawn between components. The static reader reads `Components` as a collection of `typeof(...)`, and reports RAC307 otherwise. A specification without `Components` gives today's graph exactly.
  - Runner rules: an operation's method belongs to a component. No product references a `.Rac` assembly, and only assemblies named `RaC.*` may reference RaC.Sdk. The build's `CheckProductDependencies` does not change.
  - `Operation.Bind` accepts a constructor.
  - `rac scaffold` and `rac model` refuse a specification with several components.
- Work in RaC.Rac: the areas Model, Reading, Live server and edits, Scaffold and Toolchain of §6. The asserts of Program.cs:135 to 191 become native criteria on fixtures of `RaC.Rac.Fixtures`, and those lines are deleted. Every other criterion is a planned check that says "its tests are not linked yet".
- Exit tests:
  - The trace holds every requirement of those areas, and one node per component.
  - `rac links RAC:FEAT-FILE-SAFETY` lists `RAC:OP-APPLY` and `RAC:REQ-038`, and `rac impact RAC:OP-APPLY` reaches the feature and its criteria.
  - New tests of RaC.Frontend.Tests read a fixture with two components, with a bound constructor, and with a `Components` that is not `typeof(...)`, which gives RAC307.
  - The products of the three examples are still held to the old rule.

**4. Code moved into libraries (G4).**

- Work, with no change of behaviour:

  | New place | Comes from |
  | --- | --- |
  | `RaC.Runner.CheckRunner.Run(specs, options)` | RaC.Checks/Program.cs, lines 20 to 133 |
  | `RaC.Runner.TestImport` | SagaTestRun |
  | `RaC.Runner.TraceReport`, `GraphChecks`, `SagaMutations`, `CoverageProbes` | The same files of RaC.Checks |
  | `QueryCommands.Summary`, `Links`, `Impact` in RaC.Cli | RaC.Cli/Program.cs, lines 10 to 76 |

  The loop no longer sees `args`, so the move creates `RunOptions`, with `RequireComplete`. RaC.Checks becomes a host: the specifications and the test assemblies of this repository, and nothing else.
- Work in RaC.Rac: the areas Checks and Queries.
- Exit tests:
  - The two traces are the same as after step 3, apart from the new RAC concepts.
  - The summary lines and the exit codes of RaC.Checks and of `rac summary` are the same.

**5. The tests that exist become witnesses (G5, G6, G7).**

- Work in RaC: `TestCriterion<F>` in the SDK, in the runner and in `ModelBuilder`'s kinds. `TestImport` for every test assembly that the host gives. A `[Scope("name")]` attribute for a test class, which Saga.Tests uses in place of the lookup at [SagaTestRun.cs:45](tests/RaC.Checks/SagaTestRun.cs#L45). The change to `ReadsTheExamplesWithoutLoadingThem`.
- Work in the tests: a reference to RaC.Rac, and `[Id(typeof(AC_...))]` on the tests that §6 names. The other tests stay as they are.
- Exit tests:
  - Each row of §6 whose witness is a test passes through `TestCriterion`, in the trace of both frameworks.
  - `rac impact RAC:REQ-038` lists the five methods of FileWriterTests.
  - Ctrl+click on the `AC_...` type of an `[Id]` opens RaC.Rac, and Find All References on the record comes back to the test.
  - A tagged test that is broken on purpose makes RaC.Checks exit with 1. This is checked by hand here, and step 7 makes it a test.

**6. The asserts on the trace, and the records (G8, G9).**

- Work: `ITraceCheck`. The 15 asserts of GraphChecks become criteria of REQ-009, 015, 016, 017, 027 and 031. The check that a record's file exists. The `Design` records and the requirements of the Delivery area. Saga's two files.
- Exit tests:
  - GraphChecks holds no assert about a named example.
  - Every record of the four specifications points to a file that exists.
  - The pending obligations of RAC are exactly the witnesses that §6 marks as missing, plus the Delivery area.

### Part B: close what the description showed

**7. The missing witnesses.**

- Work: the tests that §6 marks as missing, each tagged when it is written.
  - `tests/RaC.Runner.Tests`, under VSTest and not under the runner. Fixture specifications over a small product, `tests/Fixtures/Fixture.CSharp`, each with one defect: a criterion that fails (REQ-026), a pending one with completeness required (REQ-028), a criterion that runs in a scope where its guard is off (REQ-029), an orphan (REQ-030), a duplicate ID (REQ-002), a scope that breaks a `requires` (REQ-004), a product that references RaC.Sdk (REQ-035), an assembly that differs from its sources (REQ-013), a mutant build that does not compile (REQ-033), a tagged test that fails (REQ-031), a record without its file (G9).
  - RaC.Frontend.Tests: a source changed after the build (REQ-014).
  - A test of RaC.Graph: another schema (REQ-010), and impact on a graph built by hand (REQ-009).
  - `tests/RaC.Cli.Tests`, which starts `rac`: the loaded assemblies of `rac graph` (REQ-011), a stale trace (REQ-034), the three forms of a query (REQ-036), the exit codes of `rac test` on a fake engine (REQ-037), and the question of `rac machine` (REQ-055).
- Exit test: no planned check of RAC says that a test is missing. Those left name a capability of step 9 or of part C.

The runner checks RaC, so a broken runner could pass itself. RaC.Runner.Tests is the answer: it runs outside the runner, on defects that are injected (PLAN-CSharp §12.2).

**8. Toggles (G10).** After step 7, because two toggles guard requirements whose witnesses step 7 writes.

- Work: `OperationalToggle<TContext>`, which seals `Expires` to `DateOnly.MaxValue`. The existing `Toggle<TContext>` stays the release toggle, so `RetrySwitch` does not change. A runner check: a release toggle whose date has passed fails the run. Three option records replace two parameters and one local, and the CLI builds them:

  | Toggle | Reads | Default | Guards |
  | --- | --- | --- | --- |
  | `RebuildOnChangeSwitch` | `LanguageServer.RebuildOnChange`, which exists | off | REQ-024 |
  | `RequireCompleteSwitch` | `RunOptions.RequireComplete`, from step 4 | off | REQ-028 |
  | `VerifySourcesSwitch` | `ReadOptions.Verify` (RaC.Frontend), new | on | REQ-014 |
  | `ScaffoldPreviewSwitch` | `ScaffoldOptions.Preview` (RaC.Scaffold), new | off | REQ-039 |
  | `InstallSwitch` | `RunRequest.Install` (RaC.Toolchain), new | on | REQ-051 |

  Two scopes: every toggle at its default, then every toggle flipped. Add a scope only when two toggles interact.
- Exit tests:
  - Each toggle has a witness in each state, and each witness checks `Toggle.Matches(context, scope)`, as `OrderFixture` does.
  - A release toggle dated yesterday fails a fixture run of RaC.Runner.Tests.

**9. Witnesses outside .NET (G11).**

- Work:
  - The extension's tests name their criterion in their title, as in `test('RAC:AC-DIAGRAM-001 ...')`, and `node --test --test-reporter=junit` writes `.rac/test-results/vscode-rac.junit.xml`.
  - `TestImport` reads JUnit XML. A test node is `RAC:TEST:vscode-rac:<file>:<title>`, linked by `checks` to the criterion. An unknown ID fails the run.
  - Test-Example, Test-GoldenWorkspace, Test-Registry, Test-Breakage and Test-LocalNuGetFeed write a result file per criterion, which is imported when it is there. A run without containers keeps those criteria pending, with the reason "no container run in this build".
  - `ART_PACK_LICENSES`, an `Inspection` record, with a review file for REQ-048 and REQ-063.
- Exit test: REQ-061 and REQ-062 pass from imported results. After a run of containers.yml, REQ-058 does too.

### Part C: new capability

These two steps add what RaC does not do today. Each begins by adding its requirements to RaC.Rac as `Lifecycle.Proposed`, with planned checks.

**10. Coverage and mutation of RaC itself (decision 2).**

- Work: `src/RaC.Evidence`, which generalizes SagaMutations and CoverageProbes.
  1. Scope: the statements that each bound operation reaches inside its component, by the calls that Roslyn resolves in the compilation of [ManifestWorkspace](src/RaC.Frontend/ManifestWorkspace.cs).
  2. Build: each component in scope is compiled again from its `rac.inputs`, with the probes and with every mutant behind `RaCEvidence.Active == id`. The output goes to a copy of each linked test project's output, under `.rac/evidence/<framework>/`. Product files are never written.
  3. Baseline: VSTest runs on the copy with no mutant active. A small in-process data collector saves the probes at each test's start and end, which gives coverage per test. A test that passed and now fails stops the run.
  4. Mutants: only the tests that reach a mutant's site run for it. A failed test kills it. A timeout kills it too and is reported apart. Each mutant is named `operator @ file:line:column`.
  5. SDK: `Method.Coverage`, appended so that the numbers of the enum do not change. `CoverageRequirement` and `MutationRequirement`, modelled on `LatencyRequirement`. `CoverageMeasure<F, R>` and `MutationMeasure<F, R>`, which the runner fills as it will fill `LatencyMeasure`.
  6. `tests/RaC.Rac.Tests`: one `DynamicData` row per native criterion and scope, so that native criteria also run under VSTest and are measured.
  7. `SharedEvidenceEngineSwitch`, the first release toggle, guards Saga's move to the engine. Its date is set when the step starts. Saga's eight mutants stay as a fixture: an operator must produce each one, or the specification declares it as seeded.
- Exit tests:
  - Saga's coverage and kills on the engine equal those of SagaMutations and CoverageProbes on both frameworks. Then the two files and the toggle are deleted.
  - The thresholds of the two new requirements are the first measured values, rounded down. They are only raised afterwards.
  - A mutant that turns a failure of the runner into a pass is killed.
- Cost: opt-in, `./scripts/Test-Solution.ps1 -Checks -Evidence`. Coverage on each push, mutation each night.

**11. A first, local gate.**

- Work: `RaC.Runner.Evaluator` computes a `RequirementEvaluation` ([Verification.cs:62](src/RaC.Sdk/Verification.cs#L62)) for each requirement and scope.
  - Required methods: `RequirementPolicy.RequiredEvidence`.
  - Observed methods: a passed `Process` gives Process, other passed criteria and tests give Test, scores give Fuzzing and Property, met thresholds give Mutation and Coverage, an `Inspection` record gives Inspection.
  - A requirement is Satisfied only when its evidence is of this build, complete and passed, and `IsMetBy` holds. Otherwise the evaluation names what is missing.
  - An optional `evaluations` field of the snapshot. The schema stays at 2, as for `basis`. `rac summary` counts the statuses, and `rac explain <id>` lists what is missing by scope.
- Exit test: stale, pending, failed and absent evidence, each injected into a fixture, each blocks satisfaction and names why.

**12. Documentation and CI.** After the step that makes each one true.

- [README.md](README.md): a RaC row in the product table, RaC.Rac and RaC.Runner in the graph of references, the measured times, "What the checks establish".
- PLAN-CSharp §12.1 points to `src/RaC.Rac`.
- [ci.yml](.github/workflows/ci.yml) uploads the JUnit file. [containers.yml](.github/workflows/containers.yml) uploads the scripts' result files and runs the nightly mutation.

## 8. Files

- **New**: `src/RaC.Rac` (step 1), `scripts/Compare-Trace.ps1` and its module (1), `src/RaC.Runner` (4), `tests/RaC.Runner.Tests`, `tests/RaC.Cli.Tests`, `tests/Fixtures/Fixture.CSharp` (7), `src/RaC.Evidence`, `tests/RaC.Rac.Tests` (10).
- **SDK**: [Specification.cs](src/RaC.Sdk/Specification.cs) (Components, constructors: 3), [Model.cs](src/RaC.Sdk/Model.cs) (TestCriterion, Scope: 5), [FeatureContext.cs](src/RaC.Sdk/FeatureContext.cs) (OperationalToggle: 8), [Verification.cs](src/RaC.Sdk/Verification.cs), [Requirements.cs](src/RaC.Sdk/Requirements.cs) and [Measurements.cs](src/RaC.Sdk/Measurements.cs) (10).
- **Readers**: [StaticReader.cs](src/RaC.Frontend/StaticReader.cs) and [NativeCompiler.cs](src/RaC.Compiler/NativeCompiler.cs) (3), [TraceGraph.cs](src/RaC.Graph/TraceGraph.cs) (11).
- **Build**: [Directory.Build.targets](Directory.Build.targets) (2), [RaC.slnx](RaC.slnx) (1, 4, 7, 10).
- **RaC.Checks**: lists RAC (1), loses lines 135 to 191 (3), becomes a host (4).
- **RaC.Cli**: `QueryCommands` and `InternalsVisibleTo` (4), option records (8), `explain` (11).
- **Tests**: `[Id]` attributes and a reference to RaC.Rac in the three RaC test projects (5), titles in the extension's tests (9).
- **Scripts**: Test-Extension writes JUnit, and five scripts write result files (9). Test-Solution gains `-Evidence` (10).

## 9. Verification

```powershell
./scripts/Test-Solution.ps1 -Checks                       # both frameworks. RAC is in the summary lines from step 1
./scripts/Compare-Trace.ps1 -Before .claude_tmp/trace.net11.0.json -After .rac/trace.net11.0.json   # the examples did not move
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- graph                         # 0 loaded .Rac assemblies, no diagnostic
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- links RAC:FEAT-IMPACT          # step 1
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- links src/RaC.Graph/TraceGraph.cs:102:30   # step 2
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- impact RAC:REQ-038             # step 5: the methods of FileWriterTests
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- summary                        # pending: only what §6 marks as missing
./scripts/Test-Extension.ps1                               # step 9: JUnit in .rac/test-results
```

Count the pending obligations of RAC after each step. They rise through step 3, as promises are written down. They fall in steps 5 and 6, as the witnesses that exist are linked, to the findings of §6. Steps 7 and 9 bring them to what part C must measure.

## 10. Risks and open points

- **The size of the workspace.** From step 2, each static read compiles every recorded RaC project, because RaC.Rac references them all. Step 2 measures it. If it is too long, read RaC's components only when RaC.Rac is among the specifications that are read: `rac lsp` on a scaffolded workspace names its own and is not affected.
- **Tests run twice.** From step 5, RaC.Checks runs with VSTest the test assemblies that `Test-Solution.ps1` has just run. Let the import take a TRX file that is newer than its test assembly, and run VSTest only when there is none.
- **The extension's tests read the whole trace.** diagram.test.js draws one image per concept ([diagram.test.js:19](tools/vscode-rac/diagram.test.js#L19)), so its time grows with RAC. Measure it in step 3.
- **Promises that the code no longer keeps.** A test written in step 7 can fail. The requirement stays, the criterion fails, and the fix is in RaC, not in the statement.
- **ID changes.** The numbers of §6 are fixed when their step writes them. Later renames keep the prefix (REQ-001).
- **To confirm.** Decision 6: `TraceGraph` as the subject, in place of a new `RacTool`. G7: the test of what is loaded compares before and after. Part C stays in this plan, or moves to a plan of its own once part B is done.
