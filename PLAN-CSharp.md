# Requirements as Code — C# design and implementation plan

**Decision** — RaC is written in C#. Engineers author requirements in C# for every target. A restricted, statically analysed C# DSL describes the portable behaviour. A target-neutral intermediate representation (IR) gives it executable meaning.

**Reading guide** — Part I governs this branch. Part II preserves the complete original proposal for comparison, including obsolete YAML and CLI examples. When the two differ, use Part I. The original [PLAN.md](PLAN.md) and its schemas remain untouched. No YAML authoring or dual source of truth is planned.

## Part I — C# architecture

### 1. Start with the author

The engineer describes intent, reviews the generated interpretation and approves it. An agent can draft models, mappings, implementations, tests and fixes. CI evaluates evidence against the approved rules. A passing run means verified for the stated scope. Reserve proven for a formal proof.

The [solution](RaC.slnx) now contains eleven projects with native C# acceptance checks. See [build commands and the dependency graph](README.md). Each arrow in the following examples goes from consumer to dependency.

- [Builder.Rac](examples/Builder/Builder.Rac/Builder.Specification.cs) → [Builder.CSharp](examples/Builder/Builder.CSharp/Builder.CSharp/Code.cs) → [Result.CSharp](examples/Result/Result.CSharp/Result.CSharp/Code.cs).
- [Result.Rac](examples/Result/Result.Rac/Result.Specification.cs) → Result.CSharp.
- [Saga.Rac](examples/Saga/Saga.Rac/Saga.Specification.cs) → [Saga.CSharp](examples/Saga/Saga.CSharp/OrderSaga.cs).
- All three .Rac projects reference [RaC.Sdk](src/RaC.Sdk/Model.cs). [RaC.Checks](tests/RaC.Checks/Program.cs) references the three .Rac projects.

Product projects build without RaC. The C# specification and target binding live in the same .Rac project. A specification names its subject and binds real method symbols via [Operation.Bind](src/RaC.Sdk/Specification.cs). The SDK contains no product references. Build checks reject reverse references by project and package name. The runner checks compiled dependencies.

These are trusted native examples. Builder explores bounded operation histories and Result checks concrete generic combinations. Saga observes synchronous emissions in memory. Those checks cannot establish durable effects, recovery, deadlines or actual latency. The portable IR, independent oracle and signed compliance gate remain planned work.

### 2. Source of truth and compatibility

| Original area | C# decision |
| --- | --- |
| §§1–3, kernel | Preserve stable IDs, assurance, style, formalisms, origins and artefacts. Add direct criterion-to-requirement verification and explicit decomposition gaps. |
| §§4–5, projects and examples | Each .Rac project references its .CSharp product and RaC.Sdk. A future portable model can be extracted without changing product dependencies. |
| §§6–7, pipeline | Replace schema authoring and YAML parsing with SDK symbols, XML documentation, Roslyn diagnostics, refactorings and a static frontend. Compile neutral IR before any target mapping. |
| §§8–9, languages and editor | Generate target bindings for C#, TypeScript and Rust from target IR. Reuse normal C# navigation. Add specialised evidence views only after the CLI works. |
| §§10–12, trust | Keep the independent oracle, mutation, self-tests and human approval. Separate structural integrity, freshness, authenticity and decision. |
| §13, formats | Use C# for declarations, mappings, policy and configurations. Use canonical JSON for interchange, signed records and generated manifests. Preserve raw native reports. |
| §§14–16 | Follow the milestones below. Carry over compatible risks and terminology. Retire YAML parser rules and schema-specific demonstrations. |

The authoring machine needs a .NET toolchain even for a Rust or TypeScript product. A target runner can replay a published corpus without the C# frontend. Keep the authoring SDK small. Provide a pinned SDK and language version for reproducible builds. The solution targets net10.0 and net11.0. No claim is made that C# is required in the shipped application.

### 3. Typed requirements and their meaning

A specification root defines an immutable namespace ID, version, style and assurance. The fixture uses one root per namespace. Production should resolve symbols by project and root, including explicit imports and versioned dependencies. Type names are refactorable, stable IDs survive renames. Never reuse retired IDs. Generic instantiations share the criterion ID and carry their own type arguments in evidence.

- Use specification-local types for identities. A requirement class such as `REQ_008_Request_Payment_After_Reservation` is referenced directly in typed relations. A criterion references its description via `[Id(typeof(AC_RES_002_Request_Payment_Once))]`. Requirements group Why, When, Where and How under Intent. Acceptance descriptions expose these fields directly. Keep numbered prefixes stable across descriptive renames. Format them as REQ-008 and AC-RES-002 for interchange. The specification class supplies its root ID. Feature and artefact classes supply their own IDs. Operations derive IDs from typed method references. Changing these names requires an ID migration.
- Attributes declare specification roots, criterion references and domains. Operation bindings carry typed precondition records. Requirement properties declare sources and metadata. Resolve defaults without running getters.
- Generic interfaces give typed edges. `ISatisfies<R>` links a feature or design to an obligation. `IVerifies<R>` links a criterion or review to the exact requirement it evaluates. `IRefines<R>`, `IDerivedFrom<R>`, `IRequires<F>` and toggle guards have distinct semantics.
- A feature groups criteria. It never gives each criterion implicit credit for every linked requirement. Require a witness for each applicable requirement, feature, configuration, target and environment.
- A decomposition records scope, assumptions, children, gaps, completeness and approval. A proposed child cannot close an active gap. An active parent supported only by proposed children remains incomplete. Detect cycles over the combined dependency graph before aggregation.
- Retain simple, business and industrial profiles independently of basic, standard, high and critical assurance. Check profile-specific wording, origins, inherited assurance and signatures semantically. Restrict escalation to higher assurance in descendants.
- Treat assumptions as versioned inputs with owners, verification methods and impact edges. Track open conflicts, forbidden behaviour and reviewed counterexamples with stable IDs. A discovered behaviour begins as proposed until an engineer approves it.

#### 3.1 Entities and immutable metadata

Use abstract classes for entities with identity and lifecycle. Declare each concrete requirement as a sealed class. Type references carry the edges and the specification plus local ID identifies a node across revisions. Different instances of a class have reference equality. Compare stable IDs when tracking revisions. Use records for immutable descriptions and measurements. Compute digests from canonical content, since record equality alone cannot establish semantic equivalence, particularly for collections.

[Requirements.cs](src/RaC.Sdk/Requirements.cs) defines the authoring surface. A simple requirement supplies a statement and intent. Industrial examples in [Saga.Requirements.cs](examples/Saga/Saga.Rac/Saga.Requirements.cs) add sources, typed scope, verification methods and measurable limits.

| Concern | Declaration and meaning |
| --- | --- |
| Identity | Derive ID and default title from the type. Allow a display title, summary, requirement version and historical aliases. Keep product release versions separate. |
| Intent | Statement expresses what must hold. Intent carries Why, an optional actor (Who), When, Where, How and business value. How describes verification. Describe quantitative limits in typed properties. |
| Classification | The base class fixes kind and quality attribute. Classification carries level, priority, criticality, volatility, tags and optional assurance escalation. Delivery priority, consequence severity and assurance answer separate questions. |
| Justification | List sources with origin, reference and optional clause. Use decision, incident and contract sources for traceability. Keep assumptions and supporting references explicit. |
| Boundaries | Applicability combines typed switch assignments, configuration and environment filters and inclusive dates. Preconditions, postconditions, exclusions and exceptions are review text until formalized. Text alone never removes an obligation. |
| Risk | RiskAssessment records severity, likelihood, detectability and consequence. IAddresses links a requirement to a named risk. Policy can add verification work by severity. |
| Verification | A verification strategy describes required methods. A criterion defines observable behaviour. A measurement binding selects an exercise and event window. |
| Governance | Owner, stakeholders, review interval, minimum approvers, release boundaries and change reason are optional declarations. Derive authorship and timestamps from version control. Keep proposed, active, deprecated and retired states distinct. |

Choose a functional, constraint, interface or quality base type. Quality specializations include reliability, security, availability and performance. Latency and throughput require a measurement plan, an environment and typed bounds. Only latency has a planner in the SDK. Use interfaces for independent relationships. Keep IRequires constrained to features. IRequiresRequirement, IPartOf, IConflictsWith, ISupersedes, IExcludes, IConstrains, IDependsOn and IAddresses carry additional edges. Track conflict resolution and validate cycles, scope and assurance propagation during graph compilation.

#### 3.2 Evidence planning and review

[Verification.cs](src/RaC.Sdk/Verification.cs) supports nested AllOf and OneOf. OneOf accepts any non-empty intersection with the alternatives. Empty groups are invalid. Methods include test, inspection, analysis, demonstration, formal proof, process, property, mutation, fuzzing and measurement. Match explicitly supplied methods. Never treat a generic test as evidence of proof. Method presence alone cannot establish freshness, authenticity or completeness.

The native runner checks statements and rationale, business owners, industrial source or parent declarations, assurance compatibility and selected metadata bounds. High and critical assurance require industrial style and at least two approvers. A stricter review request raises the minimum. The effective assurance is at least the specification's level. Risk rules add obligations to the declared strategy. The Saga duplicate-charge example requires process and property evidence. The fixture policy adds mutation for Major severity. These example ratings, review intervals and rules need project approval.

Keep RequirementEvaluation outside Requirement. It projects the execution scope, approval, verification, completeness, freshness, satisfaction, effective assurance, evidence and approvals. Authored entities cannot set these outcomes. The eventual gate must derive them from independently validated inputs. Source-chain traversal, actual signer verification, coverage, mutation results, hash invalidation and release decisions remain future work.

#### 3.3 Derive latency obligations before matching criteria

[Measurements.cs](src/RaC.Sdk/Measurements.cs) plans from the requirement and supplied execution scopes. The requirement owns the percentile, maximum time, advisory goal, sample counts and environment. Its statement interpolates the bound and percentile. Each binding selects a process in the same feature and an event window. Both process and binding guards must match.

| SAGA:REQ-009 scope | Process | Start | End | Binding |
| --- | --- | --- | --- | --- |
| Retry disabled | WithoutRetry | PaymentRejected attempt 1 | StockReleased | AC-COMP-003 |
| Retry enabled | AfterRetry | PaymentRejected attempt 2 | StockReleased | AC-COMP-004 |

The reference fixture requests three runs of 2,000 measured samples after 200 warmups. Its P99 ceiling is 500 ms and its advisory goal is 200 ms. Each supplied applicable scope yields an obligation even if no binding exists. A missing binding remains visible. Ambiguous bindings are rejected. An environment mismatch cannot support acceptance. Tests remove each witness in turn. No time samples are collected yet. The future runtime must specify the estimator, correlation, clock, dropped samples and aggregation across runs. Verify coverage of the supplied scope set separately before making a decision.

#### 3.4 Feature context and bidirectional traceability

The executable path is requirement ↔ feature ↔ toggle ↔ product context ↔ operation ↔ criterion ↔ run record. Mandatory features have no artificial toggle. They can still carry criteria scoped to another feature's switch. Use `ISatisfies<R>` for declared coverage and `IVerifies<R>` for the precise checks. Use `Operation.Bind(...).For<F>()` for declared code links. An operation can serve several features.

[FeatureContext](src/RaC.Sdk/FeatureContext.cs) resolves explicit toggle values or defaults into immutable scopes. [SagaSpecification](examples/Saga/Saga.Rac/Saga.Specification.cs) supplies direct and retry scopes. RetrySwitch reads the product-owned OrderContext.PaymentRetry through a typed expression. The order keeps its initial decision. The runner checks dependencies, exclusions, guards and requirement applicability before execution. Expiry enforcement and automatic generation of valid scopes remain future work.

| Requirement | Feature | Required evidence | Current result |
| --- | --- | --- | --- |
| REQ-006 | FEAT_PAYMENT_RETRY | Native first-rejection check with retry enabled | Executable |
| REQ-009 | FEAT_COMPENSATION | Real-clock rejection-to-publication samples in the reference environment | Pending in both scopes |
| REQ-011 | FEAT_COMPENSATION | Crash after durable commit before acknowledgement, restart, redelivery and a single ledger effect | Pending in both scopes |
| REQ-012 | FEAT_COMPENSATION | Independent expected event order and committed effect counts from the same portable corpus | Pending in both scopes |

Recovery and oracle plans are verification obligations. Product toggles cannot convert missing evidence into a pass. Two redeliveries and canonical JSON are example design choices. Keep recovery and replay separate from timed measurements. An emitted command does not establish a durable commit.

### 3.5 Shared semantic traceability graph

[RaC.Graph](src/RaC.Graph/TraceGraph.cs) owns the versioned schema and traversal rules. [RaC.Compiler](src/RaC.Compiler/NativeCompiler.cs) resolves trusted native declarations before execution. [RaC.Checks](tests/RaC.Checks/Program.cs) uses graph edges to select feature and requirement associations. It appends evidence for each concrete case or pending obligation. [TraceReport](tests/RaC.Checks/TraceReport.cs) writes a schema 2 snapshot per runtime. This replaces the old row format. Rebuild and rerun before upgrading consumers.

- **Identity.** Specification-qualified IDs separate similarly named symbols. Each criterion description, executable check and scoped result has its own identity. Unexecuted requirements, design records, inspections, risks and preconditions remain visible.
- **Relationships.** A dependent points to its dependency. Typed links include verifies, satisfies, refines, requires, changes of scope through guards, and test-to-criterion links. Keep declared operation bindings, compiler-resolved calls and observed outcomes distinct. A static call does not establish runtime coverage.
- **Sources.** MSBuild records actual compilation sources, hashes, dependency references and preprocessor symbols in the intermediate directory. [Roslyn](src/RaC.Frontend/ManifestWorkspace.cs) reconstructs each example compilation and resolves source spans using assembly and type identity and open method signatures. Positions use zero-based UTF-16 columns. Declaration links and cursor lookup never rely on a global identifier search. Rebuild if sources differ from the build manifest.
- **Impact.** Reverse traversal returns one shortest explanation per affected node. Feature satisfaction triggers review without automatically propagating to every sibling criterion. A change to the Result type may affect Builder. Editing Map alone does not imply that Builder calls Map. Reject duplicate IDs, missing endpoints and cycles in dependency relations. Current impact is potential impact on a supplied symbol. It does not infer a semantic diff between commits.
- **Consumers.** [The CLI](src/RaC.Cli/Program.cs) provides summary, links and impact queries by ID, unique name or one-based source location. [RaC Links](tools/vscode-rac/README.md) consumes the same snapshot with precomputed navigation and impact paths for hover, definitions, evidence and change review. Both check tracked source hashes. Reports are local and unsigned. Preserve the separation between displayed evidence and a future protected gate.

Current boundaries include trusted native metadata, one registered specification per example project, standard SDK project paths and explicit operation bindings. Separate identities for multiple bound overloads, general workspace discovery, incremental indexing and cross-commit diffing remain open. The static index does not replace the planned portable behaviour compiler or oracle.

### 4. Authoring boundaries

| Mode | Allowed meaning | Target support |
| --- | --- | --- |
| Declarative | Constants, records, typed relations, immutable metadata and configuration | Portable |
| Executable | Typed, bounded model expressions, scenarios, process and measurement primitives lowered to neutral IR | Portable where target capabilities exist |
| Native | Explicit target-specific checker with reviewed dependencies and declared limitations | Only the named target |

Default to portable mode. Reject unsupported constructs at the source span. Never silently run C# as a fallback. Native checks report their custom oracle, portability, review, mutation and analysis limits. A policy can forbid them.

The native reflection checks are restricted to the bundled trusted examples. For production, use Roslyn symbols and IOperation as the primary frontend. Expression trees can help individual APIs but cannot define the full language. Read syntax and semantics without invoking constructors, getters, arbitrary lambdas or Verify. Treat project evaluation, source generators and third-party analyzers as separate build inputs requiring a controlled build environment. Only trusted, pinned components participate in the authoritative compilation.

| Diagnostic proposal | Example | Suggested fix |
| --- | --- | --- |
| RAC301 | DateTime.Now, random or ambient state | Use the model clock or a declared generated input |
| RAC302 | Undeclared helper, service or IO | Declare a model operation or a reviewed native checker |
| RAC303 | Unbounded recursion, loops or dynamic dispatch | Use a bounded history or finite operator |
| RAC304 | Missing concrete domain for a type variable | Declare a finite domain or a generator |
| RAC305 | A requirement has no applicable witness | Supply a criterion or justify a scope exclusion |
| RAC306 | Unsupported equality or arithmetic | Choose a defined portable strategy |

Specify evaluation order, short-circuiting, overflow, nulls, equality, string normalization, numeric bounds, recursion limits and resource budgets before extending the grammar. Reject unknown semantics. Incremental source generators may emit derived helpers and indexes. They must never change approved semantics.

### 5. Compilation and execution

```mermaid
flowchart TD
    C[C# specifications] --> R[Roslyn analysis]
    R --> N[Neutral IR]
    N --> O[Reference interpreter]
    O --> P[Canonical corpus]
    N --> V[Readable review and trace graph]
    N --> T[Target lowering]
    M[Reviewed C# mapping] --> T
    T --> A[Adapters, bindings and tests]
    A --> X[Target runner]
    P --> X
    X --> E[Evidence manifests]
    E --> G[Decision engine]
    N --> G
    L[Signed approvals and policy] --> G
```

Neutral IR owns stable symbols, canonical types, expression trees, effect expectations, guards, temporal assertions and abstract obligations. Store source spans in a side table. Build it without a target SDK or deliverable. Generate cases and expected observations once. A mapping cannot change them.

Target IR resolves actual signatures, overloads, representation choices, adapter code, target-only obligations and capabilities. Model operations are symbolic. A call in the stimulus denotes a requested operation. A call in an expected expression must reduce to a model law or a pure oracle primitive. A relational invariant can compare independent executions. Reject a circular expected result computed by calling the implementation under test.

Use declarative member projections, constructors and variant tags by default. Check type compatibility, round trips, preservation of distinguishable values, boundary cases and adapter mutants. RAC109 can reject known weakening patterns. It cannot certify arbitrary C# equivalence. Custom conversions require review and their own conformance cases.

```csharp
// Proposed mapping syntax in a separate mapping project.
MapType(typeof(Model.Result<,>), typeof(Acme.Result.Result<,>));
// Resolve closed member symbols and generic substitutions before lowering.
Observe(r => r.IsOk).AsVariant("Ok", "Err");
```

Generate labelled cases, preserve minimized failures and replay the identical bytes across targets. Track applicable inputs, rejected cases, assertions evaluated, model branches, transitions, variants and boundary classes. A property with no exercised antecedent is inconclusive. Keep fuzzing discoveries as candidates until reviewed for promotion to regression cases.

### 6. Policy, configurations and evidence

Author policies and configurations with the same declarative restrictions. Resolve references by symbol. Serialize evaluated policy data, actual assignments and tool versions into the run manifest.

```csharp
// Proposed syntax. These builders are outside the current SDK.
RequireCoverage().Lines(100).Branches(100).FromCriterionTests().AcrossEntireDeliverable();
RequireMutation().AllKilledOrWaived();
RequireFuzzing().For(TimeSpan.FromMinutes(10)).WithoutCrashes();
RequireApproval().ByDistinctApprovers(2);
RequireTraceability().ForEveryRequirement().ForEveryPublicSymbol();
Configuration("production").Disable<RetrySwitch>();
Configuration("retry-enabled").Enable<RetrySwitch>();
```

Generate valid assignments under requires and excludes. Seek an enabled and disabled witness for each toggle where possible. Report impossible guards and unreachable features. Model the deployed assignment separately from provider failure defaults. For runtime switches specify whether the decision is captured per order or can change in flight. Record runtime, platform and measurement environment separately from feature flags.

A compiler error can detect a broken type reference. A body change can still compile. Verify freshness from content and authenticity from signatures. Evidence types are an optional navigation projection. Evidence manifests and raw measurements remain authoritative.

| Change | Required response |
| --- | --- |
| Intent, normative source, assumptions, requirement graph or decomposition | Reapprove intent and affected decomposition. Re-evaluate impacted obligations. |
| Canonical semantics, dependent laws or generator domains | Reapprove semantic hash and regenerate affected corpus and checks. |
| Mapping or adapter | Reapprove mapping and rerun affected targets. |
| Policy only | Approve policy and recompute decisions. Collect missing measurements where necessary. |
| Corpus, subject binary, build inputs, tests, oracle, kit or compiler semantics | Identify changed digests and invalidate affected runs. |
| Formatting or display title only | Keep approval if canonical content and obligations are unchanged. |

Bind intentHash, semanticHash, mappingHash, policyHash, corpusHash, subjectHash and toolchainHash to the run, target, resolved configuration, environment, test and report digests. Canonicalize stable IDs and typed values, preserve semantic ordering and reject ambiguous encodings. Validate a signed approval ledger against independently managed CI policy. Two distinct signatures show two keys. Organisational independence needs separate evidence.

Keep applicability, approval, freshness, execution, completeness and waivers as independent fields. Missing, stale, unapproved, unjustifiably excluded or inconclusive mandatory evidence blocks acceptance. A failed check remains visible alongside missing data. Report accepted, accepted with waivers or blocked, with reasons and affected nodes. Never treat an empty set of required checks as success. Distinguish zero mutants, no eligible mutants, all waived, missing capability and absent reports. Publish raw counts. A progressive adoption profile can enforce changed-code thresholds and forbid regressions without claiming full assurance.

### 7. CLI and developer experience

```text
dotnet build
rac validate
rac compile
rac explore RESULT:AC-MAP-003
rac render
rac approve
rac generate --target csharp
rac trace --target csharp
rac run --target csharp
rac collect --target csharp
rac gate --target csharp
rac explain SAGA:REQ-009
```

These are planned commands. Review rendered business statements, examples, diagrams, scope exclusions and semantic changes before signing. An agent may run validation and propose corrections. Keep approval outside MCP. Preserve deterministic generation, editable scaffolds and optional assistance as separate operations.

- `rac diff` identifies stronger, weaker, changed and unknown guarantees. `rac impact` lists reapproval, regeneration, execution and decision work.
- `rac explain` shows missing witnesses by configuration and the smallest actionable correction. `rac compare` shows cross-target divergences for canonical cases.
- `rac discover`, `rac inventory` and `rac scaffold spec --from-code` support existing projects. Observations must never silently become requirements.
- Use SDK XML docs, analyzer fixes, C# completion and ordinary references for routine work. Add `rac next`, structured diagnostics, MCP and editor views for coverage and evidence that C# cannot navigate.
- Keep RaC.Core, Sdk, Compiler, Analyzers, Generators, IR, Oracle, Testing, Traceability, Evidence, Decision, Cli and target packs as logical boundaries. Split assemblies when dependency direction or packaging requires it.

### 8. Milestones and exit tests

1. **Native project boundaries** — Build products independently on both targets. Run all native examples, reject a reverse SDK reference and retain a missing measurement obligation. These checks are implemented.
2. **First portable C# run** — Lower the five Map contracts. Show the oracle and generated cases before implementation. Approve a canonical manifest, trace and run a real C# target. Reject changed bodies, missing reports and vacuous tests. Use mutable payloads for the mutation fixture. Bind every public symbol in scope.
3. **Trust and evolution** — Specify canonicalization, independent signatures, policy replay, approval invalidation, semantic diff and self-tests. Describe RaC's own gate as C# requirements. Inject stale and incomplete evidence before allowing a green run.
4. **Generality** — Add composition, Builder histories and a TypeScript runner. Compare identical cases. Demonstrate a compiling shared-list mutant. Version any necessary kernel changes.
5. **Editor and agents** — Ship analyzer fixes, readable review, navigation, MCP, scaffolds and a controlled approval loop.
6. **Distributed behaviour** — Explore Saga interleavings, duplicates, crashes between deduplication and dispatch, lost replies, toggle changes, clocks and latency distributions. Separate attempted commands from committed business effects.
7. **Industrial delivery** — Add Rust, signed baselines, co-signatures, record digests, offline audit, exports and capability-specific assurance. A missing required collector blocks the requested level.

**Next compiler experiment** — Lower SkipCallback from [Result.Specification.cs](examples/Result/Result.Rac/Result.Specification.cs) into a typed guard, one operation and a zero-call assertion. Compare its IR with a hand-reviewed golden file. Verify that renaming a local preserves the semantic digest and changing the expected count invalidates it. Reject an ambient clock and an unknown helper without executing either.

---

## Part II — Archived original proposal

The following is a verbatim copy of the pre-C# plan. Its YAML schemas, commands, illustrative green reports and phase numbers are historical reference material. Use Part I for implementation decisions.

# Requirements as Code (RaC) — Plan for a meta-framework

**Status** — Architecture proposal. Formats, commands and code excerpts are proposed contracts, to be confirmed by the phase 0 prototypes. The three demonstration patterns (Result, Builder, Saga) are described from spec to implementation (§5). Every transformation has its own tool (§6), and every process step has an example (§7). The framework is AI-first: an agent drives every tool, and the YAML schemas in `meta/` tell it what to write and which rules apply (§1.3, §6.5, §6.6). It is built for software where the proof is mandatory, in both directions: from each requirement down to its evidence, and from each line of code back up to a requirement (§2.9 to §2.12).

## 1. Goal

Describe the requirements of a component once, in a neutral format, **transform them into types** in each target language, and obtain a chain that can be navigated in both directions:

`Requirement ⇄ Feature ⇄ Acceptance Criterion ⇄ Test ⇄ Code ⇄ Evidence`

A **solution engineer** states the intent and approves. Their AI agent drafts the spec, the mapping, the implementation and the tests, through the `rac` tools. The framework provides the oracle, the checks and the decision, which neither of them can bend. Evidence groups the example, property, fuzzing, coverage and mutation reports.

RaC is built for software where **the proof is mandatory**. Each requirement is traced from its origin down to its evidence, and each line of the deliverable is traced back up to a requirement. A small spec can be written in a lighter style and at a lower assurance level: the chain is the same, and less of it is compulsory (§2.9, §2.10).

### 1.1 What "meta" means here

In Model Driven Design terms, RaC is a **metamodel**: it defines how to write requirement models and contains none itself.

| Level | In RaC | Content | Does not know |
| --- | --- | --- | --- |
| **M2, metamodel** | Traceability kernel | Requirement, Feature, Criterion, Obligation, bindings, Evidence, identity, hashes, statuses, aggregation rules | How a behaviour is formalised |
| **M2, metamodel** | Formalisms | Ways to formalise a criterion: `contract`, `invariant`, `scenario`, `process`, `measure` (§3) | Result, Builder, Saga |
| **M1, models** | Specs | Result, Builder, Saga, and RaC itself. A spec is a platform-independent model (PIM) | The target languages |
| **M0, realisations** | Code and runs | Generated types per target (PSM), deliverable, tests, evidence | Nothing lower |

Model-to-code **transformations** turn each spec into types in each language. Adding a spec changes neither the kernel nor the formalisms. Adding a formalism does not change the kernel.

### 1.2 Structuring decisions

- **The deliverable does not depend on its requirements.** The shipped project has no reference to RaC. The requirements project references the implementation, and the test projects reference both (§4).
- **Links are type references**, checked by the target compiler. The `trace.yaml` index is derived from the code, never typed in.
- **One tool per transformation.** Every arrow from the spec to the evidence is a separate `rac` subcommand, including the language-specific ones. A transformation that cannot be fully automatic still gets a tool that produces a skeleton, optionally completed by an AI agent (§6).
- **The RaC VS Code extension shows the whole chain from any line**, from the YAML spec down to the property, fuzzing and mutation reports. It relies on the language extension where that one can navigate, and fills its gaps elsewhere. It is also where the solution engineer reads, corrects and approves what the agent wrote (§9).
- **Evidence is code.** Each reference run is generated as types. Stale evidence no longer compiles.
- **A single normative source.** Versioned YAML, `*.rac.yaml` suffix. Generated code is read-only and reproducible.
- **A single spec schema** for all patterns. Every criterion belongs to a feature, every feature satisfies at least one requirement, every criterion has exactly one formalisation.
- **A single oracle.** `rac` interprets the IR, generates the cases and computes the expected results. Targets replay serialised data.
- **A single binary.** `rac` with subcommands, plus `rac lsp` for editors.
- **Trust.** The oracle, the policies and the checks are out of the agent's reach. A passing test gives `verified`. `proven` is reserved for a formal proof. Approval is a human gesture: no result is green on a spec or a mapping whose content a human has not approved (§11.2).
- **Requirements are a model, not a list.** Requirements refine and derive from each other, features require and exclude each other, a feature can sit behind a toggle, and each requirement carries what a product needs to plan and to audit: kind, priority, source, lifecycle. The relations come from UML, SysML and feature modelling, and are generated as types like everything else (§2.6 to §2.8).
- **Proof in both directions.** Top-down: every requirement has an origin, and every active requirement ends on evidence. Bottom-up: every line of the deliverable is exercised by a test that verifies a criterion, or its absence is classified and signed (§2.12).
- **Style and assurance are two axes.** `style` says how requirements are written: `simple`, `business` or `industrial`. `assurance` says how much proof the gate asks: `basic`, `standard`, `high` or `critical`. `industrial` is the reference, and the two other styles are relaxations of it (§2.9, §2.10).
- **Not all proof is code.** A design decision can satisfy a requirement, and an analysis or an inspection can verify one. These artefacts are nodes of the chain, with a digest a human signs (§2.11).
- **AI-first.** The primary user of every tool is an agent. Each tool is callable through `rac mcp`, answers in a machine-readable form and says what to do next. RaC itself calls no model and holds no API key: the solution engineer's own agent does the reasoning (§6.5, §9.7).
- **One human role.** The product owner and the developer merge into the solution engineer, who writes the requirements and ships the code from the same editor, with the same agent. The separation that two people used to give is replaced by approval of content hashes and by checks the agent cannot reach (§1.3). From assurance `high`, a second person co-signs each approval (§11.2).
- **Established vocabulary.** Terms come from Domain Driven Design, Test Driven Design, Model Driven Design and Design by Contract. The mapping is in §16.
- **RaC describes itself** from phase 1 (§12).

### 1.3 AI-first: the solution engineer and the agent

With an agent, writing requirements and writing code are no longer two jobs. One person, the solution engineer, holds both, in one editor, with one agent. RaC is designed for that pair.

| Gesture | Solution engineer | Agent | Enforced by |
| --- | --- | --- | --- |
| State the intent, in prose | Does | Asks questions | Nothing |
| Draft requirements, features, criteria, examples | Reads, corrects by hand | Does | Spec schema (§6.6), `rac validate` |
| Draft the mapping, resolve open decisions | Reads, corrects by hand | Does, with a rationale | Mapping schema, RAC109 |
| **Approve** a spec, a decomposition, a mapping | **Does, alone** | Cannot | `rac approve`, signed lock file, RAC115 (§11.2) |
| **Co-sign** an approval, from assurance `high` | **A second solution engineer does** | Cannot | Policy, two signatures, RAC116 (§11.2) |
| Implement, bind, write unit tests | Reviews the change | Does | Acceptance tests, gate |
| Run the chain: generate, trace, run, collect, gate | Watches | Does | Deterministic tools |
| **Waive** a mutant or a rule | **Does, alone** | Proposes | Waiver with a human approver (§11.4) |
| Decide conformance | Neither | Neither | `rac gate`, in CI |

Three consequences shape the rest of the plan.

- **The same agent writes the spec and the code, so one misunderstanding can be in both.** Tests then pass on a wrong spec. At assurance `basic` and `standard`, no second person catches it. What does: the readable rendering that the solution engineer approves, the examples that the oracle recomputes, the mutation of the spec (§12.3), the injected defects (§12.2) and, optionally, a review of the spec by a second model.
- **The agent must not be able to pass a test by changing the question.** Any semantic change to a spec or a mapping changes its hash, and the gate answers `unvalidated` until a human approves the new hash. Weakening a criterion never gives green.
- **Tools must be usable by a reader that has not seen the manual.** The schemas carry the rules, each diagnostic carries its fix, and `rac next` names the next step (§6.5).

## 2. Metamodel kernel

### 2.1 Entities and relations

| Entity | Role |
| --- | --- |
| Spec | Scope, version, formalisms used, imports |
| Requirement (REQ) | Intent, rationale, risk. A statement a human can challenge |
| Feature (FEAT) | Capability offered, linked to requirements by `satisfies` |
| Toggle | Switch declared on a feature: the feature can be enabled or disabled without a new spec (§2.7) |
| Configuration | One assignment of every toggle. Statuses and evidence exist per configuration |
| Criterion (AC) | Observable behaviour, formalised by exactly one formalism |
| Obligation | Concrete check derived from an AC for a target: `example`, `property`, `fuzz` or `measurement` |
| Artefact (ART) | What takes part in the proof without being code: a design element satisfies requirements, an analysis, inspection or demonstration record verifies them (§2.11) |
| Binding | Trace link in the MDD sense: `implementedBy` (AC → symbol, declared in the requirements project) and `verifies` (test → AC, declared in the test) |
| Run, Evidence | Execution, measured reports, provenance |
| Waiver | Approved exception, limited in scope and time |

It is a graph: a feature can satisfy several requirements, a test can verify several ACs. Requirements are related to each other, and so are features (§2.6). A feature can sit behind a toggle (§2.7). A requirement carries the attributes a product needs (§2.8). A spec declares a style and an assurance level (§2.9, §2.10).

The kernel as a UML class diagram. A filled diamond is ownership in the YAML file. A dashed arrow is a typed relation. A name that starts with `/` is derived by `rac`, never typed in.

```mermaid
classDiagram
    direction LR
    class Spec {
        id
        version
        style
        assurance
        uses
    }
    class Requirement {
        id
        statement
        level
        kind
        priority
        lifecycle
        assurance
        /status
    }
    class Artefact {
        id
        kind
        ref
        /status
    }
    class Feature {
        id
        lifecycle
        /status
    }
    class Toggle {
        key
        kind
        default
        decided
        expires
    }
    class Criterion {
        id
        formalism
        where
        /status
    }
    class Obligation {
        kind
    }
    class Evidence {
        run
        configuration
    }
    Spec "1" *-- "1..*" Requirement
    Spec "1" *-- "1..*" Feature
    Feature "1" *-- "1..*" Criterion
    Feature "1" *-- "0..1" Toggle
    Criterion "1" *-- "1..*" Obligation
    Spec ..> Spec : imports
    Feature ..> Requirement : satisfies
    Spec "1" *-- "0..*" Artefact
    Requirement ..> Requirement : refines
    Requirement ..> Requirement : partOf
    Requirement ..> Requirement : derivedFrom
    Artefact ..> Requirement : satisfies
    Artefact ..> Requirement : verifies
    Requirement ..> Requirement : conflictsWith
    Feature ..> Feature : requires
    Feature ..> Feature : excludes
    Criterion ..> Symbol : implementedBy
    Test ..> Criterion : verifies
    Evidence ..> Obligation : measures
```

### 2.2 Identity

- Immutable identifier, distinct from title and content: `RESULT:AC-MAP-003`.
- Generated type name obtained by a bijective rule, identical in all targets: `AC_MAP_003` in the spec's namespace.
- A deleted ID is never reused. A merge or a split keeps the old IDs as retired, with their successors. Generated code keeps a deprecated alias during migration.

### 2.3 Declared binding, observed binding

An `implementedBy` binding is a *declaration*. A run that goes through the symbol under a test of the AC is an *observation*. The graph keeps the origin of each edge: `generated`, `scaffolded`, `declared`, `observed`. A declared binding that is never observed is reported (RAC203). An unavailable observation is shown as `unknown`.

### 2.4 Aggregation rules

| Level | Condition, for a given target and a given configuration |
| --- | --- |
| Obligation | Executed successfully on the planned cases |
| AC `verified` | All required obligations passed, validation up to date |
| Feature `conformant` | All applicable ACs `verified`, the coverage, mutation and fuzzing objectives of its assurance level met (§2.10), and every feature it `requires` is `conformant` |
| Artefact `approved` | The digest of its record is the one signed in the lock file (§2.11) |
| Requirement `satisfied` | All features that satisfy it are `conformant`, all artefacts that satisfy or verify it are `approved`, every requirement that `refines` it or is `partOf` it is `satisfied`, **and** the decomposition was approved (§11.2) |
| Component | Public API entirely bound, no unclassified code where the assurance level asks it (§2.12), all requirements that the policy makes blocking are `satisfied` |

The status of a node is its worst status over the configurations the policy requires (§2.7). A node whose lifecycle is `proposed` is reported and never blocks (§2.8).

### 2.5 Statuses

One decision per node, by priority: `failed` > `inconclusive` > `stale` > `unvalidated` > `verified (waived)` > `verified`.

### 2.6 Typed relations between requirements and between features

The relations below are part of the kernel. Their names and meanings come from UML, SysML and feature modelling, so a reader who knows those has nothing to relearn. Each is written once in the spec, generated as a type relation in every target, and used by the gate, by `rac impact` and by `rac next`.

| Relation | Between | Origin | Meaning | Effect on status | Effect of a change |
| --- | --- | --- | --- | --- | --- |
| `satisfies` | Feature or design artefact → Requirement | SysML «satisfy» | The source is how the requirement is met | The requirement is `satisfied` only if the feature is `conformant`, or the artefact `approved` | New approval of the decomposition |
| `verifies` | Test → Criterion. Record artefact → Requirement | SysML «verify» | The source shows that the target holds | A criterion is `verified` by its obligations. A requirement verified by a record needs that record `approved` | A changed record is `stale` (RAC154) |
| `refines` | Requirement → Requirement | UML and SysML «refine» | The source says the target more precisely: it adds information | The target is `satisfied` only if every requirement that refines it is. A refined requirement needs no feature of its own | A semantic change of the target sends its refinements back to approval |
| `partOf` | Requirement → Requirement | SysML containment, `contains` in a Mermaid requirement diagram | The source is one piece of the target, which is the sum of its pieces. One parent at most | The target is `satisfied` only if all its parts are. It carries no feature of its own | A semantic change of the target sends its parts back to approval |
| `derivedFrom` | Requirement → Requirement | SysML «deriveReqt» | The source exists because of the target, and was obtained from it by analysis | None: each is judged on its own | A semantic change of the target makes the source suspect: new approval |
| `conflictsWith` | Requirement ↔ Requirement | Requirements engineering practice | Both cannot hold in one configuration | Never both `satisfied` in the same configuration | Checked again at each validation (RAC142) |
| `supersedes` | Any node → retired node of the same kind | Versioning | The source replaces the target | The target has no status any more | Generated code keeps a deprecated alias during migration |
| `traces` | Requirement → outside document | UML «trace» | Weak link to a clause, a ticket, an incident | None | None. Enters no hash |
| `requires` | Feature → Feature | Feature model cross-tree constraint, UML use case «include» | The source cannot work without the target | The source is `conformant` only if the target is, in the same configuration | `rac next` schedules the target first. `rac impact` follows the link |
| `excludes` | Feature ↔ Feature | Feature model cross-tree constraint | Never enabled together | A configuration with both is invalid, so it is not verified | Checked again at each validation (RAC143) |

SysML «copy» is not taken: reuse across specs goes through `imports` and qualified IDs, so there is one definition and nothing to keep in step. SysML «verify» is the `verifies` binding of a test, and the `verifies` of a record (§2.11). The generic SysML element that satisfies or verifies a requirement and points to a document is the artefact.

A metamodel is classes plus well-formedness rules. The UML specification writes them in OCL. Here are the rules of the relations in that form, with the diagnostic each one raises.

```ocl
context Requirement
inv RefinesIsAcyclic:
    not self.refines->closure(refines)->includes(self)                            -- RAC140
inv PartsFormATree:
    not self.partOf->closure(partOf)->includes(self)                              -- RAC140
inv IsCovered:
    self.lifecycle = Lifecycle::active implies
    self.satisfiedBy->notEmpty() or self.refinedBy->notEmpty()
                                 or self.parts->notEmpty()                        -- RAC105
inv HasOrigin:
    self.spec.style = Style::industrial implies
    self.source->notEmpty() or
    self->closure(r | r.refines->union(r.partOf)->union(r.derivedFrom))
        ->exists(r | r.source->notEmpty())                                        -- RAC150
inv AssuranceNeverDecreases:
    self.refines->union(self.partOf)->union(self.derivedFrom)
        ->forAll(p | self.assurance >= p.assurance)                               -- RAC151

context Feature
inv RequiresIsAcyclic:
    not self.requires->closure(requires)->includes(self)                          -- RAC140
inv RequiresNothingExcluded:
    self.requires->closure(requires)->excludesAll(self.excludes)                  -- RAC143
inv MandatoryRequiresMandatory:
    self.toggle->isEmpty() implies self.requires->forAll(f | f.toggle->isEmpty()) -- RAC143
```

In the spec, a relation is one line.

```yaml
requirements:
  - id: REQ-003
    statement: "When a payment is definitively rejected, the system shall release the stock reserved for the order within 30 seconds."
    refines: [REQ-001]
features:
  - id: FEAT-COMPENSATION
    satisfies: [REQ-003, REQ-002]
    requires: [FEAT-RESERVATION]
```

In generated code, it is a type relation, so the target compiler checks it and the editor navigates it.

```csharp
[Requirement("SAGA:REQ-003", Priority = Priority.Must)]
public sealed class REQ_003 : IRequirement, IRefines<REQ_001> { private REQ_003() { } }

[Feature("SAGA:FEAT-COMPENSATION")]
public sealed class FEAT_COMPENSATION
    : IFeature, ISatisfies<REQ_003>, ISatisfies<REQ_002>, IRequires<FEAT_RESERVATION>
{ private FEAT_COMPENSATION() { } }
```

"Find all references" on `REQ_001` lists the requirements that refine it. On `FEAT_RESERVATION`, it lists the features that require it. The complete example is in §5.3.

### 2.7 Feature toggles and configurations

A real product ships features switched off, opens them to some customers, and cuts them during an incident. The kernel models this, because a requirement that holds "where the feature is enabled" cannot be verified without it.

**A toggle is declared on a feature.** It says that the feature is optional, why, and until when.

```yaml
- id: FEAT-PAYMENT-RETRY
  satisfies: [REQ-006]
  requires: [FEAT-COMPENSATION]
  toggle:
    key: payment-retry          # the name the flag provider knows
    kind: release               # release | experiment | ops | permission
    default: disabled           # state when the provider gives no answer
    decided: runtime            # build | startup | runtime
    expires: "2027-03-31"       # required for release and experiment
```

| Kind | Purpose | Expected life | Usual `decided` | `expires` |
| --- | --- | --- | --- | --- |
| `release` | Ship unfinished or unannounced work switched off | Days to weeks | `build` or `startup` | Required |
| `experiment` | Compare two behaviours on live traffic | Hours to weeks | `runtime` | Required |
| `ops` | Degrade or cut a behaviour under load or during an incident. A kill switch can be permanent | Short, or permanent for a kill switch | `runtime` | Optional |
| `permission` | Open the feature to some users or plans | Years | `runtime` | Optional |

The four kinds and their lifetimes are those of the feature-toggle literature. `decided` is the binding time of product-line engineering. The states are written `enabled` and `disabled`, never `on` and `off`, which YAML 1.1 parsers read as booleans (RAC124).

**A configuration is one assignment of every toggle.** It is valid when it respects `requires` and `excludes`. Every status of §2.4 and every piece of evidence is relative to a configuration.

**`where` scopes a criterion.** A criterion of a toggled feature applies only when that feature is enabled. A criterion of another feature whose truth depends on the toggle says so. This is the "Where" pattern of §2.8.

```yaml
- id: AC-COMP-001                             # criterion of FEAT-COMPENSATION
  where: { FEAT-PAYMENT-RETRY: disabled }     # with retry enabled, a first rejection does not release the stock
```

**The policy says which configurations the gate verifies.** All combinations would double with each toggle. The default grows by one configuration per toggle.

```yaml
# policies/default.policy.yaml — excerpt
configurations:
  verify: [production, fallback, each-toggle-flipped]    # also available: pairwise, all
toggles:
  expired: { release: fail, experiment: fail, graceDays: 14 }
```

| Configuration | Content | Why |
| --- | --- | --- |
| `production` | Every toggle at its `default` | What is expected to run |
| `fallback` | Every toggle disabled | What runs when the flag provider is down |
| `each-toggle-flipped` | `production` with one toggle inverted, once per toggle | Each feature is verified both ways |

What the framework checks, beyond the criteria:

- **A criterion without `where` holds in every verified configuration.** Disabling a feature must not break the others.
- **A feature keeps at least one applicable criterion in every configuration where it is enabled** (RAC145). Otherwise it would be conformant by having nothing to check.
- **The toggle mutant.** `rac run` inverts the toggle point in each configuration. At least one criterion must fail. A toggle whose inversion nothing notices decides nothing, or is not tested (RAC209).
- **Expiry.** A `release` or `experiment` toggle past its date is reported, then fails the gate after the grace period (RAC146). Removing it is a spec change: the feature becomes mandatory, and the criteria scoped to its disabled state are retired.

**The deliverable still references nothing from RaC.** It reads the flag through its own port, or through the flag client it already uses. The mapping names that symbol and says how a test forces its state. The binding lives in the requirements project, like the others.

```yaml
# specs/saga/mappings/csharp.mapping.yaml — excerpt
toggles:
  FEAT-PAYMENT-RETRY:
    flag: "Acme.Orders.IOrderFeatures.PaymentRetry"
    set: "sim.Features.PaymentRetry = {enabled}"
```

```csharp
// targets/csharp/Acme.Orders.Requirements/Bindings/Toggles.cs
[assembly: ToggledBy<FEAT_PAYMENT_RETRY>(typeof(IOrderFeatures), nameof(IOrderFeatures.PaymentRetry))]
```

`rac trace` reports a toggle whose flag is never read (RAC208), and a flag read outside the symbols bound to the feature's criteria.

### 2.8 Requirement attributes and statement patterns

A requirement of a product is planned, owned, sourced and audited. These attributes are optional in the `simple` style, so that a small library spec stays small. The `business` and `industrial` styles make some of them mandatory (§2.9).

| Attribute | Values | Used by |
| --- | --- | --- |
| `kind` | `functional`, `quality`, `constraint`, `interface`. A `quality` requirement names its characteristic: `performance`, `reliability`, `security`, and so on | Reports. Choice of formalism |
| `level` | `stakeholder`, `system`, `software`. Criteria are the level below | Top-down completeness: levels never go up along `refines` and `partOf` (RAC153) |
| `assurance` | `basic`, `standard`, `high`, `critical`. Raises the level of the spec for this requirement | The gate: thresholds, origin of coverage, signatures (§2.10) |
| `priority` | `must`, `should`, `could`, `wont` (MoSCoW) | The gate: by default `must` and `should` block, `could` is reported |
| `lifecycle` | `proposed`, `active`, `deprecated`, `retired`. Also on features and criteria | The gate ignores `proposed`. A retired ID is never reused |
| `risk` | `low`, `medium`, `high` | The policy can ask more cases or fuzzing for `high` |
| `source` | A kind (`stakeholder`, `regulation`, `standard`, `contract`, `incident`, `decision`, `hazard`) and a reference | Audit: from the evidence back to the origin. The origin rule (RAC150) |
| `verification` | `test`, `analysis`, `inspection`, `demonstration` | `test` goes through criteria. The others need an artefact of that kind that verifies the requirement (RAC148, §2.11) |
| `rationale` | Prose | The agent, to settle open decisions |
| `owner`, `tags` | A team or role, labels | Filters in reports and in the editor |

`priority`, `lifecycle`, `level` and `assurance` change what the gate decides, so a change to any of them needs approval (§11.1). `owner`, `tags`, `source`, `rationale` and `traces` enter no hash.

**Statements follow the EARS patterns.** EARS, the Easy Approach to Requirements Syntax, has five basic patterns, and they combine. Clauses always come in the same order: Where, While, When or If-then, the *system* shall *response*. A pattern makes the statement testable, and tells the agent which formalism will carry its criteria. The patterns are mandatory in the `industrial` style and advised in `simple` (§2.9).

| Pattern | Template | Example | Suggests |
| --- | --- | --- | --- |
| Ubiquitous | The *system* shall *response* | The system shall hold no stock reservation for an order that is not paid | `invariant`, or `contract` with `given: "true"` |
| Event-driven | When *trigger*, the *system* shall *response* | When a payment is definitively rejected, the system shall release the stock reserved for the order within 30 seconds | `contract`, `process` |
| State-driven | While *state*, the *system* shall *response* | While an order awaits payment, the system shall keep its stock reserved | `scenario`, or a `given` on the state |
| Unwanted behaviour | If *condition*, then the *system* shall *response* | If the payment provider gives no answer within 2 minutes, then the system shall cancel the order and release its stock | `contract` on the error case, `process` with `never` |
| Optional feature | Where *feature is enabled*, the *system* shall *response* | Where payment retry is enabled, the system shall retry a rejected payment once before it cancels the order | A feature with a `toggle`, criteria scoped by `where` |
| Complex | While *state*, when *trigger*, the *system* shall *response* | While an order awaits payment, when its payment is rejected, the system shall release its stock | The formalism of the trigger, with the state in `given` |

One `shall` per statement. A number has a unit and a bound. No vague word, no escape clause, no open list (RAC149). The statement and the structure must agree: a `Where` statement is satisfied by a toggled feature, and a quality requirement with a number has a `measure` criterion or a `within` (RAC155). A statement that fits no pattern is an error in the `industrial` style, and information in `simple` (RAC147).

### 2.9 Styles: `simple`, `business`, `industrial`

A spec declares its style. The style says how requirements are written and which of their attributes are mandatory. It is a profile in the UML sense: constraints added to the same metamodel. The kernel, the formalisms, the generated types and the chain are the same in the three.

| | `simple` | `business` | `industrial` |
| --- | --- | --- | --- |
| For | A library, a pattern | A product backlog | Software where the proof is mandatory |
| Statement | Free sentence. EARS advised | User story: As a *role*, I can *capability*, so that *benefit* | EARS, mandatory. One `shall` |
| Mandatory attributes | `id`, `statement` | + `priority`, `owner` | + `kind`, `priority`, `rationale`, `verification` |
| Origin | Optional | Optional | Mandatory: a `source`, or a parent through `refines`, `partOf` or `derivedFrom` (RAC150) |
| Statement of another shape | Information | Error | Error |
| Wording check (RAC149) | Information | Information | Warning |
| Assurance levels allowed | `basic`, `standard` | `basic`, `standard` | All four |
| In this plan | Result, Builder | None | Saga, RaC itself |

The same need in the three styles:

```yaml
# simple
- id: REQ-003
  statement: "A rejected payment releases the reserved stock."

# business
- id: REQ-003
  statement: "As an inventory manager, I can sell again the stock of an order whose payment was rejected, so that no sale is lost to a dead order."
  priority: must
  owner: order-fulfilment

# industrial
- id: REQ-003
  statement: "When a payment is definitively rejected, the system shall release the stock reserved for the order within 30 seconds."
  kind: functional
  priority: must
  rationale: "After 30 seconds the storefront shows the item as unavailable to other buyers."
  verification: test
  refines: [REQ-001]
```

- **`industrial` is the reference.** It is what RaC is built for. The two others are relaxations, for specs that do not need the full rigor, or not yet.
- **Attributes add up, statements do not.** Going from `simple` to `industrial` adds attributes. Going from `business` to `industrial` rewrites each story as one or several EARS requirements, because a story states a need and not a verifiable behaviour. The story can stay in a `business` spec that the industrial one imports: it is then the stakeholder-level requirement that the EARS requirements refine.
- **A style changes what `rac validate` accepts, never what the gate measures.** What the gate asks is the assurance level (§2.10).
- **The style is approved.** Changing it is a semantic change of the spec (§11.1). A policy can forbid the lighter styles in a repository.

Each style is written in the schema as a conditional rule, so an editor reports a missing `rationale` even without RaC installed (§6.6).

### 2.10 Assurance levels

Standards for critical software scale the proof with the consequences of a failure: the more critical, the more coverage and the more independence. DO-178C, for example, asks statement coverage at Level C, adds decision coverage at Level B, and condition-level coverage (MC/DC) at Level A. RaC models this with an assurance level, declared on the spec and raised where needed on a requirement. A feature takes the highest level of the requirements it satisfies, and a symbol the highest level of the criteria bound to it. Assurance never decreases downward (RAC151).

The policy says what each level asks. The default policy:

| | `basic` | `standard` | `high` | `critical` |
| --- | --- | --- | --- | --- |
| Structural coverage | Lines 80% | Lines and branches 100% | Lines and branches 100% | Lines, branches and MC/DC 100% |
| Counted from | Any test | Any test | Tests that verify a criterion | Tests that verify a criterion |
| Scope | Bound symbols | Bound symbols | Whole deliverable (§2.12) | Whole deliverable |
| Mutation | Reported | All killed or waived | All killed or waived | All killed or waived |
| Fuzzing | No | For a release | Required | Required |
| Approval | One signature | One signature | Co-signed (§11.2) | Co-signed |
| Tools | No condition | No condition | Self-test kit passed (§12.5) | Self-test kit passed, qualification file |
| Style | Any | Any | `industrial` | `industrial` |

```yaml
# policies/default.policy.yaml — excerpt
assurance:
  high:
    coverage: { lines: 100, branches: 100, from: criterion-tests, scope: deliverable }
    mutation: { score: 100, waivers: allowed }
    fuzz:     { required: true, duration: PT10M, crashes: 0 }
    approval: cosigned
    selftest: required
    correspondsTo: "project level B"        # a label of the project, not a claim of RaC
```

- **RaC claims no equivalence with a standard.** A project writes in `correspondsTo` the level of its own standard (a DAL, an ASIL, a SIL), under its own responsibility and with the authority that certifies it. The default thresholds only follow the usual gradation.
- **MC/DC is a collector capability**, like per-test coverage (§11.3). Where no collector provides it for a target, `critical` cannot be reached on that target, and the gate answers `inconclusive`, never green. Phase 0 lists the targets that have one.
- **The thresholds of step 13 are those of `standard`.**
- **Lowering a level is a semantic change**, approved like a requirement.

### 2.11 Artefacts: what proves without being code

Not every requirement is met by code, and not every proof is a test. A constraint can be met by a design decision. A requirement can be verified by an analysis, an inspection or a demonstration. SysML models both with an element that satisfies or verifies a requirement and points to a document. RaC calls it an artefact.

```yaml
requirements:
  - id: REQ-010
    statement: "The system shall store no payment card data."
    kind: constraint
    verification: inspection
artefacts:
  - id: ART-ORDER-DATA-MODEL
    kind: design
    ref: "docs/design/order-data-model.md"
    satisfies: [REQ-010]
  - id: ART-CARD-DATA-INSPECTION
    kind: inspection
    ref: "docs/reviews/2026-11-card-data-inspection.md"
    verifies: [REQ-010]
```

| Kind | Relation | Stands where |
| --- | --- | --- |
| `design` | `satisfies` | Where a feature stands: it is how the requirement is met |
| `analysis`, `inspection`, `demonstration` | `verifies` | Where a test stands: it shows that the requirement holds |

- **The record is hashed and signed.** `rac approve` computes the digest of the file behind `ref`, shows it, and records it in the lock file with the approval. The digest is not in the spec, so the agent cannot write it.
- **A changed record is `stale`** (RAC154). The requirement goes back to `unvalidated` until the new record is approved.
- **An artefact is a type**, like every node: `ART_CARD_DATA_INSPECTION : IArtefact, IVerifies<REQ_010>`. The chain of §9.3 shows it, and the editor opens the record.
- **A requirement whose `verification` is not `test` needs an artefact of that kind** (RAC148).
- **Artefacts are counted and published separately**, like `manual` criteria. A proof that no machine replays is weaker than a test, and the report says how much of the proof rests on it.
- **The agent can prepare a record. It never approves one.**

### 2.12 Completeness in both directions

A chain that can be navigated is not yet a proof. The proof is that nothing is missing, in either direction.

**Top-down: from the origin to the evidence.**

| Step | Rule | Code |
| --- | --- | --- |
| Origin → requirement | Every requirement has a `source`, or a parent whose chain ends on one | RAC150 |
| Requirement → requirement | Levels never go up along `refines` and `partOf`. Assurance never decreases | RAC153, RAC151 |
| Requirement → feature or artefact | Every active requirement is satisfied, refined or broken into parts | RAC105 |
| Requirement → record | A requirement not verified by test has a record of the right kind | RAC148 |
| Criterion → test | Every criterion has a test | RAC201 |
| Criterion → code | Every criterion has a bound implementation, observed at run time | RAC202, RAC203 |
| Obligation → evidence | Every obligation has a result for the commit and the configuration. A missing one is `inconclusive` | §11.3 |

**Bottom-up: from the code to a requirement.**

| Step | Rule | Code |
| --- | --- | --- |
| Public symbol → criterion | Every public symbol of the deliverable is bound | RAC204 |
| Line and branch → criterion | From assurance `high`, every line and branch of the deliverable is exercised by a test that verifies a criterion, or is classified | RAC210 |
| Flag → feature | Every flag read is the toggle of a feature | RAC208 |

At `high` and `critical`, coverage is counted only from tests that carry `Verifies<AC>`: the generated acceptance tests and the bound unit tests. A line reached only by an unbound test proves nothing about a requirement. Code that those tests do not reach is a finding, and "add a test that hits the line" is not an answer. `rac gate` lists each gap and asks for one of five classifications.

| Classification | Meaning | Resolution | Who |
| --- | --- | --- | --- |
| Missing requirement | The code does something no requirement asks | Write the requirement, with its origin | The agent drafts, a human approves |
| Missing case | A criterion covers it, but no case reaches it | Add an example, or widen a generator | The agent |
| Dead code | Nothing can reach it | Remove it | The agent |
| Deactivated code | It belongs to a feature that is disabled in this configuration | Nothing to write: `rac` checks that it is covered in a configuration where the feature is enabled, and not executed in this one | Automatic, from the toggle (§2.7) |
| Defensive code | Unreachable as long as an invariant holds | A coverage waiver that names the invariant (§11.4) | A human signs |

A note for readers who come from avionics. DO-178C calls "derived" a requirement that does *not* trace to a higher-level requirement. In RaC that is a requirement whose only origin is a `source`, usually of kind `decision` or `hazard`. `rac report` lists them, since they are the ones a safety analysis must see. `derivedFrom` keeps its SysML meaning: obtained from another requirement by analysis.

What RaC does not trace is the object code. Traceability from source code to object code, which DO-178C adds at Level A, is outside this plan.

## 3. Formalisms

A formalism is a way to write an acceptance criterion so that a machine can check it. The five names come from established practices. A criterion uses exactly one.

| Formalism | Origin of the term | Question it answers | Observed unit |
| --- | --- | --- | --- |
| `contract` | Design by Contract | "In this case, what must **one call** return and which effects must it have?" | One call |
| `invariant` | Design by Contract, DDD | "Which **rule** stays true whatever the values and the history?" | A universal rule |
| `scenario` | BDD, Specification by Example | "After this **series of actions** on one object, what must be observed?" | One instance and its state |
| `process` | DDD: saga, process manager | "When these **commands and events** flow between several contexts, what must happen, and in which order?" | A conversation over time |
| `measure` | Quantified quality requirements (Planguage) | "**How much**, how fast or how often, measured on a running system, and within which bound?" | A sample of measurements |

`contract`, `scenario` and `process` criteria are all written as **Given / When / Then**. An `invariant` is written as `forall` / `holds`. A `measure` is written as `scale` / `meter` / `threshold`.

In `rac`, a formalism is a module that provides five things: a YAML schema fragment, a type checker, an oracle, a rule to derive obligations, and a generation contract per target.

### 3.1 `contract` — precondition and postcondition of one call

- **What it is.** The contract of an operation in the Design by Contract sense, split into cases. `given` selects the case, `when` names the operation, `then` is the postcondition.
- **What `then` can state.** The returned value (`returns`), the calls received by test doubles (`calls`), what must not change (`unchanged`, the frame condition).
- **Preconditions.** The caller's obligations are declared on the operation (`requires`), not in `given`. A case outside the precondition is never generated.
- **Oracle.** The interpreter evaluates `given` on the input, then computes the expected return value and call list.
- **Obligations.** The examples written in the spec, then cases drawn by the generators (`property`), then inputs found by fuzzing and judged by the oracle.

```yaml
- id: AC-MAP-003
  formalism: contract
  given: "r is Err(e)"
  when: OP-MAP
  then: { calls: { f: [] } }
```

### 3.2 `invariant` — a rule that always holds

- **What it is.** A rule that holds for all values of the quantified variables. `forall` declares the variables, `holds` states the rule.
- **Algebraic invariant.** An equality between two expressions: identity, composition, associativity, round trip (`decode(encode(x)) == x`). Functional programming calls this a law. It relates several calls, where a contract describes only one.
- **State invariant.** A consistency rule of an object, true after any series of operations (`after`). This is the DDD aggregate invariant.
- **Oracle.** The interpreter evaluates `holds` for each draw. For a state invariant, it evaluates it after each step of a generated series of operations, and also compares each return value to the state model.
- **Verification.** Always by property-based testing. Sampling does not demonstrate a universal quantifier: the result is `verified`, not `proven`.

```yaml
- id: AC-MAP-006
  formalism: invariant
  forall: { r: "Result<T,E>", f: "Fn<T,U>", g: "Fn<U,V>" }
  holds: "map(map(r, f), g) == map(r, compose(g, f))"
```

### 3.3 `scenario` — a series of actions on a stateful object

- **What it is.** A scenario in the BDD sense: `when` steps (an action) and `then` steps (an observation), played on a single instance.
- **What it relies on.** An abstract state model (`state`), in the MDD sense. Each operation is a transition described by its postcondition on the state (`ensures`) and its return value (`returns`).
- **When to use it.** Builders, caches, state machines, any object whose answer depends on previous calls.
- **Oracle.** The interpreter advances the state model step by step and compares each actual return value to the model's. This is model-based testing. A capture (`capture`) lets a later step observe a value returned earlier.
- **Obligations.** Written scenarios are examples. Random exploration goes through a state invariant (§3.2).

```yaml
- id: AC-BUILD-002
  formalism: scenario
  steps:
    - { when: OP-BUILD, capture: first }
    - { when: OP-ADD-SECTION, with: "Examples" }
    - { then: "first == Ok(Document('Guide', ['Introduction']))" }
```

### 3.4 `process` — commands and events between contexts

- **What it is.** A business process in the DDD sense (saga, process manager): bounded contexts exchanging commands and domain events.
- **Shape.** `given` sets the initial state, `when` delivers events, `within` sets the time window, `then` carries the assertions on the observed event stream.
- **What `then` can state.** A number of committed effects (`effect`, for idempotence), a causal order (`before` / `after`), an occurrence within the deadline (`eventually`, a liveness property), an absence (`never`, a safety property).
- **When to use it.** Sagas, message queues, recovery after failure, idempotence.
- **Oracle.** There is no expected value to compute: a checker evaluates the assertions on the stream recorded by a deterministic simulator with a virtual clock.
- **Obligations.** The written scenario, then variations of scheduling, duplicates and delays (`property`).

```yaml
- id: AC-COMP-001
  formalism: process
  when: [{ event: PaymentRejected, orderId: O42, copies: 2 }]
  within: PT30S
  then: [{ effect: stock.release, committedCount: 1 }]
```

### 3.5 `measure` — a quantity and its bound

- **What it is.** A quantified quality requirement made checkable: what is measured (`scale`), how (`meter`), which number is kept (`statistic`), and the bound that fails the gate (`threshold`). The vocabulary is that of Planguage.
- **The workload is another criterion.** `meter.exercise` names a `contract`, `scenario` or `process` criterion. Its generated test is the workload, replayed on a real clock. Nothing is written twice, and the behaviour that is measured is one whose correctness is already verified.
- **The environment is part of the criterion.** A duration measured on a laptop says nothing about the target hardware. `meter.environment` names an environment declared in `rac.yaml`. The evidence carries its fingerprint, and a run anywhere else is `inconclusive`.
- **Oracle.** None computes an expected value. A checker compares the statistic of the samples with the threshold. `goal` is reported and never gates.
- **Obligations.** One `measurement`. It is not reproducible bit for bit, so the evidence keeps the raw samples, and the policy says how many consecutive runs must meet the threshold: three by default.
- **Logical time is not measured time.** "Within 30 seconds" under a virtual clock is a `process` criterion: it checks an order of events and a deadline of the model. "Within 500 milliseconds in 99% of cases" is a `measure`.

```yaml
- id: AC-COMP-003
  formalism: measure
  scale: { quantity: duration, unit: ms }
  meter: { exercise: AC-COMP-001, from: PaymentRejected, to: StockReleased, samples: 2000, environment: reference }
  statistic: p99
  threshold: { max: 500 }
```

```yaml
# rac.yaml — excerpt
environments:
  reference:
    hardware: "8 vCPU, 16 GiB, NVMe"
    runtime: "Release build, server garbage collector"
    load: "In-memory bus, no other workload"
```

A measure is worth what its environment is worth. On the in-memory simulator it bounds the saga's own logic, not the broker and not the network. Measures on the real services come after the foundation (§16).

### 3.6 The `language` section — the spec's ubiquitous language

Each spec declares in `language` everything its criteria are allowed to name. It is its ubiquitous language in the DDD sense. A missing term is a validation error.

| Key | What it declares | Original term | Formalisms | Example |
| --- | --- | --- | --- | --- |
| `types` | Data types without identity: variants, records, enumerations, generic parameters | Value Object (DDD) | All | `"Result<T,E>": { variants: { Ok: T, Err: E } }` |
| `operations` | Callable operations: identifier, name, signature, preconditions (`requires`). With a state model: postcondition (`ensures`) and return value (`returns`) | Operation, pre and postcondition (Design by Contract) | `contract`, `invariant`, `scenario` | `OP-MAP`, `OP-BUILD` |
| `preconditions` | The caller's obligations, with the mechanism that guarantees them during tests | Precondition (Design by Contract) | All | `PRE-PURE-CALLBACK` |
| `generators` | Concrete types substituted for generic parameters to draw cases | Generator (property-based testing) | `contract`, `invariant`, `scenario` | `T: [Int32, String]` |
| `state` | Abstract state model of an instance: fields, types, initial values | State model (MDD), aggregate state (DDD) | `scenario`, `invariant` | `title: { type: "Option<String>", initial: "None" }` |
| `contexts` | Autonomous actors exchanging messages | Bounded Context (DDD) | `process` | `[orders, stock, payment]` |
| `commands` | Requests addressed to a context | Command (DDD) | `process` | `ReleaseStock: { to: stock }` |
| `events` | Facts published by a context | Domain Event (DDD) | `process` | `PaymentRejected: { from: payment }` |
| `correlation` | Field that relates the messages of one conversation | Correlation Identifier (integration patterns) | `process` | `orderId` |
| `effects` | Observable business state changes in a context, and the command that triggers them | Side effect | `process` | `stock.release` |

Predefined types of the expression language: `Bool`, `Int32`, `String`, `List<T>`, `Option<T>`, `Fn<A,B>`, `Duration`.

### 3.7 Common rules

- **A single expression language** for `given`, `then`, `holds`, `ensures` and `returns`: operation calls, variant constructors, matching (`is`), equality, logical operators, state before and after (`x'`). `rac` parses it with positions, so the editor can diagnose it.
- **Test doubles.** A parameter of type `Fn<A,B>` is given to the code under test as a tabulated *stub* `{input → output}`, computed by the oracle for the case. The kit wraps it in a *spy* that records calls and rejects an argument outside the table. No function has to be rewritten per language.
- **Escape hatch.** A criterion out of reach declares `formalism: manual` and names a reviewed native checker. These criteria are counted and published separately. Their number is the indicator that triggers adding a construct.

## 4. Projects and dependency direction

Rule: **the deliverable does not know it is specified.**

```mermaid
flowchart LR
    R[Acme.Result.Requirements] -->|references| I[Acme.Result, the deliverable]
    T[Acme.Result.AcceptanceTests and Acme.Result.UnitTests] -->|reference| I
    T -->|reference| R
    E[Acme.Result.Evidence] -->|references| T
    E -->|references| R
    R -->|references| A[Rac.Abstractions]
    T -->|reference| K[Rac.Testing]
```

| Project | Content | References | Referenced by |
| --- | --- | --- | --- |
| Deliverable (`Acme.Result`) | The shipped code, with no RaC attribute or import | Its business dependencies only | Requirements, tests |
| Requirements (`Acme.Result.Requirements`) | Generated REQ, FEAT, AC types, and `implementedBy` bindings | Deliverable, `Rac.Abstractions` | Tests, evidence |
| Acceptance tests (`Acme.Result.AcceptanceTests`) | Generated adapter and acceptance tests | Deliverable, requirements, `Rac.Testing` | Evidence |
| Unit tests (`Acme.Result.UnitTests`) | Hand-written unit tests | Deliverable, requirements, `Rac.Testing` | Evidence |
| Evidence (`Acme.Result.Evidence`) | Evidence types generated after measurement | Requirements, acceptance tests, unit tests | Nobody |

Anti-cycle rules, checked by `rac trace`:

1. The deliverable references no RaC package or project (RAC206).
2. The kits (`Rac.Abstractions`, `Rac.Testing`) reference no spec and no deliverable.
3. Nobody references an evidence project. It is compiled after measurement and never enters the measured binary.
4. Between specs, dependencies follow `imports` and stay parallel: `Acme.Builder` → `Acme.Result`, and `Acme.Builder.Requirements` → `Acme.Builder` and `Acme.Result.Requirements`. A circular import between specs is rejected at validation (RAC112), so no project cycle can follow from it (RAC207).
5. For RaC described in RaC: `Rac.Requirements` → `rac`. The `rac` tool reads attributes by metadata name and references neither `Rac.Abstractions` nor `Rac.Requirements`.

Consequence: since nothing in the deliverable points to its criteria, the RaC extension displays them above each symbol (§9).

The same split applies to npm packages and Rust crates (§8).

## 5. The three patterns: spec, IR, implementation

Same spec skeleton for all three: `spec`, `version`, `uses`, `imports`, `language`, `requirements`, `features` → `criteria`. Implementations are shown in C#. The TypeScript and Rust equivalents of Result are in §8.

### 5.1 Result — `contract` and `invariant`

#### Spec (Result)

```yaml
# specs/result/result.rac.yaml
spec: RESULT
version: "0.1.0"
style: simple
uses: [contract, invariant]

language:
  types:
    "Result<T,E>": { variants: { Ok: T, Err: E } }
  operations:
    - id: OP-MAP
      name: map
      signature: "(r: Result<T,E>, f: Fn<T,U>) -> Result<U,E>"
      requires: [PRE-PURE-CALLBACK, PRE-NO-NULL]
  preconditions:
    - id: PRE-PURE-CALLBACK
      statement: "f is total and deterministic on the exercised values"
      enforcedBy: tabulated-stub
    - id: PRE-NO-NULL
      statement: "No null value in the inputs or in the outputs of f"
      enforcedBy: generators
  generators:
    T: [Int32, String]
    U: [Int32, String]
    E: [String, Int32]

requirements:
  - id: REQ-001
    statement: "A business error is a value: no operation loses it, replaces it or transforms it implicitly."
    rationale: "The caller must be able to handle every error without exceptions or sentinel values."
  - id: REQ-002
    statement: "An operation has no observable effect other than its return value and the function calls it documents."

features:
  - id: FEAT-MAP
    title: "Transform the success value"
    satisfies: [REQ-001, REQ-002]
    operations: [OP-MAP]
    criteria:
      - id: AC-MAP-001
        formalism: contract
        given: "r is Ok(x)"
        when: OP-MAP
        then: { returns: "Ok(f(x))" }
        examples:
          - id: EX-MAP-001
            given: { r: "Ok(21)", f: { stub: { 21: 42 } } }
            then: { returns: "Ok(42)" }
      - id: AC-MAP-002
        formalism: contract
        given: "r is Err(e)"
        when: OP-MAP
        then: { returns: "Err(e)" }
      - id: AC-MAP-003
        formalism: contract
        given: "r is Err(e)"
        when: OP-MAP
        then: { calls: { f: [] } }
      - id: AC-MAP-004
        formalism: contract
        given: "r is Ok(x)"
        when: OP-MAP
        then: { calls: { f: ["x"] } }
      - id: AC-MAP-005
        formalism: contract
        given: "true"
        when: OP-MAP
        then: { unchanged: [r] }
      - id: AC-MAP-006
        formalism: invariant
        forall: { r: "Result<T,E>", f: "Fn<T,U>", g: "Fn<U,V>" }
        holds: "map(map(r, f), g) == map(r, compose(g, f))"
```

The mapping fixes the expected API in the target. It is the correspondence between the platform-independent model (PIM) and the target code (PSM). It is bootstrapped by a tool (§6, §7 step 3).

```yaml
# specs/result/mappings/csharp.mapping.yaml
target: csharp
spec: RESULT
status: reviewed
projects:
  deliverable: Acme.Result
  requirements: Acme.Result.Requirements
types:
  "Result<T,E>": "Acme.Result.Result<T, E>"
construct:
  Ok:  "Result<{T}, {E}>.Ok({value})"
  Err: "Result<{T}, {E}>.Err({value})"
observe:
  variant: "{r}.IsOk ? Ok : Err"
  Ok:  "{r}.Value"
  Err: "{r}.Error"
operations:
  OP-MAP: "{r}.Map({f})"
```

#### IR (Result)

The IR is the abstract syntax of the model: resolved names, typed expressions, derived obligations.

```yaml
# .rac/ir/RESULT/AC-MAP-003.csharp.yaml — contract
irVersion: 1
id: "RESULT:AC-MAP-003"
feature: "RESULT:FEAT-MAP"
satisfies: ["RESULT:REQ-001", "RESULT:REQ-002"]
formalism: contract
target: csharp
source: { file: "specs/result/result.rac.yaml", pointer: "/features/0/criteria/2" }
requires: ["RESULT:PRE-PURE-CALLBACK", "RESULT:PRE-NO-NULL"]
given: { node: isVariant, input: r, variant: Err, bind: e, type: Bool }
when: "RESULT:OP-MAP"
then:
  node: equals
  left:  { node: callLog, double: f, type: "List<T>" }
  right: { node: literal, value: [], type: "List<T>" }
semanticHash: "sha256:7c1e…"
obligations:
  - { id: "RESULT:AC-MAP-003/csharp/example",  kind: example,  cases: 1 }
  - { id: "RESULT:AC-MAP-003/csharp/property", kind: property, cases: 200, seed: 42 }
```

```yaml
# .rac/ir/RESULT/AC-MAP-006.csharp.yaml — algebraic invariant
irVersion: 1
id: "RESULT:AC-MAP-006"
feature: "RESULT:FEAT-MAP"
formalism: invariant
target: csharp
forall:
  - { name: r, type: "Result<T,E>" }
  - { name: f, type: "Fn<T,U>" }
  - { name: g, type: "Fn<U,V>" }
holds:
  node: equals
  left:
    node: call
    operation: "RESULT:OP-MAP"
    args:
      - { node: call, operation: "RESULT:OP-MAP", args: [{ node: var, name: r }, { node: var, name: f }] }
      - { node: var, name: g }
  right:
    node: call
    operation: "RESULT:OP-MAP"
    args:
      - { node: var, name: r }
      - { node: compose, outer: g, inner: f }
  type: Bool
obligations:
  - { id: "RESULT:AC-MAP-006/csharp/property", kind: property, cases: 200, seed: 42 }
```

#### Implementation (Result) — the deliverable, with no trace of RaC

```csharp
// targets/csharp/Acme.Result/Result.cs
namespace Acme.Result;

public readonly record struct Result<T, E>
{
    private readonly T? _value;
    private readonly E? _error;

    private Result(bool isOk, T? value, E? error) { IsOk = isOk; _value = value; _error = error; }

    public bool IsOk { get; }
    public T Value => IsOk ? _value! : throw new InvalidOperationException("Err has no value.");
    public E Error => !IsOk ? _error! : throw new InvalidOperationException("Ok has no error.");

    public static Result<T, E> Ok(T value) => new(true, value, default);
    public static Result<T, E> Err(E error) => new(false, default, error);

    public Result<U, E> Map<U>(Func<T, U> f) =>
        IsOk ? Result<U, E>.Ok(f(_value!)) : Result<U, E>.Err(_error!);
}
```

#### Bindings (Result) — in the requirements project, which references the deliverable

```csharp
// targets/csharp/Acme.Result.Requirements/Bindings/Map.cs — scaffolded, then owned by the implementer
using Acme.Result;
using Acme.Specs.Result;

[assembly: ImplementedBy<AC_MAP_001>(typeof(Result<,>), nameof(Result<int, string>.Map))]
[assembly: ImplementedBy<AC_MAP_002>(typeof(Result<,>), nameof(Result<int, string>.Map))]
[assembly: ImplementedBy<AC_MAP_003>(typeof(Result<,>), nameof(Result<int, string>.Map))]
[assembly: ImplementedBy<AC_MAP_004>(typeof(Result<,>), nameof(Result<int, string>.Map))]
[assembly: ImplementedBy<AC_MAP_005>(typeof(Result<,>), nameof(Result<int, string>.Map))]
[assembly: ImplementedBy<AC_MAP_006>(typeof(Result<,>), nameof(Result<int, string>.Map))]
```

An unknown criterion, or a member renamed without updating the binding, does not compile. IDE rename updates `nameof`. `nameof` does not distinguish overloads: an optional third argument gives the parameter types (see Saga), and the RaC extension shows the symbol actually resolved.

### 5.2 Builder — `scenario` and `invariant`

#### Spec (Builder)

```yaml
# specs/builder/builder.rac.yaml
spec: BUILDER
version: "0.1.0"
style: simple
uses: [scenario, invariant]
imports: [RESULT]

language:
  types:
    Document: { record: { title: String, sections: "List<String>" } }
    BuildError: { enum: [MissingTitle] }
  state:
    title: { type: "Option<String>", initial: "None" }
    sections: { type: "List<String>", initial: "[]" }
  operations:
    - id: OP-SET-TITLE
      signature: "(value: String) -> Self"
      ensures: "title' == Some(value) && sections' == sections"
    - id: OP-ADD-SECTION
      signature: "(value: String) -> Self"
      ensures: "sections' == sections ++ [value] && title' == title"
    - id: OP-BUILD
      signature: "() -> RESULT.Result<Document, BuildError>"
      ensures: "title' == title && sections' == sections"
      returns: "title is Some(t) ? Ok(Document(t, sections)) : Err(MissingTitle)"

requirements:
  - id: REQ-001
    statement: "No document is produced in an incomplete state."
  - id: REQ-002
    statement: "A built document is independent of the builder and of documents built afterwards."

features:
  - id: FEAT-BUILD
    title: "Build a document step by step"
    satisfies: [REQ-001, REQ-002]
    operations: [OP-SET-TITLE, OP-ADD-SECTION, OP-BUILD]
    criteria:
      - id: AC-BUILD-001
        formalism: scenario
        steps:
          - { when: OP-BUILD, then: "Err(MissingTitle)" }
          - { when: OP-SET-TITLE, with: "Guide" }
          - { when: OP-BUILD, then: "Ok(Document('Guide', []))" }
      - id: AC-BUILD-002
        formalism: scenario
        steps:
          - { when: OP-SET-TITLE, with: "Guide" }
          - { when: OP-ADD-SECTION, with: "Introduction" }
          - { when: OP-BUILD, capture: first }
          - { when: OP-ADD-SECTION, with: "Examples" }
          - { when: OP-BUILD, then: "Ok(Document('Guide', ['Introduction', 'Examples']))" }
          - { then: "first == Ok(Document('Guide', ['Introduction']))" }
      - id: AC-BUILD-003
        formalism: invariant
        forall: { history: "Sequence<Operation>" }
        after: history
        holds: "build() is Ok(d) implies title == Some(d.title)"
```

Hand-written `then` values are examples: the oracle recomputes them from `ensures` and `returns`, and any divergence blocks compilation (RAC104). `AC-BUILD-003` is a state invariant: it is checked after each step of generated series of operations.

#### IR (Builder)

```yaml
# .rac/ir/BUILDER/AC-BUILD-002.csharp.yaml — scenario
irVersion: 1
id: "BUILDER:AC-BUILD-002"
feature: "BUILDER:FEAT-BUILD"
satisfies: ["BUILDER:REQ-001", "BUILDER:REQ-002"]
formalism: scenario
target: csharp
state:
  - { name: title,    type: "Option<String>", initial: { variant: None } }
  - { name: sections, type: "List<String>",   initial: [] }
steps:
  - index: 0
    when: "BUILDER:OP-SET-TITLE"
    args: ["Guide"]
    modelAfter: { title: { variant: Some, value: "Guide" }, sections: [] }
  - index: 1
    when: "BUILDER:OP-ADD-SECTION"
    args: ["Introduction"]
    modelAfter: { title: { variant: Some, value: "Guide" }, sections: ["Introduction"] }
  - index: 2
    when: "BUILDER:OP-BUILD"
    capture: first
    then: { variant: Ok, value: { title: "Guide", sections: ["Introduction"] } }
    thenOrigin: model
  - index: 3
    when: "BUILDER:OP-ADD-SECTION"
    args: ["Examples"]
    modelAfter: { title: { variant: Some, value: "Guide" }, sections: ["Introduction", "Examples"] }
  - index: 4
    when: "BUILDER:OP-BUILD"
    then: { variant: Ok, value: { title: "Guide", sections: ["Introduction", "Examples"] } }
    thenOrigin: example-checked-against-model
  - index: 5
    observe: first
    then: { variant: Ok, value: { title: "Guide", sections: ["Introduction"] } }
    thenOrigin: model-at-step-2
semanticHash: "sha256:b20f…"
obligations:
  - { id: "BUILDER:AC-BUILD-002/csharp/example", kind: example, cases: 1 }
```

Step 5 compares the actual product captured at step 2 with the value the model had *at that time*. This is what makes a shared list visible.

```yaml
# .rac/ir/BUILDER/AC-BUILD-003.csharp.yaml — state invariant
irVersion: 1
id: "BUILDER:AC-BUILD-003"
feature: "BUILDER:FEAT-BUILD"
formalism: invariant
target: csharp
forall:
  - name: history
    type: "Sequence<Operation>"
    operations: ["BUILDER:OP-SET-TITLE", "BUILDER:OP-ADD-SECTION", "BUILDER:OP-BUILD"]
    maxLength: 12
after: history
holds:
  node: implies
  left:  { node: isVariant, input: { node: call, operation: "BUILDER:OP-BUILD" }, variant: Ok, bind: d }
  right:
    node: equals
    left:  { node: state, name: title }
    right: { node: variant, name: Some, value: { node: field, of: d, name: title } }
  type: Bool
alsoChecks: model-conformance
obligations:
  - { id: "BUILDER:AC-BUILD-003/csharp/property", kind: property, cases: 200, seed: 42 }
```

#### Implementation (Builder) — the deliverable

```csharp
// targets/csharp/Acme.Builder/DocumentBuilder.cs
namespace Acme.Builder;

public sealed record Document(string Title, ImmutableArray<string> Sections);
public enum BuildError { MissingTitle }

public sealed class DocumentBuilder
{
    private string? _title;
    private readonly List<string> _sections = new();

    public DocumentBuilder SetTitle(string value) { _title = value; return this; }

    public DocumentBuilder AddSection(string value) { _sections.Add(value); return this; }

    public Result<Document, BuildError> Build() =>
        _title is null
            ? Result<Document, BuildError>.Err(BuildError.MissingTitle)
            : Result<Document, BuildError>.Ok(new Document(_title, _sections.ToImmutableArray()));
}
```

#### Bindings (Builder)

```csharp
// targets/csharp/Acme.Builder.Requirements/Bindings/Build.cs
[assembly: ImplementedBy<AC_BUILD_001>(typeof(DocumentBuilder), nameof(DocumentBuilder.SetTitle))]
[assembly: ImplementedBy<AC_BUILD_001>(typeof(DocumentBuilder), nameof(DocumentBuilder.Build))]
[assembly: ImplementedBy<AC_BUILD_002>(typeof(DocumentBuilder), nameof(DocumentBuilder.AddSection))]
[assembly: ImplementedBy<AC_BUILD_002>(typeof(DocumentBuilder), nameof(DocumentBuilder.Build))]
[assembly: ImplementedBy<AC_BUILD_003>(typeof(DocumentBuilder))]
```

#### Generated acceptance test (Builder)

```csharp
// targets/csharp/Acme.Builder.AcceptanceTests/BuildAcceptanceTests.g.cs
[Fact, Verifies<AC_BUILD_002>]
public void AC_BUILD_002()
{
    var c = RacCorpus.Load("BUILDER:AC-BUILD-002/example");
    var b = BuilderAdapter.New();

    BuilderAdapter.SetTitle(b, "Guide");
    BuilderAdapter.AddSection(b, "Introduction");
    var first = BuilderAdapter.Build(b);                 // actual reference, not a copy
    BuilderAdapter.AddSection(b, "Examples");
    var second = BuilderAdapter.Build(b);

    c.Expect.Step(4, BuilderAdapter.Encode(second));
    c.Expect.Step(5, BuilderAdapter.Encode(first));
}
```

**Reference defect**: replace `_sections.ToImmutableArray()` with a shared `_sections`. Step 5 fails on `AC-BUILD-002`, and on no other criterion.

### 5.3 Saga — `process`

#### Spec (Saga)

This spec is written as a product team would write it, in the `industrial` style and at assurance `high`. Every requirement has an origin, a rationale and a verification method. It shows a refinement, a derivation, a planned requirement, a dependency between features, a feature behind a release toggle, a quantified requirement verified by a measure, and a constraint met by a design decision and verified by an inspection.

```yaml
# specs/saga/saga.rac.yaml
spec: SAGA
version: "0.2.0"
title: "Order fulfilment: reservation, payment, compensation"
style: industrial
assurance: high
uses: [process, measure]

language:
  contexts: [orders, stock, payment]
  correlation: orderId
  commands:
    ReserveStock:    { to: stock,   fields: [orderId] }
    RequestPayment:  { to: payment, fields: [orderId, attempt] }
    ReleaseStock:    { to: stock,   fields: [orderId] }
  events:
    OrderPlaced:     { from: orders,  fields: [eventId, orderId] }
    StockReserved:   { from: stock,   fields: [eventId, orderId] }
    PaymentRejected: { from: payment, fields: [eventId, orderId] }
    StockReleased:   { from: stock,   fields: [eventId, orderId] }
    OrderCancelled:  { from: orders,  fields: [orderId] }
    OrderConfirmed:  { from: orders,  fields: [orderId] }
  effects:
    stock.reserve:   { in: stock,   causedBy: ReserveStock }
    stock.release:   { in: stock,   causedBy: ReleaseStock }
    payment.attempt: { in: payment, causedBy: RequestPayment }

requirements:
  - id: REQ-001
    statement: "The system shall hold no stock reservation for an order that is not paid."
    level: system
    kind: functional
    priority: must
    risk: high
    rationale: "Stock held by dead orders cannot be sold. During a sales peak, each blocked unit is a lost sale."
    verification: test
    source: [{ kind: stakeholder, ref: "Inventory operations" }]
    owner: order-fulfilment
  - id: REQ-002
    statement: "The system shall produce a single business effect for a message delivered several times."
    level: system
    kind: quality
    quality: reliability
    priority: must
    rationale: "The message broker guarantees at-least-once delivery, so duplicates are normal operation, not an error."
    verification: test
    source: [{ kind: decision, ref: "ADR-007 At-least-once messaging" }]
  - id: REQ-003
    statement: "When a payment is definitively rejected, the system shall release the stock reserved for the order within 30 seconds."
    level: software
    kind: functional
    priority: must
    rationale: "After 30 seconds the storefront shows the item as unavailable to other buyers."
    verification: test
    refines: [REQ-001]
  - id: REQ-004
    statement: "If the payment provider gives no answer within 2 minutes, then the system shall cancel the order and release its stock."
    level: software
    kind: functional
    priority: should
    lifecycle: proposed
    rationale: "A silent provider must not hold stock for ever."
    verification: test
    refines: [REQ-001]
  - id: REQ-005
    statement: "The system shall request payment at most once per attempt, whatever the number of deliveries."
    level: software
    kind: functional
    priority: must
    risk: high
    rationale: "A duplicated payment request charges the customer twice."
    verification: test
    derivedFrom: [REQ-002]
    source: [{ kind: incident, ref: "INC-2231 Customer charged twice" }]
  - id: REQ-006
    statement: "Where payment retry is enabled, the system shall retry a rejected payment once before it cancels the order."
    level: software
    kind: functional
    priority: could
    rationale: "Some card rejections are transient and succeed on a second attempt."
    verification: test
    source: [{ kind: stakeholder, ref: "Payments product" }]
  - id: REQ-007
    statement: "When an order is placed, the system shall reserve its stock."
    level: software
    kind: functional
    priority: must
    rationale: "An order that is paid must be deliverable."
    verification: test
    source: [{ kind: stakeholder, ref: "Order management" }]
  - id: REQ-008
    statement: "When stock is reserved for an order, the system shall request payment."
    level: software
    kind: functional
    priority: must
    rationale: "Payment is asked only for goods that are set aside."
    verification: test
    source: [{ kind: stakeholder, ref: "Order management" }]
  - id: REQ-009
    statement: "When a payment is definitively rejected, the system shall publish the stock release within 500 milliseconds in 99% of cases."
    level: software
    kind: quality
    quality: performance
    priority: should
    rationale: "The contract with the storefront gives it fresh stock levels within one second."
    verification: test
    source: [{ kind: contract, ref: "Storefront SLA, clause 4.2" }]
  - id: REQ-010
    statement: "The system shall store no payment card data."
    level: system
    kind: constraint
    priority: must
    risk: high
    rationale: "Card data stays in the payment context, the only one audited for it."
    verification: inspection
    source: [{ kind: decision, ref: "ADR-011 Card data stays in the payment context" }]

artefacts:
  - id: ART-ORDER-DATA-MODEL
    kind: design
    title: "Data model of the order context"
    ref: "docs/design/order-data-model.md"
    satisfies: [REQ-010]
  - id: ART-CARD-DATA-INSPECTION
    kind: inspection
    title: "Inspection of the stored fields and of the messages"
    ref: "docs/reviews/2026-11-card-data-inspection.md"
    verifies: [REQ-010]

features:
  - id: FEAT-RESERVATION
    title: "Reserve stock, then request payment"
    satisfies: [REQ-007, REQ-008, REQ-005]
    criteria:
      - id: AC-RES-001
        formalism: process
        given: { orderId: O42 }
        when:
          - { event: OrderPlaced, eventId: E1, orderId: O42, copies: 2 }
        within: PT30S
        then:
          - { effect: stock.reserve, committedCount: 1 }
      - id: AC-RES-002
        formalism: process
        given: { orderId: O42, reservation: active }
        when:
          - { event: StockReserved, eventId: E2, orderId: O42, copies: 2 }
        within: PT30S
        then:
          - { effect: payment.attempt, committedCount: 1 }

  - id: FEAT-COMPENSATION
    title: "Compensate the reservation after a payment rejection"
    satisfies: [REQ-003, REQ-002, REQ-009]
    requires: [FEAT-RESERVATION]
    criteria:
      - id: AC-COMP-001
        formalism: process
        where: { FEAT-PAYMENT-RETRY: disabled }
        clock: virtual
        given: { orderId: O42, reservation: active }
        when:
          - { event: PaymentRejected, eventId: E7, orderId: O42, copies: 2 }
        within: PT30S
        then:
          - { effect: stock.release, committedCount: 1 }
          - { before: StockReleased, after: OrderCancelled }
          - { eventually: OrderCancelled }
          - { never: OrderConfirmed }
      - id: AC-COMP-002
        formalism: process
        where: { FEAT-PAYMENT-RETRY: enabled }
        given: { orderId: O42, reservation: active }
        when:
          - { event: PaymentRejected, eventId: E7, orderId: O42 }
          - { event: PaymentRejected, eventId: E8, orderId: O42 }
        within: PT30S
        then:
          - { effect: payment.attempt, committedCount: 1 }
          - { effect: stock.release, committedCount: 1 }
          - { eventually: OrderCancelled }
      - id: AC-COMP-003
        formalism: measure
        where: { FEAT-PAYMENT-RETRY: disabled }
        scale: { quantity: duration, unit: ms }
        meter:
          exercise: AC-COMP-001
          from: PaymentRejected
          to: StockReleased
          samples: 2000
          warmup: 200
          environment: reference
        statistic: p99
        threshold: { max: 500 }
        goal: { max: 200 }

  - id: FEAT-PAYMENT-RETRY
    title: "Retry a rejected payment once"
    satisfies: [REQ-006]
    requires: [FEAT-COMPENSATION]
    since: "0.2.0"
    owner: payments
    toggle:
      key: payment-retry
      kind: release
      default: disabled
      decided: runtime
      expires: "2027-03-31"
    criteria:
      - id: AC-RETRY-001
        formalism: process
        given: { orderId: O42, reservation: active }
        when:
          - { event: PaymentRejected, eventId: E7, orderId: O42, copies: 2 }
        within: PT30S
        then:
          - { effect: payment.attempt, committedCount: 1 }
          - { never: StockReleased }
          - { never: OrderCancelled }
```

What the relations say:

- `REQ-001` has no feature of its own. It is satisfied when `REQ-003` is, because `REQ-003` refines it. `REQ-004` also refines it but is only `proposed`: it is reported and does not block.
- `REQ-005` is derived from `REQ-002`: it applies the general rule on duplicates to the one effect that costs a customer money. If `REQ-002` changes, `REQ-005` goes back to approval.
- `FEAT-COMPENSATION` requires `FEAT-RESERVATION`: there is nothing to compensate without a reservation. `rac next` schedules the reservation first.
- `FEAT-PAYMENT-RETRY` changes what a first rejection does. `AC-COMP-001` therefore holds only where the retry is disabled, and `AC-COMP-002` states the compensation where it is enabled.
- `REQ-009` puts a number on the delay. `AC-COMP-003` measures it by replaying `AC-COMP-001` on a real clock, on the `reference` environment.
- `REQ-010` is met by a design decision and verified by an inspection: two artefacts, no code and no test.
- Every requirement reaches a source: `REQ-003` and `REQ-004` through `REQ-001`, the others directly.

`rac render --diagram` gives the requirement view as a SysML-style diagram.

```mermaid
requirementDiagram

    functionalRequirement REQ_001 {
        id: "REQ-001"
        text: "No stock reservation for an order that is not paid"
        risk: high
        verifymethod: test
    }
    functionalRequirement REQ_003 {
        id: "REQ-003"
        text: "Payment rejected: stock released within 30 seconds"
        risk: medium
        verifymethod: test
    }
    requirement REQ_002 {
        id: "REQ-002"
        text: "A message delivered several times has a single effect"
        risk: medium
        verifymethod: test
    }
    functionalRequirement REQ_005 {
        id: "REQ-005"
        text: "Payment asked at most once per attempt"
        risk: high
        verifymethod: test
    }
    performanceRequirement REQ_009 {
        id: "REQ-009"
        text: "Stock release published within 500 ms in 99 percent of cases"
        risk: medium
        verifymethod: test
    }
    designConstraint REQ_010 {
        id: "REQ-010"
        text: "No payment card data stored"
        risk: high
        verifymethod: inspection
    }
    element ART_ORDER_DATA_MODEL {
        type: "design"
        docref: "docs/design/order-data-model.md"
    }
    element ART_CARD_DATA_INSPECTION {
        type: "inspection record"
        docref: "docs/reviews/2026-11-card-data-inspection.md"
    }
    element FEAT_COMPENSATION {
        type: "feature"
    }
    element FEAT_RESERVATION {
        type: "feature"
    }
    element AC_COMP_001 {
        type: "criterion"
    }

    REQ_003 - refines -> REQ_001
    REQ_005 - derives -> REQ_002
    FEAT_COMPENSATION - satisfies -> REQ_003
    FEAT_COMPENSATION - satisfies -> REQ_002
    FEAT_RESERVATION - satisfies -> REQ_005
    FEAT_COMPENSATION - satisfies -> REQ_009
    AC_COMP_001 - verifies -> REQ_003
    ART_ORDER_DATA_MODEL - satisfies -> REQ_010
    ART_CARD_DATA_INSPECTION - verifies -> REQ_010
```

#### IR (Saga)

```yaml
# .rac/ir/SAGA/AC-COMP-001.csharp.yaml — process
irVersion: 1
id: "SAGA:AC-COMP-001"
feature: "SAGA:FEAT-COMPENSATION"
satisfies: ["SAGA:REQ-003", "SAGA:REQ-002", "SAGA:REQ-009"]
where: { "SAGA:FEAT-PAYMENT-RETRY": disabled }
formalism: process
target: csharp
clock: { kind: virtual, within: PT30S }
correlation: { key: orderId, value: "O42" }
given:
  - { context: stock, state: { reservation: active }, orderId: "O42" }
when:
  - { at: PT0S, event: "SAGA:PaymentRejected", to: orders, fields: { eventId: "E7", orderId: "O42" } }
  - { at: PT0S, duplicateOf: 0 }
then:
  - node: countEquals
    select: { effect: "stock.release", committed: true, orderId: "O42" }
    value: 1
  - node: precedes
    first: { event: "SAGA:StockReleased", orderId: "O42" }
    then:  { event: "SAGA:OrderCancelled", orderId: "O42" }
    order: causal
  - node: eventually
    select: { event: "SAGA:OrderCancelled", orderId: "O42" }
    within: PT30S
  - node: never
    select: { event: "SAGA:OrderConfirmed", orderId: "O42" }
    during: PT30S
semanticHash: "sha256:e9d4…"
obligations:
  - { id: "SAGA:AC-COMP-001/csharp/example",  kind: example,  cases: 1 }
  - { id: "SAGA:AC-COMP-001/csharp/property", kind: property, cases: 200, vary: [deliveryOrder, duplicates, delays] }
```

The four assertion nodes (`countEquals`, `precedes`, `eventually`, `never`) belong to the `process` formalism, not to the Saga spec. Another spec with commands and events reuses them.

#### Implementation (Saga) — the deliverable

```csharp
// targets/csharp/Acme.Orders/OrderSaga.cs
namespace Acme.Orders;

public sealed class OrderSaga(IMessageBus bus, IProcessedEvents processed)
{
    public async Task Handle(PaymentRejected e)
    {
        if (!await processed.TryBeginAsync(e.EventId)) return;        // duplicate: no second effect
        await bus.SendAsync(new ReleaseStock(e.OrderId), idempotencyKey: e.OrderId);
    }

    public Task Handle(StockReleased e) =>
        bus.PublishAsync(new OrderCancelled(e.OrderId));
}
```

`IMessageBus` and `IProcessedEvents` are interfaces of the deliverable. The kit's simulator, a *fake*, implements them in the acceptance test project, so the deliverable still depends on nothing.

#### Bindings (Saga)

```csharp
// targets/csharp/Acme.Orders.Requirements/Bindings/Compensation.cs
[assembly: ImplementedBy<AC_COMP_001>(typeof(OrderSaga), nameof(OrderSaga.Handle), typeof(PaymentRejected))]
[assembly: ImplementedBy<AC_COMP_001>(typeof(OrderSaga), nameof(OrderSaga.Handle), typeof(StockReleased))]
```

#### Generated acceptance test (Saga)

```csharp
// targets/csharp/Acme.Orders.AcceptanceTests/CompensationAcceptanceTests.g.cs
[Fact, Verifies<AC_COMP_001>]
public async Task AC_COMP_001()
{
    var sim = SagaAdapter.NewSimulation(VirtualClock.Start());
    sim.Given(orderId: "O42", reservation: "active");
    sim.When(new PaymentRejected(EventId: "E7", OrderId: "O42"), copies: 2);

    var stream = await sim.RunWithinAsync(TimeSpan.FromSeconds(30));

    stream.Then.Effect("stock.release", committedCount: 1);
    stream.Then.Before<StockReleased, OrderCancelled>();
    stream.Then.Eventually<OrderCancelled>();
    stream.Then.Never<OrderConfirmed>();
}
```

**Reference defect**: remove the `TryBeginAsync` check. The first assertion fails with `committedCount = 2`, and the evidence contains the reduced trace and the scheduling.

Cases to add next: payment accepted, reservation refused, lost reply, restart after release, compensation unavailable, two interleaved orders.

#### Relations, toggle and configurations (Saga)

Generated requirement types carry the relations and the toggle.

```csharp
// targets/csharp/Acme.Orders.Requirements/Saga.g.cs — excerpt
[Requirement("SAGA:REQ-001", Priority = Priority.Must, Risk = Risk.High)]
public sealed class REQ_001 : IRequirement { private REQ_001() { } }

[Requirement("SAGA:REQ-003", Priority = Priority.Must)]
public sealed class REQ_003 : IRequirement, IRefines<REQ_001> { private REQ_003() { } }

[Requirement("SAGA:REQ-005", Priority = Priority.Must, Risk = Risk.High)]
public sealed class REQ_005 : IRequirement, IDerivedFrom<REQ_002> { private REQ_005() { } }

[Feature("SAGA:FEAT-PAYMENT-RETRY")]
[Toggle("payment-retry", ToggleKind.Release, Default = false, Expires = "2027-03-31")]
public sealed class FEAT_PAYMENT_RETRY
    : IFeature, IToggled, ISatisfies<REQ_006>, IRequires<FEAT_COMPENSATION>
{ private FEAT_PAYMENT_RETRY() { } }

[Criterion("SAGA:AC-COMP-001", Formalism = "process", SemanticHash = "sha256:e9d4…")]
public sealed class AC_COMP_001
    : ICriterion<FEAT_COMPENSATION>, IWhereDisabled<FEAT_PAYMENT_RETRY>
{ private AC_COMP_001() { } }

[Criterion("SAGA:AC-COMP-003", Formalism = "measure", SemanticHash = "sha256:a41f…")]
public sealed class AC_COMP_003
    : ICriterion<FEAT_COMPENSATION>, IExercises<AC_COMP_001>, IWhereDisabled<FEAT_PAYMENT_RETRY>
{ private AC_COMP_003() { } }

[Artefact("SAGA:ART-CARD-DATA-INSPECTION", ArtefactKind.Inspection, Ref = "docs/reviews/2026-11-card-data-inspection.md")]
public sealed class ART_CARD_DATA_INSPECTION : IArtefact, IVerifies<REQ_010> { private ART_CARD_DATA_INSPECTION() { } }
```

The deliverable reads the flag through a port of its own. The toggle point is one line, and the decision behind it belongs to the flag provider that production wires in.

```csharp
// targets/csharp/Acme.Orders/IOrderFeatures.cs — a port of the deliverable, no RaC reference
public interface IOrderFeatures { bool PaymentRetry { get; } }

// targets/csharp/Acme.Orders/OrderSaga.cs — once FEAT-PAYMENT-RETRY is implemented
public async Task Handle(PaymentRejected e)
{
    if (!await processed.TryBeginAsync(e.EventId)) return;
    if (features.PaymentRetry && await attempts.TryUseRetryAsync(e.OrderId))     // toggle point
    {
        await bus.SendAsync(new RequestPayment(e.OrderId, Attempt: 2), idempotencyKey: $"{e.OrderId}:2");
        return;
    }
    await bus.SendAsync(new ReleaseStock(e.OrderId), idempotencyKey: e.OrderId);
}
```

The generated acceptance tests run each criterion in the configurations where it applies.

```csharp
// targets/csharp/Acme.Orders.AcceptanceTests/CompensationAcceptanceTests.g.cs — excerpt
[Theory, Verifies<AC_COMP_002>]
[InlineData("payment-retry-flipped")]            // the only verified configuration where the retry is enabled
public async Task AC_COMP_002(string configuration)
{
    var sim = SagaAdapter.NewSimulation(VirtualClock.Start(), Configurations.Get(configuration));
    sim.Given(orderId: "O42", reservation: "active");
    sim.When(new PaymentRejected(EventId: "E7", OrderId: "O42"));
    sim.When(new PaymentRejected(EventId: "E8", OrderId: "O42"));

    var stream = await sim.RunWithinAsync(TimeSpan.FromSeconds(30));

    stream.Then.Effect("payment.attempt", committedCount: 1);
    stream.Then.Effect("stock.release", committedCount: 1);
    stream.Then.Eventually<OrderCancelled>();
}
```

```text
$ rac gate --target csharp --spec SAGA
Assurance        high · coverage from criterion tests, whole deliverable · approval review-21 co-signed
Configurations   production {payment-retry: disabled} · payment-retry-flipped {payment-retry: enabled}
                 fallback is identical to production

                                 production       payment-retry-flipped
SAGA:FEAT-RESERVATION            conformant       conformant
SAGA:FEAT-COMPENSATION           conformant       conformant        requires FEAT-RESERVATION
    AC-COMP-001                  verified         not applicable    where FEAT-PAYMENT-RETRY disabled
    AC-COMP-002                  not applicable   verified          where FEAT-PAYMENT-RETRY enabled
    AC-COMP-003                  verified         not applicable    p99 212 ms, bound 500 ms · 2000 samples · reference · 3 runs
SAGA:FEAT-PAYMENT-RETRY          disabled         conformant        release toggle · expires 2027-03-31
    AC-RETRY-001                 not applicable   verified
    toggle mutant                killed           killed            by AC_COMP_001 · by AC_RETRY_001

Code reached by no criterion test
    OrderSaga.cs:31-34           deactivated      covered           code of FEAT-PAYMENT-RETRY
    OrderSaga.cs:52              defensive        defensive         waiver W-0007, signed · unreachable while AC-RES-001 holds
    unclassified                 0                0

SAGA:ART-ORDER-DATA-MODEL        approved         digest sha256:51c0… · review-21
SAGA:ART-CARD-DATA-INSPECTION    approved         digest sha256:9be2… · review-21

SAGA:REQ-001   satisfied   through REQ-003 (refines) · REQ-004 is proposed, not gated
SAGA:REQ-002   satisfied   via FEAT-COMPENSATION
SAGA:REQ-003   satisfied   via FEAT-COMPENSATION
SAGA:REQ-005   satisfied   via FEAT-RESERVATION · derived from REQ-002
SAGA:REQ-006   satisfied   via FEAT-PAYMENT-RETRY · priority could, reported
SAGA:REQ-007   satisfied   via FEAT-RESERVATION
SAGA:REQ-008   satisfied   via FEAT-RESERVATION
SAGA:REQ-009   satisfied   via FEAT-COMPENSATION · measured
SAGA:REQ-010   satisfied   via ART-ORDER-DATA-MODEL (design) · verified by ART-CARD-DATA-INSPECTION (inspection)
Origins        9 of 9 gated requirements reach a source
Proof resting on records, not on tests: 1 of 9 gated requirements (REQ-010)
Decision: verified   (exit code 0)
```

**Reference defects**: drop the `TryUseRetryAsync` check, and `AC-COMP-002` fails with `payment.attempt = 2`. Read the flag inverted, and `AC-COMP-001` fails in `production`. Make `FEAT-RESERVATION` require `FEAT-PAYMENT-RETRY`, and validation stops on RAC143. Slow the handler by one second, and `AC-COMP-003` fails with its samples. Edit the inspection record, and `REQ-010` is `unvalidated` until its new digest is approved (RAC154). Remove the source of `REQ-007`, and validation stops on RAC150. Add a branch that no criterion test reaches, and the gate blocks on RAC210 until it is classified.

## 6. Transformation chain and tools

### 6.1 One tool per transformation

Every arrow between two artefacts is one `rac` subcommand. Each can be run, tested and replaced on its own. Running `rac generate` or `rac scaffold` without an argument runs all the steps of that family in order.

```mermaid
flowchart TD
    N[Notes and intent] -->|rac scaffold spec| S[result.rac.yaml]
    S -->|rac validate| S
    S -->|rac scaffold mapping| M[target mapping]
    S -->|rac compile| IR[IR per target]
    M -->|rac compile| IR
    IR -->|rac generate requirements| RQ[Requirement types]
    IR -->|rac generate adapter| AD[Adapter]
    IR -->|rac generate corpus| CO[Corpus]
    IR -->|rac generate tests| AT[Acceptance tests]
    M -->|rac scaffold projects| PR[Project files]
    M -->|rac scaffold deliverable| DL[Deliverable skeleton]
    IR -->|rac scaffold bindings| BD[Bindings]
    IR -->|rac scaffold unit-tests| UT[Unit test stubs]
    DL -->|rac trace| TR[trace.yaml]
    BD -->|rac trace| TR
    AT -->|rac run| RP[Tool reports]
    RP -->|rac collect| EV[evidence.yaml]
    EV -->|rac generate evidence| ET[Evidence types]
    EV -->|rac gate| DC[Decision]
    DC -->|rac baseline create| BL[Baseline]
    BL -->|rac export| AP[Audit pack]
```

| # | Transformation | Tool | Input | Output | Kind | Language-specific |
| --- | --- | --- | --- | --- | --- | --- |
| T1 | Intent → spec draft | `rac scaffold spec` | Notes, existing code or docs | `*.rac.yaml` draft | Scaffold, AI-assisted | No |
| T2 | Spec → diagnostics | `rac validate` | Specs, mappings | Diagnostics | Check | No |
| T3 | Spec → mapping draft | `rac scaffold mapping` | Spec, target | `mappings/<target>.mapping.yaml` | Scaffold, conventions then AI | Yes |
| T4 | Spec + mapping → IR | `rac compile` | Specs, mappings | `.rac/ir/**` | Generate | No |
| T5 | IR → requirement types | `rac generate requirements` | IR | REQ, FEAT, AC types | Generate | Yes |
| T6 | IR + mapping → adapter | `rac generate adapter` | IR, mapping | Adapter in the acceptance test project | Generate | Yes |
| T7 | IR → corpus | `rac generate corpus` | IR | `.rac/corpus/**` | Generate | No |
| T8 | IR + corpus → acceptance tests | `rac generate tests` | IR, corpus | Acceptance tests | Generate | Yes |
| T9 | Mapping → project files | `rac scaffold projects` | Mapping | Project files with the dependency direction of §4 | Scaffold | Yes |
| T10 | Mapping → deliverable skeleton | `rac scaffold deliverable` | Mapping, IR | Types and signatures, bodies not implemented | Scaffold, AI-assisted | Yes |
| T11 | IR + mapping → bindings | `rac scaffold bindings` | IR, mapping | `Bindings/**` | Scaffold | Yes |
| T12 | IR → unit test stubs | `rac scaffold unit-tests` | IR | One empty test per criterion | Scaffold, AI-assisted | Yes |
| T13 | Code → graph | `rac trace` | Requirements, deliverable, tests | `trace.yaml` | Generate | Yes (extractor) |
| T14 | Obligations → tool reports | `rac run` | Acceptance tests, corpus | Test, coverage, mutation, fuzz reports | Execute | Yes (runner) |
| T15 | Tool reports → evidence | `rac collect` | Reports | `evidence.yaml` | Generate | Yes (report readers) |
| T16 | Evidence → evidence types | `rac generate evidence` | `evidence.yaml` | Evidence project | Generate | Yes |
| T17 | Evidence → decision | `rac gate` | Evidence, policy, lock file | Decision | Check | No |
| T18 | Decision → baseline | `rac baseline create` | Specs, mappings, policy, lock file, evidence, records | `baselines/<name>.baseline.yaml`, signed | Generate, signed by a human | No |
| T19 | Baseline → audit pack | `rac export` | A baseline | Traceability matrix in both directions, with the evidence: HTML, CSV, ReqIF | Generate | No |

### 6.2 Three kinds of tool: generate, scaffold, assist

| Kind | Behaviour | Who owns the output | Re-run |
| --- | --- | --- | --- |
| **Generate** | Deterministic. Same inputs give the same bytes | `rac`. Read-only, `*.g.*` files | At every build. `--check` fails on drift |
| **Scaffold** | Deterministic bootstrap from conventions. Does its best and lists what it could not decide | The human or the agent, from the first edit | Once. Never overwrites an existing file. `--diff` shows what a fresh scaffold would add after the spec evolves |
| **Assist** | An agent completes what a scaffold produced and resolves the open decisions. By default the agent drives: it called the scaffold tool and carries on. `--assist` is the headless variant, where `rac` launches the agent command configured in `rac.yaml` (§9.7) | Same as scaffold | On demand. The output is a proposal, never accepted automatically |

Rules for AI assistance:

- The agent only ever fills what a scaffold produced, and uses the same tools as a person. No transformation exists only for the agent.
- A **spec** or a **mapping** is protected content whoever typed it: it is a draft until the solution engineer approves its hash with `rac approve` (§11.2). `rac gate` refuses a draft mapping (RAC113) and reports unapproved criteria as `unvalidated`.
- Assisted **deliverable code**, **bindings** and **unit tests** need no special trust: they go through the same acceptance tests and the same gate as hand-written code.
- RaC records what was approved, not who typed it. In an AI-first workflow the agent types almost every line, so authorship tags would say nothing. Decisions and questions are the exception: each records who chose, and why.

### 6.3 Target packs — where language specifics live

Each target is a pack inside `rac` that implements the language-specific tools (T3, T5, T6, T8 to T16). A pack is a set of conventions plus templates. A new language is a new pack, with no change to the kernel or the formalisms.

| Concern | C# pack | TypeScript pack | Rust pack |
| --- | --- | --- | --- |
| Naming | PascalCase members | camelCase functions | snake_case functions |
| Sum type (`variants`) | `readonly record struct` with a flag, or abstract record hierarchy | Discriminated union on `kind` | `enum` |
| Record, enum | `sealed record`, `enum` | `interface`, string union | `struct`, `enum` |
| Operation on a type | Instance method | Free function, subject first | Method taking `self` |
| `Fn<A,B>` | `Func<A, B>` | `(x: A) => B` | `impl FnOnce(A) -> B` |
| `Int32`, `String`, `List<T>`, `Option<T>` | `int`, `string`, `ImmutableArray<T>`, `T?` | `number`, `string`, `readonly T[]`, `T \| undefined` | `i32`, `String`, `Vec<T>`, `Option<T>` |
| Stateful object (`state`) | `sealed class`, private fields | `class`, private fields | `struct`, `&mut self` |
| Process handler | Class with one `Handle` overload per event, ports as interfaces | Class with one handler per event, ports as interfaces | Struct with one method per event, ports as traits |
| Project files | Four `.csproj` | npm workspaces | Cargo workspace |
| Binding form | `[assembly: ImplementedBy<AC>(…)]` | `ImplementedBy<typeof symbol, AC>` | `rac::bind!(AC => witness)` |
| Not-implemented body | `throw new NotImplementedException()` | `throw new Error("not implemented")` | `todo!()` |
| Extractor for `rac trace` | Roslyn | TypeScript compiler API | rust-analyzer semantic index |
| Runners and report readers | xUnit, Coverlet, Stryker.NET, SharpFuzz | Vitest, c8, StrykerJS, Jazzer.js | cargo test, cargo-llvm-cov, cargo-mutants, cargo-fuzz |

Minimum deliverable of a pack: every tool produces at least a compiling skeleton. Anything the conventions cannot decide becomes an explicit open decision in the output, for a human or an agent to resolve.

### 6.4 What a mapping is

A spec names things abstractly: a type `Result<T,E>`, two variants, an operation `map`. It says nothing about what they look like in C#, TypeScript or Rust. The **mapping** is the file, one per spec and per target, that answers that. It contains no behaviour, only correspondences. Earlier versions of this plan called it a profile.

| Section | Question it answers | Example for C# | Used by |
| --- | --- | --- | --- |
| `projects` | Where does the code live? | `deliverable: Acme.Result` | `rac scaffold projects` |
| `types` | What is this spec type called in the target? | `"Result<T,E>": "Acme.Result.Result<T, E>"` | `rac scaffold deliverable`, `rac generate adapter` |
| `construct` | How is a value built from test data? | `Ok: "Result<{T}, {E}>.Ok({value})"` | `rac generate adapter` (decode) |
| `observe` | How is a value read back, to compare it with the expected one? | `variant: "{r}.IsOk ? Ok : Err"` | `rac generate adapter` (encode) |
| `operations` | How is this operation called? | `OP-MAP: "{r}.Map({f})"` | `rac generate adapter`, `rac scaffold deliverable`, `rac scaffold bindings` |
| `decisions` | Which choices did the conventions not settle, and who settled them? | `sum-type-representation` | Approval |

Why it is a file and not only conventions:

- **Idiomatic API per language.** The same operation is an instance method in C#, a free function in TypeScript and a `self` method in Rust. The spec stays identical.
- **Existing code.** A mapping can point at an API that already exists, instead of the skeleton the pack would scaffold.
- **Trust.** The adapter generated from the mapping is the only way the acceptance tests see the deliverable. A wrong `observe` could hide a defect. This is why a mapping is reviewed by a human, protected afterwards, and rejected when it weakens the contract (RAC109).

When the conventions of the pack are accepted as they are, the mapping is entirely produced by `rac scaffold mapping` and only needs to be reviewed.

### 6.5 Agent interface

The agent reaches `rac` in the same way whatever its vendor. RaC calls no model.

| Means | Content | Produced by |
| --- | --- | --- |
| `rac mcp` | A Model Context Protocol server over stdio. One tool per subcommand, each with the JSON Schema of its input and output. Resources: the two schemas, the chain of a node, the last gate | The binary |
| Instruction files | The procedure and the "never" list of the schemas (§6.6), the protected paths and the tool names, in the file each agent reads: `CLAUDE.md`, `AGENTS.md`, `.github/copilot-instructions.md` | `rac init --agents`. Checked for drift with `--check` |
| Server registration | `.mcp.json` for Claude Code, the editor's registration API for VS Code agent mode (§9.6), the agent's own configuration for the others | `rac init --agents`, the extension |
| Permissions | Deny rules for the protected paths and for `rac approve`, where the agent has such settings (`.claude/settings.json` for Claude Code) | `rac init --agents` |

Tools of the server:

| Tool | Subcommand | Answer |
| --- | --- | --- |
| `rac_next` | `rac next` | The state of each feature in the chain, and the next action with the tool to call |
| `rac_schema` | `rac schema` | A schema, or the fragment for one formalism |
| `rac_validate` | `rac validate` | Diagnostics with range, rule and, when one exists, a proposed fix |
| `rac_render` | `rac render` | The spec as prose and Given / When / Then tables, to show the solution engineer |
| `rac_scaffold_spec`, `rac_scaffold_mapping`, `rac_scaffold_code` | `rac scaffold …` | Files written, open decisions |
| `rac_compile`, `rac_generate` | `rac compile`, `rac generate …` | Files written, drift |
| `rac_trace`, `rac_chain` | `rac trace`, `rac chain` | The graph, the chain of a line or of an ID |
| `rac_run`, `rac_collect`, `rac_gate` | `rac run`, `rac collect`, `rac gate` | Reports, evidence, the decision with the failing case |
| `rac_impact` | `rac impact` | Semantic changes since a revision, and what they invalidate |
| `rac_baseline_verify`, `rac_export` | `rac baseline verify`, `rac export` | The decision replayed from a baseline, the traceability matrix |
| `rac_context` | `rac prompt` | Scope, readable and writable paths, rules, last gate (step 15) |

`rac approve`, `rac baseline create` and the approval of a waiver are not tools of the server: they sign, so they belong to a human (§11.2, §11.5).

Every subcommand takes `--format json`. A diagnostic is written for a reader that acts on it: it states the rule, and proposes the fix or the question to ask.

```json
{
  "code": "RAC108",
  "severity": "error",
  "file": "specs/result/result.rac.yaml",
  "range": { "start": [31, 6], "end": [35, 40] },
  "node": "RESULT:FEAT-MAP",
  "message": "OP-MAP takes Result<T,E>: no `returns` criterion covers the variant Err.",
  "rule": "For an operation whose first parameter is a sum type, the `given` of its `returns` criteria cover every variant.",
  "fix": {
    "kind": "add-criterion",
    "proposal": { "id": "AC-MAP-002", "formalism": "contract", "given": "r is Err(e)", "when": "OP-MAP", "then": { "returns": "?" } },
    "ask": "What does map return when r is Err(e)?"
  }
}
```

`rac next` removes the need to know the process of §7.

```yaml
# output of: rac next --target csharp --format yaml
spec: RESULT
target: csharp
features:
  - id: "RESULT:FEAT-MAP"
    state: red                # no-spec | draft | unapproved | scaffolded | red | green | stale
    next:
      tool: rac_context
      args: { target: csharp, feature: "RESULT:FEAT-MAP" }
      why: "5 acceptance tests fail as not implemented. Implement, then call rac_run and rac_gate."
waitingForHuman:
  - "specs/result/mappings/csharp.mapping.yaml is a draft. The solution engineer runs `rac approve`."
```

### 6.6 Schemas: what the agent reads before it writes

Two files describe the formats. They are JSON Schema 2020-12 written in YAML, and they exist in this repository.

| File | Describes |
| --- | --- |
| `meta/rac-spec.schema.yaml` | `*.rac.yaml`: the style and the assurance level, the kernel with its relations, toggles, requirement attributes and artefacts, the `language` section, the five formalisms, `manual`, open `questions` |
| `meta/rac-mapping.schema.yaml` | `*.mapping.yaml`: projects, types, `construct`, `observe`, operations, toggles, decisions |

Each file has four layers, so that one source serves the validator, the editor and the agent.

| Layer | Where | Content | Read by |
| --- | --- | --- | --- |
| Structure | Standard keywords | The keys allowed for each formalism, ID patterns, and conditional requirements such as "a spec that uses `process` declares `contexts`, `events` and `correlation`" or "in the `industrial` style, a requirement has a rationale, an origin and an EARS statement" | Any JSON Schema validator, the YAML language server, the structured-output options of agent command lines |
| Meaning | `description`, `examples` | What each key is for and how to fill it, including the grammar of the expression language | The agent, hover in the editor |
| Procedure | `x-rac-authoring` | Ordered steps with the tool to call, the three styles, the statement patterns, tables to choose a relation and a formalism, a completeness checklist, a "never" list | The agent, the generated instruction files (§6.5) |
| Semantic rules | `x-rac-rules` | The rules a schema cannot express, each with its `rac validate` code | `rac validate`, the `rule` field of diagnostics |

```yaml
# meta/rac-spec.schema.yaml — excerpt of x-rac-authoring
formalismChoice:
  - if: 'The fact is about ONE call — what it returns, which callbacks it calls, what it leaves unchanged.'
    use: contract
  - if: 'The fact is a rule true after ANY series of operations on one object.'
    use: invariant
    note: 'state invariant — `forall` a history, `after`, `holds`'
never:
  - 'Never change a criterion to make a failing test pass. A failing test means the code is wrong, or the spec needs a human decision.'
  - 'Never reuse or renumber an ID. Retire it with `lifecycle: retired` and name the successor with `supersedes`.'
  - 'Never call `rac approve`. It is not exposed to agents, and an approval that no human signed fails the gate (RAC115).'
```

A spec file points at its schema, so any editor with the YAML language server completes and validates it even without the RaC extension.

```yaml
# yaml-language-server: $schema=../../meta/rac-spec.schema.json
spec: RESULT
```

The JSON twins in `meta/*.schema.json` are derived from the YAML sources by `rac schema --format json`.

What has been checked: the three specs of §5, the mappings of §5.1 and §7, the criteria of §3 and the excerpt of §12.1 validate against these schemas, and 58 deliberately invalid variants are rejected. A `business` variant of the Result spec validates too. The check found one defect in this plan: the key `on` of an effect is read as the boolean `true` by YAML 1.1 parsers. It is now `causedBy`, and RAC124 rejects such keys. Not checked: the semantic rules, which need `rac validate`.

**Why JSON Schema for YAML files.** No standard describes the structure of a YAML document. In the YAML specification, a "schema" is a set of tags and the way untagged values are resolved (Failsafe, JSON, Core); it says which scalar is a boolean, not which keys a document may have. Since YAML 1.2 is a superset of JSON, the common practice is to parse the YAML and validate the result with JSON Schema: this is what the YAML language server, OpenAPI and most configuration formats do. The alternatives (Kwalify, Yamale, CUE, and a "YAML Schema" extension of JSON Schema that never left draft) are tied to one tool. JSON Schema cannot see what is specific to YAML, so RaC forbids it in specs: custom tags, anchors and aliases, several documents in one file, collections used as keys (RAC125), duplicate keys (RAC100) and words that YAML 1.1 reads as booleans (RAC124).

## 7. The process, step by step, with an example at each step

Running thread: `RESULT:FEAT-MAP` in C#. The steps are identical for Builder and Saga.

```mermaid
flowchart LR
    A[1 Spec] -->|is checked by| B[2 validate]
    B -->|allows| C[3 scaffold mapping]
    C -->|feeds| D[4 compile]
    D -->|feeds| E[5 generate]
    E -->|is completed by| F[6 scaffold code]
    F -->|gives a red start to| G[7 Implement]
    G -->|is linked by| H[8 Bind]
    H -->|is completed by| I[9 Unit tests]
    I -->|are indexed by| J[10 trace]
    J -->|prepares| K[11 run]
    K -->|produces reports for| L[12 collect]
    L -->|justifies| M[13 gate]
    M -->|is generated as| N[14 Evidence types]
    M -->|sends failures back to| G
```

### Step 1 — Write the spec

Input from the solution engineer: the intent, in prose. The agent drafts the spec (§5.1) from `rac scaffold spec`, following the procedure of the schema (§6.6).

```text
$ rac scaffold spec --id RESULT --from notes/result.md --assist
specs/result/result.rac.yaml   created (draft)
    2 requirements, 1 feature, 5 criteria proposed
    3 open questions written in `questions`:
      - AC-MAP-005: should "unchanged" also cover the callback's captured state?
      - No criterion covers a callback that throws. Intended?
      - Generators: only Int32 and String proposed for T. Enough?
Approval required: a spec is normative only after `rac approve`.
```

This is the headless variant. Called by an agent through `rac_scaffold_spec`, or run without `--assist`, the command writes a template with the sections of the schema and a commented example per formalism, which the agent then fills.

### Step 2 — `rac validate`

Works on a repository that contains only YAML, with no target SDK.

```text
$ rac validate
specs/result/result.rac.yaml(47,25): error RAC101: variable 'd' is unbound in 'Ok(f(d))' (AC-MAP-001)
specs/builder/builder.rac.yaml(49,13): error RAC110: capture 'first' is observed before it is defined (AC-BUILD-002, step 2)
specs/saga/saga.rac.yaml(38,23): error RAC111: event 'PaymentRefused' is not in the ubiquitous language
3 errors. No IR produced.
```

| Code | Example | Handling |
| --- | --- | --- |
| RAC100 | Duplicate YAML key | Error |
| RAC101 | Free variable in an expression | Error |
| RAC102 | Published operation without an AC | Error |
| RAC104 | Spec example contradicted by the contract or the model | Error |
| RAC105 | AC without a feature, or feature without a requirement | Error |
| RAC108 | Variant forgotten in an exhaustive contract | Error |
| RAC109 | Mapping that weakens the common contract | Error |
| RAC110, RAC111 | Unknown capture, command or event | Error |
| RAC112 | Circular import between specs | Error |
| RAC113 | Mapping still in `draft` status | Warning, blocks the gate |
| RAC114 | Open decision not resolved in a mapping | Information, blocks the review |
| RAC120 | `manual` criterion without a reviewed checker | Blocks conformance |
| RAC115 | Approval claimed without a signed entry in the lock file | Error at the gate |
| RAC124 | Key or bare value that YAML 1.1 reads as a boolean: `on`, `off`, `yes`, `no` | Error |
| RAC140 | Cycle in `refines`, `derivedFrom`, `supersedes` or `requires` | Error |
| RAC143 | Feature that requires a feature it excludes, or a feature without a toggle that requires a toggled one | Error |
| RAC145 | Enabled feature with no applicable criterion in a valid configuration | Error |
| RAC146 | Toggle past its `expires` date | Warning, then fails the gate |
| RAC147 | Statement that does not have the shape its style asks | Error in `business` and `industrial`, information in `simple` |
| RAC148 | Requirement verified by analysis, inspection or demonstration, with no artefact of that kind | Error |
| RAC150 | Requirement with no origin | Error in `industrial` |
| RAC151, RAC152 | Assurance lower than a parent's, or `high` outside the `industrial` style | Error |
| RAC154 | Record of an artefact changed since its approval | `stale`, at the gate |
| RAC116 | Co-signature missing where the assurance level asks it | Error at the gate |

The complete list, with the exact rule behind each code, is in the `x-rac-rules` of the schemas (§6.6).

### Step 3 — `rac scaffold mapping`

Transforms a spec into a target mapping. The C# pack applies its conventions (§6.3), does its best, and lists what it could not decide.

```text
$ rac scaffold mapping --spec RESULT --target csharp
specs/result/mappings/csharp.mapping.yaml   created (draft)
    1 type, 2 constructors, 3 observers, 1 operation mapped by convention
    2 open decisions
```

```yaml
# specs/result/mappings/csharp.mapping.yaml — scaffolded, status draft
target: csharp
spec: RESULT
status: draft
projects:
  deliverable: Acme.Result                      # from rac.yaml: rootNamespace + spec name
  requirements: Acme.Result.Requirements
types:
  "Result<T,E>": "Acme.Result.Result<T, E>"     # convention: same name, same generic arity
construct:
  Ok:  "Result<{T}, {E}>.Ok({value})"           # convention: one static factory per variant
  Err: "Result<{T}, {E}>.Err({value})"
observe:
  variant: "{r}.IsOk ? Ok : Err"                # convention: Is<FirstVariant> flag for two variants
  Ok:  "{r}.Value"
  Err: "{r}.Error"
operations:
  OP-MAP: "{r}.Map({f})"                        # convention: first parameter becomes the receiver
decisions:
  - id: sum-type-representation
    question: "How is Result<T,E> represented?"
    options: [record-struct-with-flag, abstract-record-hierarchy]
    chosen: record-struct-with-flag
    by: convention
  - id: payload-accessor-on-wrong-variant
    question: "What does Value do on Err, and Error on Ok?"
    options: [throw-invalid-operation, return-default]
    chosen: null
    by: open
```

The agent resolves the open decisions and justifies them.

```yaml
  - id: payload-accessor-on-wrong-variant
    question: "What does Value do on Err, and Error on Ok?"
    options: [throw-invalid-operation, return-default]
    chosen: throw-invalid-operation
    by: agent
    rationale: "REQ-001 forbids sentinel values, so returning default would hide an error."
```

In VS Code, each decision carries a CodeLens with one action per option and an "Ask the agent" action (§9.4), so the file is rarely edited by hand.

The solution engineer then reviews the file and runs `rac approve`, which sets `status: reviewed` and signs the hash of the file in `requirements.lock.yaml` (§11.2). The mapping becomes protected content.

The same command for the other targets gives a different draft from the same spec.

```yaml
# specs/result/mappings/typescript.mapping.yaml — scaffolded
types:
  "Result<T,E>": "Result<T, E>"                 # discriminated union on `kind`
construct:
  Ok:  "{ kind: 'ok', value: {value} }"
  Err: "{ kind: 'err', error: {value} }"
observe:
  variant: "{r}.kind === 'ok' ? Ok : Err"
operations:
  OP-MAP: "map({r}, {f})"                       # convention: free function, subject first
```

```yaml
# specs/result/mappings/rust.mapping.yaml — scaffolded, then assisted
types:
  "Result<T,E>": "result::Outcome<T, E>"
operations:
  OP-MAP: "{r}.map({f})"
decisions:
  - id: type-name
    question: "Result clashes with std::result::Result. Which name?"
    options: [Result, Outcome]
    chosen: Outcome
    by: agent
    rationale: "Avoids shadowing the prelude type in every module that imports it."
```

### Step 4 — `rac compile`

Produces the typed IR in `.rac/ir/` (excerpts in §5). No later tool reads the YAML again.

```text
$ rac compile
RESULT@0.1.0    6 criteria → 6 IR csharp    11 obligations
BUILDER@0.1.0   3 criteria → 3 IR csharp     4 obligations
SAGA@0.1.0      1 criterion → 1 IR csharp    2 obligations
```

### Step 5 — `rac generate`

Four generate tools, one per output. All outputs are read-only and reproduce byte for byte (`rac generate --check` fails in CI on drift).

**5a. `rac generate requirements`** — requirements as types, in the requirements project.

```csharp
// targets/csharp/Acme.Result.Requirements/Result.g.cs
// <auto-generated/> rac generate — RESULT@0.1.0 — do not edit
namespace Acme.Specs.Result;

/// <summary>A business error is a value: no operation loses it, replaces it
/// or transforms it implicitly.</summary>
/// <remarks>specs/result/result.rac.yaml · RESULT:REQ-001</remarks>
[Requirement("RESULT:REQ-001")]
public sealed class REQ_001 : IRequirement { private REQ_001() { } }

[Requirement("RESULT:REQ-002")]
public sealed class REQ_002 : IRequirement { private REQ_002() { } }

/// <summary>Transform the success value.</summary>
[Feature("RESULT:FEAT-MAP")]
public sealed class FEAT_MAP : IFeature, ISatisfies<REQ_001>, ISatisfies<REQ_002>
{ private FEAT_MAP() { } }

/// <summary>When r is Err(e), map never calls f.</summary>
/// <remarks>given: r is Err(e) · when: map · then: calls f = []</remarks>
[Criterion("RESULT:AC-MAP-003", Formalism = "contract", SemanticHash = "sha256:7c1e…")]
public sealed class AC_MAP_003 : ICriterion<FEAT_MAP> { private AC_MAP_003() { } }
```

Graph relations are type relations: `ICriterion<FEAT_MAP>` and `ISatisfies<REQ_001>`. The relations of §2.6 and the toggles of §2.7 are generated the same way: `IRefines<REQ_001>`, `IDerivedFrom<REQ_002>`, `IRequires<FEAT_RESERVATION>`, `IToggled` (§5.3).

**5b. `rac generate adapter`** — in the acceptance test project. It calls the API described by the mapping: if it does not compile, the API does not conform.

```csharp
// targets/csharp/Acme.Result.AcceptanceTests/ResultAdapter.g.cs
internal static class ResultAdapter
{
    public static Result<T, E> Decode<T, E>(CanonicalValue v) =>
        v.Variant == "Ok" ? Result<T, E>.Ok(v.Payload<T>()) : Result<T, E>.Err(v.Payload<E>());

    public static CanonicalValue Encode<T, E>(Result<T, E> r) =>
        r.IsOk ? CanonicalValue.Of("Ok", r.Value) : CanonicalValue.Of("Err", r.Error);

    public static Result<U, E> Map<T, U, E>(Result<T, E> r, Func<T, U> f) => r.Map(f);
}
```

**5c. `rac generate corpus`** — shared by all targets.

```yaml
# .rac/corpus/RESULT/AC-MAP-003.yaml — excerpt
- case: "RESULT:AC-MAP-003/0007"
  kind: property
  seed: 42
  types: { T: Int32, U: Int32, E: String }
  input:
    r: { variant: Err, value: "invalid" }
    f: { stub: {} }
  expected:
    returns: { variant: Err, value: "invalid" }
    calls: { f: [] }
```

**5d. `rac generate tests`** — acceptance tests, which replay the corpus and already carry their link.

```csharp
// targets/csharp/Acme.Result.AcceptanceTests/MapAcceptanceTests.g.cs
public sealed class MapAcceptanceTests
{
    [Verifies<AC_MAP_003>]
    [Theory, RacCorpus("RESULT:AC-MAP-003")]
    public void AC_MAP_003_Int32_Int32_String(RacCase c)
    {
        var f = c.Callback<int, int>("f");                       // tabulated stub + spy
        var r = ResultAdapter.Decode<int, string>(c.Input("r"));

        var actual = ResultAdapter.Map(r, f.Invoke);

        c.Expect.Calls(f);                                       // no call expected
    }
}
```

### Step 6 — `rac scaffold` the code

Four scaffold tools bootstrap everything that will then be owned by the implementer. They run once and never overwrite.

```text
$ rac scaffold --target csharp --spec RESULT
projects      4 project files created, dependency direction checked
deliverable   Acme.Result/Result.cs created: 1 type, 6 members, 6 bodies not implemented
bindings      Acme.Result.Requirements/Bindings/Map.cs created: 6 bindings, 0 to review
unit-tests    Acme.Result.UnitTests/MapTests.cs created: 6 empty tests
```

**6a. `rac scaffold projects`** — project files with the dependency direction of §4.

```xml
<!-- targets/csharp/Acme.Result/Acme.Result.csproj — the deliverable references nothing -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup>
</Project>
```

```xml
<!-- targets/csharp/Acme.Result.Requirements/Acme.Result.Requirements.csproj -->
<ItemGroup>
  <ProjectReference Include="../Acme.Result/Acme.Result.csproj" />
  <PackageReference Include="Rac.Abstractions" />
</ItemGroup>
```

**6b. `rac scaffold deliverable`** — the API of the mapping as a compiling skeleton. The file carries no RaC header: nothing in the deliverable mentions RaC.

```csharp
// targets/csharp/Acme.Result/Result.cs
namespace Acme.Result;

public readonly record struct Result<T, E>
{
    public bool IsOk => throw new NotImplementedException();
    public T Value => throw new NotImplementedException();
    public E Error => throw new NotImplementedException();

    public static Result<T, E> Ok(T value) => throw new NotImplementedException();
    public static Result<T, E> Err(E error) => throw new NotImplementedException();

    public Result<U, E> Map<U>(Func<T, U> f) => throw new NotImplementedException();
}
```

The same tool with the other packs, from the same spec:

```ts
// targets/typescript/packages/result/src/result.ts
export type Result<T, E> = { kind: "ok"; value: T } | { kind: "err"; error: E };

export function map<T, U, E>(r: Result<T, E>, f: (x: T) => U): Result<U, E> {
  throw new Error("not implemented");
}
```

```rust
// targets/rust/crates/result/src/lib.rs
pub enum Outcome<T, E> { Ok(T), Err(E) }

impl<T, E> Outcome<T, E> {
    pub fn map<U>(self, f: impl FnOnce(T) -> U) -> Outcome<U, E> { todo!() }
}
```

For a `scenario` spec the skeleton is a class with one method per operation. For a `process` spec it is a handler class with one method per event, plus the port interfaces.

**6c. `rac scaffold bindings`** — derived from the IR: a `contract` criterion is bound to the symbol of its `when` operation, an `invariant` to the operations used in `holds`, a `scenario` to the operations of its steps, a `process` to the handlers of the events in `when`. Bindings the tool is unsure of are marked `// review`. The output is the file shown in §5.1.

**6d. `rac scaffold unit-tests`** — one empty test per criterion, already linked.

```csharp
// targets/csharp/Acme.Result.UnitTests/MapTests.cs
public sealed class MapTests
{
    [Fact(Skip = "scaffold"), Verifies<AC_MAP_003>]
    public void Map_Err_does_not_call_f() { }
}
```

After this step everything compiles and every acceptance test fails with `NotImplementedException`: this is the red start of TDD.

With `--assist`, `rac scaffold deliverable` hands the skeleton to an agent, which is exactly the AI loop of step 15.

### Step 7 — Implement

The agent fills the bodies of the skeleton. The solution engineer can do it by hand just as well. The deliverable still has no reference to RaC (final code in §5.1).

### Step 8 — Bind

The scaffolded bindings are reviewed and completed in the requirements project, for example when a criterion is implemented by a helper the mapping does not know.

### Step 9 — Unit tests

The unit test project references the deliverable and the requirements. These tests are marked `declared` in the graph and never count as an oracle.

```csharp
// targets/csharp/Acme.Result.UnitTests/MapTests.cs
public sealed class MapTests
{
    [Fact, Verifies<AC_MAP_003>]
    public void Map_Err_does_not_call_f()
    {
        var calls = 0;
        var r = Result<int, string>.Err("invalid");

        r.Map(x => { calls++; return x * 2; });

        Assert.Equal(0, calls);
    }
}
```

### Step 10 — `rac trace --target csharp`

Reads the bindings with Roslyn, checks the dependency direction and produces the graph.

```yaml
# .rac/trace/csharp.trace.yaml — excerpt
schemaVersion: 1
revision: "abc123"
target: csharp
nodes:
  - id: "M:Acme.Result.Result`2.Map``1"
    kind: symbol
    project: Acme.Result
    at: { uri: "targets/csharp/Acme.Result/Result.cs", range: [16, 4, 17, 71] }
edges:
  - from: "RESULT:AC-MAP-003"
    relation: implementedBy
    to: "M:Acme.Result.Result`2.Map``1"
    origin: scaffolded
    at: { uri: "targets/csharp/Acme.Result.Requirements/Bindings/Map.cs", range: [5, 0, 5, 91] }
  - from: "M:Acme.Result.AcceptanceTests.MapAcceptanceTests.AC_MAP_003_Int32_Int32_String"
    relation: verifies
    to: "RESULT:AC-MAP-003"
    origin: generated
  - from: "M:Acme.Result.UnitTests.MapTests.Map_Err_does_not_call_f"
    relation: verifies
    to: "RESULT:AC-MAP-003"
    origin: declared
diagnostics:
  - { code: RAC204, severity: warning, message: "Result<T,E>.MapErr is public and bound to no criterion" }
```

| Code | Check |
| --- | --- |
| RAC201 | AC without a test |
| RAC202 | AC without a bound implementation |
| RAC203 | Binding declared but never observed at run time |
| RAC204 | Public symbol of the deliverable bound to no criterion |
| RAC205 | Generated file edited by hand |
| RAC206 | The deliverable references a RaC package or project |
| RAC207 | Dependency cycle between projects |
| RAC210 | Line or branch of the deliverable reached by no criterion test and not classified, from assurance `high` (§2.12). Raised by `rac gate`, once coverage is collected |

Since the deliverable carries no annotation, RAC204 cannot come from an analyser of the deliverable. It comes from `rac trace`, and the extension shows it on the file concerned.

### Step 11 — `rac run`

Runs the three kinds of obligation. Example with an injected defect: `Map` calls `f(default)` on `Err`.

```text
$ rac run --target csharp --feature RESULT:FEAT-MAP
AC-MAP-001  passed   example 1/1 · property 200/200
AC-MAP-002  passed   property 200/200
AC-MAP-003  FAILED   property: case RESULT:AC-MAP-003/0007 (minimal)
    input     r = Err("invalid")   f = empty stub   types T=Int32 U=Int32 E=String
    expected  calls.f = []
    observed  calls.f = [0]        argument outside the stub
    contract  specs/result/result.rac.yaml(58,9)
    replay    rac run --case RESULT:AC-MAP-003/0007
AC-MAP-004  passed   property 200/200
AC-MAP-005  passed   property 200/200
AC-MAP-006  passed   property 200/200
```

Fuzzing is a separate campaign. The fuzzer finds inputs, the oracle judges them.

```text
$ rac run --target csharp --feature RESULT:FEAT-MAP --fuzz PT10M
engine        SharpFuzz on ResultAdapter.Map
executions    1,204,311      crashes 0      timeouts 0
inputs        37 new, added to .rac/fuzz/RESULT/FEAT-MAP/
judgement     37/37 conform to the oracle (AC-MAP-001 to 005)
```

### Step 12 — `rac collect`

Normalises the property, fuzzing, coverage (Coverlet) and mutation (Stryker.NET) reports, with their provenance.

```yaml
# .rac/evidence/csharp/ci-0042.evidence.yaml — excerpt
schemaVersion: 1
runId: "ci-0042"
subject: { spec: "RESULT@0.1.0", target: csharp, commit: "abc123", artifactDigest: "sha256:…" }
tools: { rac: "0.1.0", dotnet: "…", coverlet: "…", stryker: "…", sharpfuzz: "…" }
criteria:
  - id: "RESULT:AC-MAP-003"
    semanticHash: "sha256:7c1e…"
    outcome: verified
    obligations:
      - { kind: example,  outcome: passed, cases: 1 }
      - kind: property
        outcome: passed
        cases: 200
        rejected: 0
        seed: 42
        counterExamples: 0
        report: "reports/property/RESULT.AC-MAP-003.yaml"
    tests:
      - "M:Acme.Result.AcceptanceTests.MapAcceptanceTests.AC_MAP_003_Int32_Int32_String"
      - "M:Acme.Result.UnitTests.MapTests.Map_Err_does_not_call_f"
scopes:
  - id: "RESULT:FEAT-MAP"
    symbols: ["M:Acme.Result.Result`2.Map``1"]
    coverage:
      lines:    { hit: 2, total: 2 }
      branches: { hit: 2, total: 2 }
      report: "reports/coverage/coverage.cobertura.xml"
    mutation:
      killed: 6
      survived: 0
      waived: 0
      timeout: 0
      report: "reports/mutation/mutation-report.json"
      mutants:
        - { id: 12, line: 17, mutator: "ConditionalExpression", status: killed, killedBy: ["…AC_MAP_001_Int32_Int32_String"] }
    fuzz:
      engine: SharpFuzz
      duration: PT10M
      executions: 1204311
      crashes: 0
      newInputs: 37
      judged: { passed: 37, failed: 0 }
      report: "reports/fuzz/RESULT.FEAT-MAP.yaml"
```

### Step 13 — `rac gate`

```yaml
# policies/default.policy.yaml
scope: feature
property: { casesPerCriterion: 200 }
coverage: { lines: 100, branches: 100 }
mutation: { score: 100, waivers: allowed }
fuzz:     { requiredFor: release, duration: PT10M, crashes: 0 }
```

These are the thresholds of assurance `standard`. The other levels are in §2.10.

```text
$ rac gate --target csharp
RESULT:REQ-001      satisfied     via FEAT-MAP · decomposition accepted (review-12)
RESULT:REQ-002      satisfied     via FEAT-MAP · decomposition accepted (review-12)
RESULT:FEAT-MAP     conformant    6/6 AC · lines 2/2 · branches 2/2 · mutants 6/6 · fuzz 0 crash
Decision: verified   (exit code 0)
```

With the defect of step 11 and a missing mutation report:

```text
RESULT:REQ-001      unsatisfied   FEAT-MAP not conformant
RESULT:FEAT-MAP     failed
    AC-MAP-003      failed        property obligation: case 0007
    mutation        inconclusive  report missing for commit abc123
Decision: failed   (exit code 1)
```

### Step 14 — `rac generate evidence`

Generates the evidence project, **after** measurement.

```csharp
// .rac/evidence/csharp/Acme.Result.Evidence/ci-0042.g.cs
// <auto-generated/> run ci-0042 — commit abc123
namespace Acme.Result.Evidence;

[Evidence<AC_MAP_003>(Run = "ci-0042", Outcome = Outcome.Verified)]
[ExampleReport(Cases = 1)]
[PropertyReport(Cases = 200, Seed = 42, CounterExamples = 0, Path = "reports/property/RESULT.AC-MAP-003.yaml")]
[VerifiedBy(typeof(MapAcceptanceTests), nameof(MapAcceptanceTests.AC_MAP_003_Int32_Int32_String))]
[VerifiedBy(typeof(MapTests), nameof(MapTests.Map_Err_does_not_call_f))]
[Exercises(typeof(Result<,>), nameof(Result<int, string>.Map))]
public sealed class EV_AC_MAP_003 : IEvidence<AC_MAP_003> { }

[Evidence<FEAT_MAP>(Run = "ci-0042", Outcome = Outcome.Verified)]
[CoverageReport(Lines = "2/2", Branches = "2/2", Path = "reports/coverage/coverage.cobertura.xml")]
[MutationReport(Killed = 6, Survived = 0, Waived = 0, Path = "reports/mutation/mutation-report.json")]
[FuzzReport(Executions = 1_204_311, Crashes = 0, Judged = 37, Failed = 0, Path = "reports/fuzz/RESULT.FEAT-MAP.yaml")]
public sealed class EV_FEAT_MAP : IEvidence<FEAT_MAP> { }
```

**Going up from the evidence**, by types alone:

`EV_AC_MAP_003` → `AC_MAP_003` → `ICriterion<FEAT_MAP>` → `FEAT_MAP` → `ISatisfies<REQ_001>` → `REQ_001`

And sideways: `typeof(MapTests)` → the test, `typeof(Result<,>)` → the deliverable.

**Stale evidence no longer compiles.** If the test is deleted, the member renamed or the AC retired, compiling the evidence project fails. This is the integrity check of the links.

### Step 15 — AI loop

The agent runs the loop itself, through the tools of §6.5. `rac prompt` (tool `rac_context`) assembles the context. The agent mostly reads code: the requirement types, the adapter and the scaffolded skeleton.

```yaml
# output of: rac prompt --target csharp --feature RESULT:FEAT-MAP
task: implement
scope: "RESULT:FEAT-MAP"
read:
  - targets/csharp/Acme.Result.Requirements/Result.g.cs
  - targets/csharp/Acme.Result.AcceptanceTests/ResultAdapter.g.cs
writable:
  - "targets/csharp/Acme.Result/**"
  - "targets/csharp/Acme.Result.Requirements/Bindings/**"
  - "targets/csharp/Acme.Result.UnitTests/**"
protected: ["specs/**", "**/*.g.cs", "policies/**", "requirements.lock.yaml", ".rac/**"]
rules:
  - "The deliverable references no RaC package."
  - "Every public member of the deliverable is bound to its criteria in Bindings/."
  - "Every added test carries [Verifies<…>]."
lastGate:
  - criterion: "RESULT:AC-MAP-003"
    outcome: failed
    case: { input: { r: "Err(\"invalid\")" }, expected: "calls.f = []", observed: "calls.f = [0]" }
budget: { iterations: 5, minutes: 20 }
```

```text
1. rac prompt        → context
2. agent             → edits Result.cs and Bindings/Map.cs
3. rac generate --check && rac trace && rac run && rac collect && rac gate
4. gate failed       → red: back to 1 with lastGate updated
   gate verified     → green: change proposal, evidence attached
   same failure twice → stop, diagnosis handed to a human
```

This is the red then green cycle of TDD, driven from the outside by acceptance tests generated before the implementation (ATDD). Refactoring stays possible as long as the gate stays green.

**Guard rails.** Protected paths are denied in the agent's own permission settings (§6.5). That is a convenience, not the proof. The proof is in CI: acceptance tests are regenerated there from the approved spec, generated files are compared with `--check`, and a spec or a mapping whose hash is not approved gives `unvalidated`, never green. A binding declared towards a symbol that the AC's tests do not go through is reported (RAC203). An agent that needs the spec to change writes a question and stops.

### Step 16 — Evolve the spec

```text
$ rac impact --since main
RESULT:AC-MAP-004   semantic      calls f: ["x"]  →  calls f: ["x", "x"]
    targets       csharp, typescript
    symbols       Result<T,E>.Map
    tests         MapAcceptanceTests.AC_MAP_004_*  (to regenerate)
    evidence      ci-0042 stale for this AC
    action        new validation required in requirements.lock.yaml
RESULT:FEAT-MAP     documentary   title changed — no revalidation
```

When an operation is added, `rac scaffold --diff` proposes the missing members, bindings and unit test stubs as a patch, without touching existing code.

## 8. Type-based tracking in each language

Same split everywhere: a deliverable without RaC, a requirements package that references it, test packages that reference both.

| Element | C# | TypeScript | Rust |
| --- | --- | --- | --- |
| Deliverable | `Acme.Result` | `@acme/result` | crate `result` |
| Requirements | `Acme.Result.Requirements` | `@acme/result-requirements` | crate `result_requirements` |
| Requirement types | Sealed classes, `ICriterion<F>`, `ISatisfies<R>` | Branded interfaces | Unit structs and traits |
| `implementedBy` binding | `[assembly: ImplementedBy<AC>(typeof, nameof)]` | `ImplementedBy<typeof symbol, AC>` | `rac::bind!(AC => witness expression)` |
| `verifies` binding | `[Verifies<AC>]` | `verifies([AC], id, fn)` | `#[rac::verifies(AC)]` |
| Evidence | `*.Evidence` project | Types file, `tsc --noEmit` | `*_evidence` crate |
| Extraction for `rac trace` | Roslyn | TypeScript compiler API | rust-analyzer semantic index |
| Language extension | C# Dev Kit | Built-in TypeScript | rust-analyzer |

### 8.1 TypeScript

```ts
// packages/result/src/result.ts — deliverable, no RaC import
export type Result<T, E> = { kind: "ok"; value: T } | { kind: "err"; error: E };

export function map<T, U, E>(r: Result<T, E>, f: (x: T) => U): Result<U, E> {
  return r.kind === "ok" ? { kind: "ok", value: f(r.value) } : r;
}
```

```ts
// packages/result-requirements/src/result.gen.ts — generated
import type { Requirement, Feature, Criterion, CriterionRef } from "@rac/ts";
import { ref } from "@rac/ts";

/** A business error is a value: no operation loses it… */
export interface REQ_001 extends Requirement<"RESULT:REQ-001"> {}
export interface REQ_002 extends Requirement<"RESULT:REQ-002"> {}
export interface FEAT_MAP extends Feature<"RESULT:FEAT-MAP", REQ_001 | REQ_002> {}

/** When r is Err(e), map never calls f. */
export interface AC_MAP_003 extends Criterion<"RESULT:AC-MAP-003", FEAT_MAP> {}
export const AC_MAP_003: CriterionRef<AC_MAP_003> = ref("RESULT:AC-MAP-003");
```

```ts
// packages/result-requirements/src/bindings.ts — scaffolded, then owned by the implementer
import type { ImplementedBy } from "@rac/ts";
import type { map } from "@acme/result";
import type { AC_MAP_001, AC_MAP_002, AC_MAP_003, AC_MAP_004, AC_MAP_005, AC_MAP_006 } from "./result.gen";

export type Bind_map = ImplementedBy<typeof map,
  AC_MAP_001 | AC_MAP_002 | AC_MAP_003 | AC_MAP_004 | AC_MAP_005 | AC_MAP_006>;
```

The requirements package depends on `@acme/result`, never the reverse. For a class method: `ImplementedBy<DocumentBuilder["build"], AC_BUILD_001>`.

```ts
// packages/result-tests/src/map.test.ts — depends on the deliverable and the requirements
import { verifies } from "@rac/ts/vitest";
import { map } from "@acme/result";
import { AC_MAP_003 } from "@acme/result-requirements";

export const T_map_err_no_call = verifies([AC_MAP_003], "map.err.no_call", () => {
  let calls = 0;
  map({ kind: "err", error: "invalid" }, (x: number) => { calls++; return x * 2; });
  expect(calls).toBe(0);
});
```

```ts
// .rac/evidence/typescript/ci-0042.gen.ts — generated
import type { Evidence } from "@rac/ts";
import type { AC_MAP_003 } from "@acme/result-requirements";
import type { map } from "@acme/result";
import type { T_map_err_no_call } from "@acme/result-tests";

export type EV_AC_MAP_003 = Evidence<AC_MAP_003, {
  run: "ci-0042"; outcome: "verified";
  property: { cases: 200; seed: 42; counterExamples: 0 };
  tests: [typeof T_map_err_no_call];
  symbols: [typeof map];
}>;
```

### 8.2 Rust

For the demonstration, the type is its own implementation and not a layer over `std::result::Result`: otherwise there is no code to bind and no mutant to kill.

```rust
// crates/result/src/lib.rs — deliverable, no RaC dependency
pub enum Outcome<T, E> { Ok(T), Err(E) }

impl<T, E> Outcome<T, E> {
    pub fn map<U>(self, f: impl FnOnce(T) -> U) -> Outcome<U, E> {
        match self {
            Outcome::Ok(x) => Outcome::Ok(f(x)),
            Outcome::Err(e) => Outcome::Err(e),
        }
    }
}
```

```rust
// crates/result_requirements/src/generated.rs — generated
#![allow(non_camel_case_types)]
use rac::{Criterion, Feature, Requirement, Satisfies};

/// A business error is a value: no operation loses it…
pub struct REQ_001;
impl Requirement for REQ_001 { const ID: &'static str = "RESULT:REQ-001"; }
pub struct REQ_002;
impl Requirement for REQ_002 { const ID: &'static str = "RESULT:REQ-002"; }

pub struct FEAT_MAP;
impl Feature for FEAT_MAP { const ID: &'static str = "RESULT:FEAT-MAP"; }
impl Satisfies<REQ_001> for FEAT_MAP {}
impl Satisfies<REQ_002> for FEAT_MAP {}

/// When r is Err(e), map never calls f.
pub struct AC_MAP_003;
impl Criterion for AC_MAP_003 {
    const ID: &'static str = "RESULT:AC-MAP-003";
    type Feature = FEAT_MAP;
}
```

```rust
// crates/result_requirements/src/bindings.rs — scaffolded, then owned by the implementer
use result::Outcome;
use crate::generated::*;

rac::bind! {
    AC_MAP_001, AC_MAP_002, AC_MAP_003, AC_MAP_004, AC_MAP_005, AC_MAP_006 =>
        |r: Outcome<i32, String>, f: fn(i32) -> i32| r.map(f)
}
```

The witness expression is ordinary code: the compiler resolves `map`, and a rename breaks it. `rac trace` finds the targeted symbol in the semantic index.

```rust
// crates/result_acceptance/src/map.rs — depends on result and result_requirements
#[rac::verifies(AC_MAP_003)]
#[test]
fn map_err_does_not_call_f() {
    let mut calls = 0;
    let _ = Outcome::<i32, &str>::Err("invalid").map(|x| { calls += 1; x * 2 });
    assert_eq!(calls, 0);
}
```

## 9. RaC VS Code extension

### 9.1 Role

From **any line** — YAML, requirement type, binding, deliverable, test, evidence — the extension shows the complete chain, from the spec down to the property, fuzzing and mutation reports.

It is also where the solution engineer works with the agent on specs, mappings and bindings: handing over, reading, correcting by hand and approving (§9.4, §9.7).

The chain view is needed for two reasons:

- The deliverable carries no annotation (§4). On a line of `Result.cs`, nothing in the source says which criteria apply. Only the reverse index knows.
- Language extensions do not follow every typed link. The RaC extension fills these gaps with the `rac trace` index.

### 9.2 What the language extension does, and what RaC adds

| Language | Provided by the language extension | Gap | Filled by the RaC extension |
| --- | --- | --- | --- |
| C# | F12 on `typeof` and `nameof`. References of `Map` include the binding | `nameof` does not name an overload. No chain view. Nothing on the deliverable's line | Resolved symbol, CodeLens on the deliverable, chain |
| TypeScript | F12 on `typeof map` and on AC types | Tests are not symbols. Method key in `Builder["build"]` is hard to navigate. Bindings are erased, so invisible from the deliverable | Test ↔ AC navigation, method resolution, CodeLens, chain |
| Rust | Navigation in ordinary code, so in the witness expression | Attribute macro arguments. `#[cfg(test)]` tests cannot be referenced. No reverse link from the deliverable | Navigation from the index, CodeLens, chain |
| YAML | Schema-based completion | No semantics | Diagnostics, hover, definitions through `rac lsp` |

Principle: the RaC extension first asks the language extension for navigation (`vscode.executeDefinitionProvider`, `vscode.executeReferenceProvider`). If the answer is empty or incomplete, it uses the `trace.yaml` index. The chain therefore stays available even when the language server cannot follow a link.

### 9.3 The chain from a line of code

Command "RaC: Show chain", available everywhere, and a CodeLens above each bound symbol. Example with the cursor on line 17 of `Result.cs`.

```text
RaC — Result.cs:17 · Result<T,E>.Map<U> · target csharp · run ci-0042 (commit abc123, up to date)

REQ-001  A business error is a value: no operation loses it…                  satisfied
REQ-002  An operation has no observable effect other than…                    satisfied
└─ FEAT-MAP  Transform the success value                                      conformant
   ├─ AC-MAP-001  r is Ok(x) ⇒ returns Ok(f(x))                               verified
   ├─ AC-MAP-002  r is Err(e) ⇒ returns Err(e)                                verified
   ├─ AC-MAP-003  r is Err(e) ⇒ calls f = []                                  verified
   │   ├─ spec         specs/result/result.rac.yaml:56
   │   ├─ mapping      specs/result/mappings/csharp.mapping.yaml:17
   │   ├─ IR           .rac/ir/RESULT/AC-MAP-003.csharp.yaml
   │   ├─ requirement  Acme.Result.Requirements/Result.g.cs · AC_MAP_003
   │   ├─ binding      Acme.Result.Requirements/Bindings/Map.cs:5      declared · observed
   │   ├─ tests        MapAcceptanceTests.AC_MAP_003_Int32_Int32_String   acceptance
   │   │               MapTests.Map_Err_does_not_call_f                   unit
   │   └─ evidence     EV_AC_MAP_003
   │       ├─ example    1/1
   │       └─ property   200 cases · seed 42 · 0 counter-example       → report
   ├─ AC-MAP-004 … AC-MAP-006                                                 verified
   └─ measures of FEAT-MAP                                             EV_FEAT_MAP
       ├─ coverage     line 17 covered · branches 2/2                  → report
       ├─ mutation     line 17: 3 mutants, 3 killed                    → report
       │    #12  IsOk ? a : b  →  IsOk ? b : a     killed by AC_MAP_001_Int32_Int32_String
       │    #13  IsOk  →  !IsOk                    killed by AC_MAP_002_Int32_Int32_String
       │    #14  f(_value!)  →  default            killed by AC_MAP_001_Int32_Int32_String
       └─ fuzz         1,204,311 executions · 0 crash · 37 inputs judged conform → report
```

Every line is clickable: the spec opens at the YAML range, the test in its file, the report at the entry concerned (the mutant, the counter-example, the fuzzing input).

The same chain is computed by `rac chain --at Result.cs:17`. The extension displays that result without re-implementing any rule, and the output can be tested in CI.

### 9.4 Authoring assistance

The extension serves the solution engineer at three moments: handing a task to the agent, reading what the agent wrote, and correcting it by hand. Hand editing stays first-class, because a correction is often faster to type than to explain. Everything below works without a model unless the last column says otherwise.

| Assistance | What the author gets | AI |
| --- | --- | --- |
| Completion (Tab or Enter) | IDs of requirements, features, criteria and operations. Keys allowed by the formalism. Terms of the `language` section. Variables in scope inside an expression. Placeholders in a mapping. Target symbols in a mapping or a binding, fetched from the language extension | No |
| Snippets with tab stops | `req`, `feat`, `ac-contract`, `ac-invariant`, `ac-scenario`, `ac-process`, `example`. The skeleton is inserted with the next free ID, and Tab moves through `given`, `when`, `then` | No |
| Inline suggestion (ghost text, Tab to accept) | The likely `then` after a `given`. The symmetric criterion, such as the `Err` case after the `Ok` case. An example for a criterion. The rationale of a requirement | Yes |
| Links | Every ID is a link to its definition. An operation links to its mapping entry, and from there to the target symbol. A criterion links to its generated type, its tests and its evidence. An `imports` entry links to the imported spec | No |
| Hover | The meaning of the key, the origin of the term, and the criterion rendered as a sentence: "When r is Err(e), map never calls f" | No |
| Live oracle | While an example is typed, the oracle evaluates it: an inlay hint shows the computed value, or an error if the example contradicts the contract. For a scenario, the hint shows the model state after each step | No |
| Quick fixes | "Add a criterion for this operation" (RAC102), "Add the missing variant case" (RAC108), "Create this feature", "Declare this term in the language" | No |
| Open decisions | A CodeLens above each decision of a mapping: one action per option, plus "Ask the agent". Choosing writes `chosen` and `by` | Optional |
| Completeness hints | Under a feature: which operations and which variants have no criterion yet, with a "Propose the missing criteria" action | Optional |
| Bind from code | On a deliverable symbol: "Bind to criterion…", with a pick list. The binding is written in the requirements project, never in the deliverable | No |
| Promote a counter-example | From a failing case in the chain: "Add as an example to the spec" | No |
| Readable preview | A side panel renders the spec as prose and Given / When / Then tables, for reviewers who do not read YAML | No |
| Chat participant | `@rac` in the editor chat, with the spec and the chain as context: "draft the criteria of FEAT-MAP", "why does AC-MAP-003 fail?" | Yes |
| Hand over to the agent | "Draft with the agent", "Fix with the agent", "Implement with the agent", on a feature, a diagnostic or a red criterion. The extension prepares the context with `rac prompt` and opens the agent's panel with the prompt filled in (§9.7) | Agent |
| Review and approve | The readable preview next to the semantic changes of `rac impact`. "Approve" runs `rac approve` in a terminal, where the solution engineer confirms | No |

Example: one session, from a sentence of intent to a green gate.

```text
Solution engineer   in the agent's panel: "Result type for C#. map must never call f on an error. Draft the spec."
Agent  rac_next                 no spec yet · next: rac_scaffold_spec
Agent  rac_schema, rac_scaffold_spec, then edits result.rac.yaml
Agent  rac_validate             RAC108: no `returns` criterion covers the variant Err → adds AC-MAP-002
Agent  rac_validate             clean · 1 open question Q-001: "a callback that throws: in scope?"
Agent  rac_render               shows the spec as Given / When / Then tables
Solution engineer   answers Q-001, rewrites REQ-002 by hand (completion, live oracle)
Solution engineer   rac approve · reads the rendered changes, confirms · lock file signed
Agent  rac_scaffold_mapping     resolves 1 open decision, with a rationale citing REQ-001
Solution engineer   rac approve · mapping reviewed
Agent  rac_compile, rac_generate, rac_scaffold_code      solution compiles · 5 acceptance tests red
Agent  implements Map, binds, rac_trace, rac_run, rac_gate     AC-MAP-003 failed: calls.f = [0]
Agent  fixes, rac_gate          verified · chain visible from Result.cs:17
```

Example: the solution engineer writes `AC-MAP-003` by hand, without leaving the keyboard.

```text
1. Under FEAT-MAP, type "ac-" → pick ac-contract → Tab
       - id: AC-MAP-003            next free ID, filled in
         formalism: contract
         given: "|"                cursor here
2. Type "r is " → completion offers Ok(x) and Err(e) → Tab on Err(e)
3. Tab to `when` → completion offers OP-MAP, the only operation of the feature
4. Tab to `then` → ghost text proposes { returns: "Err(e)" } → Tab accepts, or keep typing
5. Hover shows "When r is Err(e), map returns Err(e)". An inlay hint shows "200 cases will be drawn"
6. CodeLens under the feature: "Err case: no criterion on the calls to f · Propose"
```

Example: the solution engineer settles a mapping decision.

```text
csharp.mapping.yaml
    Choose: throw-invalid-operation | return-default | Ask the agent      CodeLens
  - id: payload-accessor-on-wrong-variant
    question: "What does Value do on Err, and Error on Ok?"
    chosen: null

"Ask the agent" opens a diff:  chosen: throw-invalid-operation · by: agent · rationale: "REQ-001 forbids sentinel values…"
The solution engineer accepts or rejects the diff. The mapping stays `draft` until `rac approve`.
```

Rules for AI in the editor:

- A suggestion of the extension is never written without an explicit gesture: Tab for ghost text, or acceptance of a diff. Edits made by the agent in its own panel follow the agent's permission mode, not the extension's.
- A suggestion is validated before it is shown. A proposed criterion that does not type-check against the `language` section is discarded.
- Whoever typed it, a change to a spec or a mapping is a draft until `rac approve` (§11.2). The extension marks unapproved ranges in the gutter.
- The extension holds no API key and bundles no model. Which channel reaches which agent is in §9.7. No AI is required to use the extension.

### 9.5 Surfaces

| Surface | Content |
| --- | --- |
| CodeLens | On a deliverable symbol: "6 AC · 2 REQ · verified ci-0042". On an AC in YAML: "C# · 1 implementation · 2 tests · verified". On a test: the ACs verified |
| "RaC chain" panel | The tree of §9.3, synchronised with the cursor, filterable by target and by run |
| Hover | Statement of the AC and status, on a requirement type, a binding or a bound symbol |
| Gutter | Surviving mutants, uncovered lines, failing fuzzing inputs |
| Problems panel | RAC1xx diagnostics on YAML, RAC2xx on code |
| Navigation | "Go to contract", "Go to implementations", "Go to tests", "Go to evidence", in both directions |
| Authoring | Completion, snippets, inline suggestions, links, quick fixes, live oracle, readable preview, hand-over to the agent (§9.4) |
| Approval | Unapproved ranges marked in the gutter of specs and mappings. "Review and approve" opens the readable preview with the semantic changes |
| Relations | Every relation of §2.6 is a link in YAML and a type reference in code. "Show requirement diagram" renders the output of `rac render --diagram`. The chain of §9.3 adds the requirements reached through `refines` and the features reached through `requires` |
| Toggles | CodeLens on a toggle point: "FEAT-PAYMENT-RETRY · release · expires 2027-03-31 · verified enabled and disabled". The chain shows one column per configuration. An expired toggle is in the Problems panel |
| Tools | One command per `rac` subcommand: validate, scaffold mapping, generate, scaffold code, trace, run, gate. Scaffold commands show the proposed files as a diff before writing |
| Execution | "Replay this case", "Re-run this AC", through `rac run` |
| Comparison | Local result next to the latest CI evidence. A local result never replaces CI evidence |

### 9.6 Technical contract

- The extension is a client of `rac lsp`. The rules live in `rac`, not in the extension.
- The extension registers `rac mcp` with the editor (`contributes.mcpServerDefinitionProviders` and `vscode.lm.registerMcpServerDefinitionProvider`), so the editor's agent mode gets the RaC tools with no configuration. For agents that have their own configuration, `rac init --agents` writes it (§6.5).
- Authoring assistance uses standard language server features: completion, snippets, code actions, document links, hover, inlay hints and rename. Inline suggestions and the chat participant use the editor's Language Model API when a model is available (§9.7). The live oracle calls the same interpreter as `rac generate corpus`.
- The index is replaced atomically after each `rac trace`. An index older than the sources is flagged as such, never presented as current.
- Evidence comes from an artefact folder or a configurable CI provider, cached per commit. The digest is checked before display as a current result.
- In an untrusted workspace, the extension runs nothing.
- `rac init` writes `.vscode/extensions.json` with the RaC extension and the language extensions of the project's targets.
- Outside VS Code, type-based navigation of the languages already works, and `rac lsp` and `rac chain` remain usable.

### 9.7 Reaching the agent: what the editor and the agents allow

The question: can the extension put a question to the solution engineer's agent without RaC holding an API key? Checked against the vendors' documentation on 2026-12-13.

| Channel | Works with no API key in RaC | What the documentation says | Use in RaC |
| --- | --- | --- | --- |
| **The agent calls `rac`**, through `rac mcp` | Yes. RaC makes no model call at all | Claude Code reads project servers from `.mcp.json` and asks once for approval in interactive sessions. VS Code lets an extension register servers (`vscode.lm.registerMcpServerDefinitionProvider`) and forwards them to Copilot sessions. Codex loads project-defined MCP servers in trusted projects | **Primary channel.** The same for the three agents |
| **VS Code Language Model API**: `vscode.lm.selectChatModels`, then `sendRequest` | Yes, for Copilot's models | The extension handles no key. The user consents once in a dialog. The call can return no model, can fail on quota, should follow a user action and must not be used in integration tests. Another extension can contribute models under its own vendor ID (`registerLanguageModelChatProvider`), and then holds the key itself. Nothing documents Claude Code or Codex as such a provider | Inline suggestions, hover explanations, `@rac`. Optional: with no model, no suggestion |
| **Hand-over to the Claude Code panel** | Yes | The link `vscode://anthropic.claude-code/open?prompt=…` and the command `claude-vscode.sidebar.open` with a `prompt` argument fill the prompt box. The prompt is not submitted, and no answer returns to the caller. No API for other extensions is documented | "Draft, fix, implement with the agent": the extension prepares the prompt, the solution engineer sends it, the agent answers by calling `rac` |
| **Hand-over to the Codex panel** | Unknown | The page of the IDE extension documents no command with arguments, no link and no API for another extension. Its command reference was not read | Fallback: the prepared prompt is copied, or the headless command is used |
| **Headless Claude Code**: `claude -p --output-format json --json-schema …` | Yes today, on the user's own machine | Without `--bare`, `-p` uses the saved login, subscription included. `--bare` does not, and is announced as the future default of `-p`. The terms forbid third-party developers to offer claude.ai login or to route requests through plan credentials on behalf of their users, and point them to API keys. They allow an end user to sign in to the unmodified binary with their own subscription | `--assist` only, off by default. RaC runs the command the solution engineer configured and never touches a credential. Not a foundation: a distributed product that depends on it needs Anthropic's agreement, or an API key |
| **Headless Codex**: `codex exec --json --output-schema …` | Yes | `codex exec` reuses the saved authentication of the command line, which the IDE extension shares. API keys are the recommended default for automation | `--assist` only, same rule |
| **Headless Copilot**: `copilot -p …` | Likely | Credentials are looked up in this order: environment variables, the stored login, the `gh` token. The page on programmatic use does not restate it for `-p`. Output is text; no JSON format is documented there | `--assist` only, same rule |

What follows from it:

- **The VS Code API cannot put a question to Claude Code or to Codex and read the answer.** It can for Copilot's models, through the Language Model API. For Claude Code, an extension can only fill in a prompt that the person sends.
- **So the direction is inverted.** The agent is the client and `rac` is the server. This needs no key, no consent dialog and no vendor-specific code, and it is the only channel that is identical for the three agents.
- **Headless commands work with the user's own login, and stay a convenience.** They are where the vendors' terms apply and change.
- **Not verified, to check in phase 0**: the file where Codex declares project MCP servers, the exact instruction files read by Codex and Copilot, and whether agents other than Copilot see servers registered through the VS Code API.

`rac.yaml` names the agents. Nothing else in RaC depends on a vendor.

```yaml
# rac.yaml — excerpt
agents:
  instructions: [claude, codex, copilot]      # files written by rac init --agents
  assist:                                     # headless variant, optional
    enabled: false
    command: ["claude", "-p", "--output-format", "json"]
```

## 10. Oracle, corpus and trusted code

- **The oracle is the IR interpreter** in `rac`, one per formalism. There is no second hand-written implementation per spec.
- **`rac` generates the cases** and computes the expected results. The serialised corpus is replayed identically in each target. The same seed in three libraries would not give the same cases.
- **Canonical values.** `{ variant: Ok, value: 42 }`. The expected value is never computed with the constructors or the equality of the library under test.
- **Fuzzing.** The target's fuzzer explores inputs through the adapter, guided by coverage. New inputs are judged by the oracle, then added to the corpus.
- **Native property libraries** (CsCheck, fast-check, proptest): reserved for unit tests.
- **Counter-examples.** Minimised input, types, stub of the function, seed, versions. After human review, promotion into `corpus/` as a regression.

Trusted code, written once per language and not per spec — the **kit**: binding types and attributes (`Rac.Abstractions`), canonical value codec, test doubles (tabulated stubs, spies), corpus reader and process simulator (`Rac.Testing`). Per spec and per target, the adapter is generated from the mapping.

Accepted limit: observation goes through a surface of the library under test (`IsOk`, `Value`, `Error`), declared in the mapping and covered by its own criteria.

| Semantic topic | Proposed decision |
| --- | --- |
| Null values | Excluded from the common generators. Boundary checks in each mapping |
| Violated precondition | Target-specific behaviour, never converted into an arbitrary `E` |
| Callback exception | Outside the invariants. Separate propagation criteria per target |
| Equality | Variant, then payload according to a declared strategy |
| Special values | NaN, signed zero, Unicode, overflows: specified before inclusion |

## 11. Hashes, validation, measures and waivers

### 11.1 Two hashes

| Hash | Inputs | Effect of a change |
| --- | --- | --- |
| `semanticHash` | Formalisation of the AC, types, generators, dependencies | New human acceptance and new verification |
| `verificationHash` | Policy, mapping, version of the oracle and of the kit | New verification |

Titles and descriptions enter no hash. The style and the assurance level of a spec, the statement, the relations, the `level`, the `priority`, the `lifecycle` and the `assurance` of a requirement, and the relations and the toggle of a feature, enter the hash of the decomposition, because they change what the gate decides. An artefact enters it with its kind, its relations and the digest of its record. `owner`, `tags`, `source`, `rationale` and `traces` enter no hash.

### 11.2 Acceptance lock file

```yaml
# requirements.lock.yaml — excerpt
schemaVersion: 1
decompositions:
  - requirement: "RESULT:REQ-001"
    features: ["RESULT:FEAT-MAP"]
    reviewedBy: "review-12"
mappings:
  - spec: RESULT
    target: csharp
    hash: "sha256:4d7a…"
    reviewedBy: "review-12"
validations:
  - criterion: "RESULT:AC-MAP-003"
    target: csharp
    semanticHash: "sha256:7c1e…"
    verificationHash: "sha256:19ab…"
    reviewedBy: "review-12"
    referenceRun: "ci-0042"
```

Only `rac approve` changes this file. First pass: `unvalidated`, candidate run allowed. A semantic change requires a new approval even if the tests pass.

Approval is the one gesture reserved to the solution engineer. Since the same person and the same agent write the spec and the code, it is the only separation left, so it has to hold against the agent.

```text
$ rac approve --spec RESULT
RESULT  2 semantic changes since approval review-12

  AC-MAP-004   When r is Ok(x), map calls f with:   x   →   x, x
  REQ-002      decomposition: + FEAT-MAP
  FEAT-MAP     title changed (documentary, no approval needed)

Invalidates   evidence ci-0042 for AC-MAP-004 (csharp, typescript)
Approve the 2 semantic changes as sol-eng-1? Touch your security key to sign.
requirements.lock.yaml   updated · approval review-13 · signed
```

```yaml
# requirements.lock.yaml — excerpt
approvals:
  - id: review-13
    by: "sol-eng-1"
    at: "2026-12-13T10:42:00Z"
    covers: ["sha256:7c1e…", "sha256:4d7a…"]
    signature: "sshsig:AAAA…"
```

| Layer | What it does | Holds against |
| --- | --- | --- |
| `rac approve` is not a tool of `rac mcp`. It needs a terminal and shows the rendered semantic changes | Makes approval a deliberate act on what was read | An agent that follows its instructions |
| Deny rules in the agent's settings, for `rac approve` and the protected paths | Closes the obvious path | An agent that tries anyway |
| Each approval is signed with a key that needs the person's presence, such as a security key. Allowed signers are listed in `policies/approvers.yaml` | A lock entry cannot be forged by editing the file | An agent with a shell |
| `rac gate` in CI verifies every hash and signature (RAC115), on a runner the agent does not control | The decision does not depend on the workstation | Everything local |

At assurance `basic` and `standard`, approval does not give a second opinion: the solution engineer approves alone. The substitutes are listed in §1.3.

**Independence, from assurance `high`.** The policy asks a co-signed approval. A second solution engineer, who did not drive the change, reads the same rendered changes and signs them with their own key. The gate needs two valid signatures from two different approvers (RAC116).

```yaml
# requirements.lock.yaml — excerpt
approvals:
  - id: review-21
    by: "sol-eng-1"
    cosignedBy: "sol-eng-4"
    at: "2026-12-13T16:05:00Z"
    reason: "CR-118 Publish the stock release within 500 ms"
    covers: ["sha256:e9d4…", "sha256:a41f…"]
    records:
      - { artefact: "SAGA:ART-CARD-DATA-INSPECTION", digest: "sha256:9be2…" }
    signature: "sshsig:AAAA…"
    cosignature: "sshsig:BBBB…"
```

- **RaC checks two keys, not two minds.** That the second signer is independent of the first is a fact of the organisation, which RaC cannot see. `policies/approvers.yaml` can forbid pairs.
- **The verification is independent of the agent by construction.** The acceptance tests are generated by `rac` from the approved spec, in CI, and the oracle is not code the agent writes (§10). What stays common to the spec and the code is the agent's understanding. The co-signer reads the spec for that reason, and the policy can ask that a second model reviews it first.
- **`reason` links the approval to a change request.** It is the change-control record an audit asks for.

### 11.3 Measurement rules

- Coverage, mutation and fuzzing are measured **per feature**, on the union of the symbols bound to its ACs.
- Policy of assurance `standard`: 100% of measurable lines and branches, all valid mutants killed or waived, no fuzzing crash. Raw counters are always published. The other levels are in §2.10.
- From assurance `high`, coverage is counted only from tests that verify a criterion, over the whole deliverable. A line or branch they do not reach must be classified (§2.12). An unclassified one blocks (RAC210).
- A `measure` needs its declared environment and the number of consecutive runs the policy asks. Otherwise: `inconclusive`.
- Raw mutation score = killed / (killed + survived). Adjusted = killed / (killed + survived − waived). An unexplained timeout blocks.
- Zero denominator, no test discovered, truncated report or missing capability: `inconclusive`, blocking.
- Each collector declares its capabilities per version (`perTestCoverage`, `mutantToTestMapping`). Phase 0 confronts them with real reports.

### 11.4 Waivers

ID, target, rule, scope, AC concerned, digest of the mutant or defect, justification, owner, human approver, expiry date. Invalidated if its object changes. Always visible in the report and in the chain. A coverage waiver classifies defensive code: it names the lines and the invariant that makes them unreachable (§2.12).

### 11.5 Baselines and the audit pack

An audit asks what exactly was verified, and wants to check it again without trusting the machine that produced it.

- **A baseline is a named, signed set**: the hash of each spec, mapping and policy, the approvals that cover them, the digests of the records, the reference runs with their evidence, and the version of every tool. `rac baseline create` writes it. It is a human gesture, signed like an approval.
- **`rac baseline verify` replays the decision** from the baseline and the stored artefacts alone: signatures, hashes, digests, then the gate. It needs no network and no agent.
- **`rac export` gives the traceability matrix** of a baseline, in both directions: origin → requirement → feature or artefact → criterion → test → symbol → evidence, and back. HTML to read, CSV to process, ReqIF to exchange with a requirements management tool.
- **A change after a baseline goes through `rac impact`** (step 16), then through an approval that carries its `reason`.

```text
$ rac baseline create release-2027.1 --spec SAGA --target csharp
Specs       SAGA@0.2.0 sha256:77aa…        Policy    default sha256:0c3d…
Approvals   review-21, co-signed           Records   2, digests match
Evidence    ci-0311, 2 configurations      Tools     rac 0.4.0, self-test kit passed
Decision    verified
Sign the baseline as sol-eng-1? Touch your security key.
baselines/release-2027.1.baseline.yaml   written · signed
```

## 12. Verifying the framework itself

### 12.1 RaC described in RaC

```yaml
# specs/rac/rac.rac.yaml — excerpt
spec: RAC
version: "0.1.0"
style: industrial                  # kind, priority, rationale, verification and origin are left out of this excerpt
uses: [contract]

requirements:
  - id: REQ-001
    statement: "If a source is invalid, then the tool shall produce no derived artefact."
  - id: REQ-002
    statement: "The tool shall give no favourable decision on a missing or stale result."
  - id: REQ-003
    statement: "If a deliverable references a RaC package, then the tool shall report it."
  - id: REQ-004
    statement: "If the target file of a scaffold exists, then the tool shall leave it unchanged."

features:
  - id: FEAT-GATE
    satisfies: [REQ-002]
    operations: [OP-GATE]
    criteria:
      - id: AC-GATE-001
        formalism: contract
        given: "evidence.mutation is Absent"
        when: OP-GATE
        then: { returns: "Decision(inconclusive)" }
  - id: FEAT-TRACE
    satisfies: [REQ-003]
    operations: [OP-TRACE]
    criteria:
      - id: AC-TRACE-001
        formalism: contract
        given: "deliverable references racPackage(p)"
        when: OP-TRACE
        then: { returns: "diagnostics contains RAC206(p)" }
  - id: FEAT-SCAFFOLD
    satisfies: [REQ-004]
    operations: [OP-SCAFFOLD]
    criteria:
      - id: AC-SCAFFOLD-001
        formalism: contract
        given: "target file exists"
        when: OP-SCAFFOLD
        then: { unchanged: [targetFile], returns: "Skipped(targetFile)" }
```

```csharp
// tools/rac/Gate/GateEvaluator.cs — deliverable, no attribute
public Decision Evaluate(Evidence evidence, Policy policy) { … }

// tools/Rac.Requirements/Bindings/Gate.cs
[assembly: ImplementedBy<AC_GATE_001>(typeof(GateEvaluator), nameof(GateEvaluator.Evaluate))]
```

### 12.2 Injected defects

| Injected defect | Expected detection |
| --- | --- |
| Transformation ignored on Ok | AC-MAP-001 |
| Error replaced by a default value | AC-MAP-002 |
| Callback called on Err | AC-MAP-003 |
| Double call on Ok | AC-MAP-004 |
| Input modified | AC-MAP-005 |
| List shared between two products | AC-BUILD-002 |
| Compensation executed twice | AC-COMP-001 |
| Comparator always true | Negative self-test of the kit |
| Report from another commit | Decision blocked |
| Deliverable referencing `Rac.Abstractions` | RAC206 |
| Scaffold run over an edited file | File unchanged, AC-SCAFFOLD-001 |

### 12.3 Mutating the spec

On an isolated copy: change an expected number of calls, then check the IR change, the staleness of the evidence and the rejection of the old implementation. Also check that a title change makes nothing stale.

### 12.4 Testing the transformation tools

- **Generate tools**: golden files per target pack, and a byte-for-byte reproducibility check.
- **Scaffold tools**: for each of the three patterns and each pack, the scaffolded solution must compile, every acceptance test must fail as not implemented, and the dependency rules of §4 must hold.
- **Assist**: the same scaffold completed by an agent must reach a green gate on Result.Map without touching a protected path.
- **Schemas**: every YAML example of this plan validates against `meta/*.schema.yaml`, and a set of invalid variants is rejected. A first version of this check exists (§6.6).
- **Agent interface**: contract tests on each tool of `rac mcp`. A scripted agent that edits a criterion to pass a test must end `unvalidated`. A lock entry written without a valid signature must fail the gate (RAC115).

### 12.5 Trust in the tools, and qualification

Where a standard gives credit for the output of a tool, it asks for confidence in that tool, in proportion to the harm of an error the tool would introduce or fail to detect. RaC is such a tool. This is the argument it offers, and where the argument stops.

| Part | What an error would do | What covers it |
| --- | --- | --- |
| The agent | Write a wrong spec, wrong code, wrong unit tests | Nothing it writes is trusted. The spec is approved by a human, the code is judged by generated tests, and unit tests are never an oracle |
| Generate tools: tests, adapter, corpus | Produce tests that pass on wrong code | Injected defects (§12.2): each one must be detected by the right criterion, in the user's own environment |
| Oracle | Compute a wrong expected value | Examples written by a human and recomputed (RAC104). One interpreter per formalism, specified and verified in `rac.rac.yaml` |
| Collectors | Misread a coverage or mutation report | Sample reports with known counts. Raw counters published. A missing capability is `inconclusive` |
| Gate | Answer `verified` wrongly | The contract of §12.1: a missing or stale result never gives a favourable decision. Negative tests on every input |
| Compiler, test runner, coverage and mutation tools of the target | Outside RaC | Named with their versions in the evidence. Their qualification belongs to the project |

- **`rac.rac.yaml` is the tool's own requirement spec**, in the `industrial` style. A qualification file needs the operational requirements of the tool: these are them, with their chain.
- **`rac selftest` is the qualification kit.** It replays, on the user's machine and with the user's tool versions, the fixtures of §12.2 to §12.4: invalid specs, injected defects, golden files, sample reports. Its report is evidence, attached to each baseline. From assurance `high`, the gate asks that it passed for the versions in use.
- **RaC is not a qualified tool and does not claim to be.** Whether the kit is enough, and for which tool level, is decided by the project with its certification authority. Checks added around a tool can lower the confidence it needs, which is why the oracle is cross-checked by human examples and the gate by negative tests.
- **AI-written code gets no special credit and needs none.** It is verified like any code, by means the agent does not control.

## 13. Tool, formats and layout

### 13.1 One binary, one subcommand per transformation

| Command | Action |
| --- | --- |
| `rac init` | Create `rac.yaml` and the extension recommendations. With `--agents`: MCP configuration, instruction files and permission rules for the agents in use |
| `rac scaffold spec` | Bootstrap a spec from notes or from a template |
| `rac validate` | Check the specs and mappings with no target SDK |
| `rac scaffold mapping` | Bootstrap a target mapping from a spec |
| `rac compile` | Validate, then produce the IR |
| `rac generate requirements` | Emit the requirement types |
| `rac generate adapter` | Emit the adapter |
| `rac generate corpus` | Emit the cases and expected results |
| `rac generate tests` | Emit the acceptance tests |
| `rac scaffold projects` | Bootstrap the project files with the right dependency direction |
| `rac scaffold deliverable` | Bootstrap the deliverable's skeleton |
| `rac scaffold bindings` | Bootstrap the bindings |
| `rac scaffold unit-tests` | Bootstrap empty unit tests |
| `rac trace` | Extract the bindings, check dependencies, produce the graph |
| `rac chain` | Show the complete chain for a file and a line, or for an ID |
| `rac run` | Execute the obligations: examples, properties, fuzzing |
| `rac collect` | Normalise the reports into `evidence.yaml` |
| `rac generate evidence` | Emit the evidence types |
| `rac gate` | Decide and explain |
| `rac impact` | Compare two revisions |
| `rac report` | Produce the HTML matrix |
| `rac prompt` | Prepare the context of an agent |
| `rac next` | Give the state of each feature and the next action |
| `rac schema` | Print a schema, or the fragment for one formalism |
| `rac render` | Render a spec as prose and Given / When / Then tables. With `--diagram`: the requirements and their relations as a Mermaid requirement diagram |
| `rac approve` | Approve semantic changes and sign the lock file. Terminal only |
| `rac baseline` | `create`: name and sign what was verified, terminal only. `verify`: replay the decision from the baseline alone |
| `rac export` | Produce the traceability matrix of a baseline, in both directions: HTML, CSV, ReqIF |
| `rac selftest` | Replay the qualification kit with the tool versions in use |
| `rac mcp` | Serve agents over the Model Context Protocol |
| `rac lsp` | Serve editors |

Common options: `--target`, `--spec`, `--format` (`text`, `yaml` or `json`). For scaffold commands: `--assist` (agent completion), `--diff` (show without writing). For generate commands: `--check` (fail on drift).

Exit codes: `0` success, `1` established non-conformance, `2` inconclusive result, `3` invalid source or tool error.

### 13.2 Formats

| Use | Format |
| --- | --- |
| Human declarations: specs, mappings, policies, waivers, lock file | YAML |
| Produced data: IR, corpus, trace, evidence | YAML, read-only |
| Format descriptions | JSON Schema 2020-12. YAML source in `meta/`, JSON twin for editors |
| Exchanges with the editor | JSON-RPC of the LSP protocol |
| Exchanges with agents | Model Context Protocol over stdio. `--format json` on the command line |
| Generated code | Native code of the target |

### 13.3 Layout

```text
/rac.yaml                          project and target configuration
/requirements.lock.yaml            human acceptances
/meta/                             rac-spec.schema.yaml, rac-mapping.schema.yaml, JSON twins
/.mcp.json  /CLAUDE.md  /AGENTS.md agent configuration and instructions, written by rac init --agents
/specs/result/                     result.rac.yaml, mappings/
/specs/builder/                    builder.rac.yaml, mappings/
/specs/saga/                       saga.rac.yaml, mappings/
/specs/rac/                        rac.rac.yaml
/policies/                         thresholds per assurance level, publication rules, allowed approvers
/baselines/                        named, signed sets of what was verified
/docs/design/  /docs/reviews/      the records that artefacts point to
/tools/rac/                        the binary: kernel, formalisms, collectors, lsp
/tools/rac/Targets/csharp/         C# pack: conventions, templates, extractor, report readers
/tools/rac/Targets/typescript/     TypeScript pack
/tools/rac/Targets/rust/           Rust pack
/tools/Rac.Requirements/           requirements of rac, references /tools/rac
/kits/csharp/                      Rac.Abstractions, Rac.Testing
/kits/typescript/                  @rac/ts
/kits/rust/                        crate rac
/targets/csharp/
    Acme.Result/                   deliverable, no RaC reference
    Acme.Result.Requirements/      generated *.g.cs, Bindings/ scaffolded then owned
    Acme.Result.AcceptanceTests/   generated adapter and acceptance tests
    Acme.Result.UnitTests/         unit tests
    Acme.Builder*/  Acme.Orders*/  same split
/targets/typescript/packages/      result, result-requirements, result-tests
/targets/rust/crates/              result, result_requirements, result_acceptance
/corpus/                           regressions promoted after review
/fixtures/                         injected defects, invalid specs, golden files, sample reports
/extensions/vscode/                RaC extension
/ci/                               independent execution and publication
/.rac/                             IR, corpus, trace, reports, evidence — rebuildable
```

## 14. Roadmap

| Phase | Deliverable | Required demonstration |
| --- | --- | --- |
| **0. Feasibility** | Three hand-written prototypes (C#, TS, Rust) with the split of §4 and the bindings of §5 and §8, with no generator. Real Coverlet, Stryker.NET and SharpFuzz reports. Each agent channel of §9.7 tried once by hand | The deliverable compiles without RaC. Bindings break at compile time when a symbol disappears. Stale evidence no longer compiles. Precise list of what each language extension can and cannot navigate. List of the agent channels that work with no API key |
| **1. Kernel and validation** | Schemas (first version in `meta/`) with the three styles and the origin rule, `rac validate`, `rac schema`, diagnostics in JSON with fixes, the three specs of §5 and `rac.rac.yaml` | The four specs pass under a single schema. No pattern-specific field in the kernel. An agent given only the schema writes a spec that validates. The Saga spec passes as `industrial`, and fails when a requirement loses its origin |
| **2. Result.Map vertical in C#** | Steps 3 to 14 for `contract`: every tool T3 to T17 of §6.1 in the C# pack, deterministic only. `rac mcp` and `rac next` | One command per transformation, each runnable alone. The scaffolded solution compiles and starts red. The five Map defects are detected by the right AC. RAC206 and RAC207 active |
| **3. Chain and extension, first cut** | `rac chain`, `rac lsp`, `rac render`, `rac approve`, VSIX: chain from a line, CodeLens, navigation both ways, tool commands. Authoring assistance without AI: completion, snippets, links, quick fixes, decision CodeLens, live oracle | From `Result.cs:17`, obtain the chain of §9.3 down to the property and mutation reports. Write `AC-MAP-003` from an empty feature with completion and Tab only. Resolve a mapping decision from its CodeLens |
| **4. Agent loop** | `rac init --agents`: MCP configuration, instruction files, permission rules. `rac prompt`, headless `--assist`. In the editor: hand-over to the agent's panel, inline suggestions, completeness proposals, `@rac` chat participant | From one sentence of intent, an agent drafts the Result.Map spec, the solution engineer approves it, and the agent reaches a green gate without touching protected paths. It stops on a contradictory spec. An edited criterion ends `unvalidated`. A forged approval fails the gate |
| **5. Complete Result in C#** | `invariant` formalism, other operations, fuzzing, lock file, `rac impact`, `rac scaffold --diff`. Relations between requirements, requirement attributes, policy by priority, lifecycle and assurance level | Per-operation matrix with no ignored obligation. A new operation is scaffolded as a patch. A change to a refined requirement sends its refinements back to approval. A `proposed` requirement is reported and does not block |
| **6. Result in TypeScript** | TypeScript pack: all language-specific tools, `@rac/ts`, gap filling in the extension | Same corpus replayed. Complete chain from a TypeScript line. Package shipped without RaC |
| **7. Result in Rust** | Rust pack: all language-specific tools, crate `rac`, gap filling in the extension | Same corpus replayed. Complete chain from a Rust line |
| **8. Builder** | `scenario` formalism and state invariants, skeletons for stateful objects, in C# then TS and Rust | Missing title, ordering error and shared list detected. Kernel unchanged |
| **9. Saga** | `process` formalism, deterministic simulator, skeletons for handlers and ports, in C# first. Relations between features, toggles, configurations, toggle mutant | Duplicate, lost reply and recovery replayed. Missing or double compensation detected. The retry toggle is verified enabled and disabled, and an inverted flag is detected. Kernel unchanged |
| **10. Industrialisation** | Evidence signing, CI provider, HTML report, waivers, ID migration, `rac scaffold spec` | CI decision reproduced from the artefacts alone. A fourth spec (LRU cache) added with no new formalism |
| **11. Industrial proof** | Assurance `high` on Saga in C#: coverage counted from criterion tests over the whole deliverable, classification of unreached code, co-signed approvals, artefacts with signed digests, `measure` formalism with a declared environment, `rac baseline`, `rac export` with ReqIF, `rac selftest` | A line reached by no criterion test blocks until it is classified. An edited record makes its requirement `unvalidated`. A slowed handler fails its measure. One signature is refused where two are asked. A baseline is verified offline, from its artefacts alone |

**Proof of feasibility**: phases 0 to 9. It is achieved when Result runs in the three languages, Builder and Saga run at least in C#, and the kernel has not changed since phase 1.

**First useful milestone**: phases 0 to 4. One spec, one target, one tool per transformation, the chain visible from a line, an agent, a green gate.

**Industrial milestone**: phase 11. It is what RaC is for (§1). It comes last only because it needs the whole chain: its schema rules exist from phase 1, and its policy from phase 5.

## 15. Risks and points to check

| Point | Answer |
| --- | --- |
| Incomplete navigation by language extensions (Rust macros, erased types in TS, overloads in C#) | No longer a blocking risk: the RaC extension navigates from the index. Phase 0 lists the exact gaps per language |
| Rust witness expression hard to extract | Check in phase 0 that the rust-analyzer semantic index gives the targeted symbol. Fallback: a path written next to the expression, checked by `rac trace` |
| Ambiguous `nameof` binding in C# | Parameter types as an argument, resolved symbol shown by the extension |
| Forgotten bindings, since nothing is visible in the deliverable | Bindings are scaffolded. RAC204 on any unbound public symbol, CodeLens "no criterion" |
| Scaffold conventions that do not fit a codebase | Conventions are data in the pack and can be overridden in `rac.yaml`. Open decisions are explicit |
| Scaffolded code drifting from the spec | `rac scaffold --diff` after each spec change. The adapter stops compiling when the API diverges from the mapping |
| A wrong mapping accepted because an agent wrote it | Mappings stay `draft` until the solution engineer approves them. RAC109 rejects a mapping that weakens the contract |
| AI content accepted without thought in a spec | Suggestions are type-checked before display. Any change to a spec is unapproved until `rac approve`, which shows the rendered semantic changes |
| The same agent writes the spec and the code: one misunderstanding passes every test | The rendered spec is read and approved by the solution engineer. Examples are recomputed by the oracle. Spec mutation and injected defects (§12). Optional review of the spec by a second model |
| The agent approves its own spec | Approval is signed with a key that needs the person's presence, and verified in CI (§11.2). Local deny rules are only a convenience |
| An agent channel disappears or its terms change: headless login, extension commands | RaC depends on none of them, since the agent calls `rac` and not the reverse. Channels are listed with their status in §9.7 and re-checked in phase 0 |
| YAML read differently by two parsers: YAML 1.1 booleans, duplicate keys | RAC100 and RAC124. The schemas are tested against every example of this plan |
| Toggle combinations multiply the runs | The default policy adds one configuration per toggle. `pairwise` and `all` are opt-in. A criterion runs only in the configurations where it applies |
| Toggles that never die | `expires` is required for release and experiment toggles, and the gate fails after the grace period (RAC146) |
| A toggle used to hide a failing criterion | A toggle and every `where` are approved like a requirement. The toggle mutant shows a toggle that changes nothing |
| Relations used as decoration | Each relation changes a status or an approval (§2.6). A relation with no effect is not in the kernel |
| A lighter style used to escape rigor | The style and the assurance level are approved and enter the hash. `high` and `critical` need `industrial` (RAC152). A policy can forbid the lighter styles |
| Co-signature without real independence | RaC checks two keys and says so. The independence of the two people is the organisation's (§11.2) |
| No MC/DC collector for a target | `critical` is unreachable there, and the gate says `inconclusive`. Phase 0 lists the collectors |
| Measures that vary from one run to the next | Declared environment, raw samples kept, consecutive runs, `inconclusive` outside the environment (§3.5) |
| Proof resting on documents that nobody replays | Artefacts are counted and published separately. Their digest is signed, and a changed record is `stale` (§2.11) |
| Classifications used to wave code through | "Dead" means removed, "deactivated" is checked from the toggle, "defensive" is a signed waiver that names an invariant (§2.12) |
| RaC taken for a qualified tool | It is not. §12.5 gives the argument and the kit, and leaves the decision to the project and its authority |
| A standard's vocabulary read into RaC's: "derived", "level" | §2.12 states the differences. `correspondsTo` in the policy is the project's claim, not RaC's |
| Stale index in the editor | Timestamp and source digest compared at each display |
| Expression language growing | Count the `manual` criteria. Add a construct only on recurring need |
| `process` formalism more costly than expected | Limit it to the in-memory simulator for the proof of feasibility |
| Kernel contaminated by a pattern | Review at each phase: any new kernel field must serve the four specs |
| Illusion of conformance | Injected defects, unexercised generators and inconclusive obligations published |
| Cost of mutation and fuzzing | Measure in phase 0. Separate fast feedback from the full campaign |
| Fragile tool reports | Pinned versions, readers tested on the sample reports |

## 16. Vocabulary and origin of terms

Terms come from four practices: Domain Driven Design (DDD), Test Driven Design and its extensions (TDD, BDD, ATDD), Model Driven Design (MDD) and Design by Contract (DbC).

| Term in RaC | Origin | Meaning in this plan |
| --- | --- | --- |
| Metamodel | MDD | The traceability kernel and the formalisms: what defines how to write a spec |
| Spec | MDD (platform-independent model), Specification by Example | The requirement model of a component, in YAML |
| IR | MDD (abstract syntax) | The resolved and typed spec, produced by `rac compile` |
| Mapping | MDD (PIM to PSM mapping) | Correspondence between a spec and the API of a target |
| Transformation, generated code | MDD (model to code) | Requirement types, adapters, acceptance tests and evidence generated per target |
| Scaffold | Software tooling | One-time bootstrap whose output is then owned by the implementer |
| Target pack | MDD (platform description) | The conventions and templates of one language |
| Binding | MDD (trace link), SysML "satisfy" and "verify" relations | Typed reference: a symbol realises a criterion (`implementedBy`), a test verifies it (`verifies`) |
| Ubiquitous language | DDD | The `language` section: everything the criteria of a spec can name |
| Value Object | DDD | A type of `language.types`, without identity |
| Bounded context | DDD | An autonomous actor of a `process` |
| Command, event | DDD (Command, Domain Event) | The messages of a `process` |
| Saga, process manager | DDD | The pattern checked by the `process` formalism |
| Invariant | DbC, DDD | A rule that always holds: algebraic (law) or state (aggregate invariant) |
| Precondition | DbC | Obligation of the caller, declared by `requires` |
| Postcondition | DbC | What the operation guarantees: `then` of a contract, `ensures` of a transition |
| Given / When / Then | BDD | Shape of the `contract`, `scenario` and `process` criteria |
| Scenario | BDD | Series of steps played on one instance |
| Example | Specification by Example | Concrete case written in the spec, always replayed |
| Acceptance test | ATDD | Test generated from a criterion, existing before the implementation |
| Unit test | TDD | Test written by the implementer, never used as an oracle |
| Red, green | TDD | `failed` then `verified` decision of the gate in the implementation loop |
| Test double | xUnit Test Patterns | Tabulated *stub*, call *spy*, *fake* message bus |
| Property, generator | Property-based testing | `property` obligation and `generators` section |
| Oracle | Software testing | IR interpreter that computes or judges the expected result |
| Model-based testing | MDD applied to testing | The oracle of a `scenario`: a state model executed alongside the code |
| Adapter | Hexagonal architecture | Generated code that calls the deliverable according to the mapping |
| Deliverable | Software testing (system under test) | The shipped project. It references nothing from RaC |
| Obligation | Formal methods (proof obligation) | Concrete check derived from a criterion: `example`, `property`, `fuzz`, `measurement` |
| Corpus | Fuzzing | Serialised cases and expected results, replayed in each target |
| Gate | Continuous integration (quality gate) | Conformance decision, explained |
| Evidence | Assurance cases | Reports of a reference run, generated as types |
| Chain | RaC | Complete path from a requirement to its evidence, in both directions |
| Kit | RaC | RaC library of a target: binding types and test tooling |
| Solution engineer | AI-assisted engineering | The single human role. States the intent, reads, corrects and approves. Replaces the product owner and the developer |
| Agent | AI-assisted engineering | The AI coding agent of the solution engineer. Drafts, implements and runs the tools. Never approves |
| Approval | Configuration management (baseline) | Signed acceptance of a semantic hash by the solution engineer, recorded in the lock file |
| MCP server | Model Context Protocol | `rac mcp`: the tools of the chain, offered to any agent |
| Refines | UML and SysML «refine» | A requirement states another more precisely |
| Part of | SysML containment | A requirement is one piece of another. `contains` in a Mermaid requirement diagram |
| Derived from | SysML «deriveReqt» | A requirement obtained from another by analysis |
| Requires, excludes | Feature modelling (cross-tree constraints) | Dependency and incompatibility between features |
| Toggle, toggle point | Feature toggles | Switch of a feature, and the place in the code that reads it |
| Configuration | Product-line engineering (product) | One assignment of every toggle, valid for `requires` and `excludes` |
| Binding time | Product-line engineering | When a toggle is decided: `build`, `startup` or `runtime` |
| Lifecycle | Requirements management | `proposed`, `active`, `deprecated`, `retired` |
| Priority | MoSCoW | `must`, `should`, `could`, `wont` |
| Statement pattern | EARS | The sentence shapes of a requirement: five patterns and their combination (§2.8) |
| Verification method | Systems engineering | `test`, `analysis`, `inspection`, `demonstration` |
| Well-formedness rule | UML, OCL | A constraint of the metamodel, raised as a `RAC` diagnostic |
| Style | UML (profile: constraints added to a metamodel) | `simple`, `business` or `industrial`: how requirements are written, and what is mandatory |
| User story | Agile practice (Connextra template) | The statement shape of the `business` style |
| Assurance level | Safety standards (DAL, ASIL, SIL) | `basic` to `critical`: how much proof the gate asks |
| Requirement level | Systems engineering | `stakeholder`, `system`, `software`. Criteria are the level below |
| Origin | Requirements traceability | The `source` a requirement reaches, directly or through its parents |
| Artefact | SysML (element that satisfies or verifies a requirement) | A design element or a verification record, with a reference and a signed digest |
| Independence | Safety standards | A second signer on approvals, from assurance `high` |
| Measure, scale, meter | Planguage | The `measure` formalism: what is measured, how, and the bound |
| Structural coverage, MC/DC | Software testing, avionics | Lines, branches and conditions reached, counted from criterion tests |
| Dead, deactivated, defensive code | Avionics practice | Classifications of the code that no criterion test reaches (§2.12) |
| Baseline | Configuration management | A named, signed set of what was verified |
| Audit pack, traceability matrix | Certification practice | `rac export`: the chain in both directions, for a baseline |
| Qualification kit | Tool qualification | `rac selftest` and its fixtures |

Terms set aside because they already have another meaning in these practices:

| Term set aside | Established meaning that caused confusion | Replaced by |
| --- | --- | --- |
| Projection | Read model built from events (CQRS) | Transformation, generated code |
| Profile | Extension of a UML metamodel | Mapping |
| Domain, for a set of values | The business domain (DDD) | Generator |
| Law | Uncommon outside functional programming | Algebraic invariant |
| Trace, for a formalism | Requirement traceability | Process |

**After the foundation** — formal proof adapters with explicit assumptions, integration runs of sagas on real services, other case studies (monetary amounts, state machines, rate limiting, serialisation).
