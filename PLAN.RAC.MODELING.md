# SysML first — one system, several UML software designs

**Proposal, 2026-12-20.** Start with a system that exists only in SysML. Allocate its responsibilities to software, derive one UML design per software unit and generate code from each design in one or more languages. A change in code can propose a UML change. A change to a shared UML contract can propose a SysML change. Each proposal goes to the owner of the affected fact.

**First deliverable.** On a clean checkout with no product assembly, resolve a Saga system model and produce two UML models, Orders and Payments, plus one shared UML package. Open both in a second UML tool. Rename a shared message in SysML and show exactly which UML elements change. This is the first milestone, ahead of code generation or a diagram editor.

```mermaid
flowchart TD
    S["Saga.sysml · system and allocations"]
    S <-->|"derive / propose"| K["Contracts.uml · shared messages"]
    S <-->|"derive / propose"| O["Orders.uml · coordinator"]
    S <-->|"derive / propose"| P["Payments.uml · adapter"]
    O -->|imports| K
    P -->|imports| K
    O <-->|"generate / inspect"| C["C# or Rust"]
    P <-->|"generate / inspect"| L["PHP or PowerShell"]
```

The language choices are illustrative. Changing a target language leaves the system allocation and both UML designs intact. Every target also receives the contract types it uses.

## 1. What changes in the previous plan

| Previous assumption | Where it fails | Decision |
| --- | --- | --- |
| C# is the only source and SysML text input can wait. | A system engineer needs a compiled product before defining the system. | Accept an authored `.sysml` project first. Preserve existing C# workspaces as a separate entry point. |
| A product class diagram covers the design. | A single system can involve devices, people and several programs that share contracts. | Select software explicitly. Separate allocation, design, diagram and language choices. |
| `TraceGraph` and `ProductModel` hold everything needed. | Neither represents a typed port on a specific part usage, an allocation or a state transition. | Keep resolved SysML and UML semantics through the transformation. Adapt them to the existing types at their boundaries. |
| Each notation can be converted back without loss using tags. | A PHP method may represent a property. A Rust enum may represent an interface family. A hand-written method body rarely identifies a system requirement. | Record the rule and identity behind each projection. Admit reverse edits only where the mapping is unambiguous. |
| A round trip through one library proves interchange. | Reader and writer can share the same bug. Identical XML can still contain broken references. | Resolve the complete exported model set independently and compare semantic facts. |

The distinction is a useful division of work for RaC. UML can also describe systems. SysML can include software. **The architectural decision is which responsibilities belong to which programs.** A list of requirements alone cannot determine that split.

### Standards baseline

Use the latest formal OMG editions checked on 2026-12-20. Pin the exact specification artifacts, libraries, tool versions and checksums used for a workspace. Upgrade them together through the interoperability tests in §7.

| Baseline | Role in RaC |
| --- | --- |
| [SysML 2.0](https://www.omg.org/spec/SysML/2.0) and [KerML 1.0](https://www.omg.org/spec/KerML/1.0) | Textual authoring, definitions and usages, requirements, behavior, allocations and standard libraries. Use the [language specification](https://www.omg.org/spec/SysML/2.0/Language/PDF), including §§8.3.15 and 8.4.11 for allocations. |
| [UML 2.5.1](https://www.omg.org/spec/UML/2.5.1) | Components, interfaces, classes, data types, operations, interactions and state machines. |
| [XMI 2.5.1](https://www.omg.org/spec/XMI/2.5.1) | Exchange UML semantic elements and cross-resource references. Test layout exchange separately if needed. |
| [Systems Modeling API and Services 1.0](https://www.omg.org/spec/SystemsModelingAPI/1.0) | Optional future repository integration. Local use requires no server. |

The [OMG transformation specification](https://www.omg.org/spec/SysML/2.0/Transformation/PDF) covers SysML v1 to v2. The SysML 2.0 ↔ UML 2.5.1 rules below are RaC design choices. Publish the exact subset supported in each direction. Parsing a file makes no claim of full language conformance.

## 2. Decide ownership before generation

A **UML plan** is the software design of one independently targeted unit. Each plan has a stable ID, a system scope, owned UML elements, imports, design decisions and zero or more build targets. Component, class, sequence and state machine diagrams are views of those same elements. Creating another view never creates another program.

| Authored input | Owns | Derived output |
| --- | --- | --- |
| `models/system/*.sysml` and pinned imports | System boundary, requirements, parts, actions, allocations, exchanged data, constraints, verification intent | Resolved system, trace links and software obligations |
| `models/plans.yaml` | Which allocated usages form each software unit, external boundaries, shared package owners, mapping choices, target profiles and output roots | Dependency graph and build order |
| `models/design/<plan>.uml` | Software refinements such as internal classes, local operations, patterns and explicit realizations of obligations | Effective UML design together with derived elements |
| Target source trees | Algorithms, private details, tests and platform bindings | Observed public declarations and execution evidence |

Keep authored UML refinements optional. Store them as a separate package referencing stable derived IDs. Persist reviewed bindings from obligations to realizations in the plan manifest. Reject a refinement that changes an inherited contract until the contract owner accepts a proposal. Regenerate the combined exchange files under `.rac/models/`. Never rely on that [ignored directory](.gitignore) to recover authored work.

Commit identity bindings, transformation versions and the last accepted correspondence data under `models/`. Store only the normalized fields needed for comparison, with source revisions and hashes. Rebuilding derived files from committed inputs must work after clearing the cache.

### How to split one system

1. Resolve the whole SysML import graph with its libraries. Keep the definition, usage, containing usage path, effective type, multiplicity and source location distinct. Two parts typed by the same definition may serve different programs.
2. Follow explicit SysML allocations from responsibilities to parts. The manifest groups the selected software usages into plans. Classify other targets as external, physical, human or deliberately deferred. A required responsibility with no disposition blocks release. Report every exclusion.
3. Give each exported contract one owner. Import it by ID wherever used. Check endpoint direction, type, multiplicity, units and version compatibility. Reject overlapping ownership and missing providers unless an external provider is declared. Multiple realizations require an explicit policy.
4. Sort package dependencies. Extract shared types into a named contract package when approved. A runtime conversation can be cyclic. An unresolved build cycle blocks generation and reports the dependency path.
5. Produce the UML elements, apply reviewed refinements, validate the full set and then select language profiles. A unit without a target still yields a useful UML design.

### Acceptance example — Saga

Use [the retry requirement](examples/Saga/Saga.Rac/Saga.Requirements.cs#L85), [its checks](examples/Saga/Saga.Rac/Saga.Specification.cs) and [the message shapes](examples/Saga/Saga.CSharp/OrderSaga.cs) as reference material. The existing example has one in-memory coordinator. The proposed payment adapter and distribution boundary are new design decisions for a separate fixture.

This proposed `models/plans.yaml` excerpt shows the split. The `usage` and `items` values reference persistent IDs bound to SysML elements. The allocations themselves remain in SysML.

```yaml
schema: 1
system: system/Saga.sysml
external: [part-inventory]
packages:
  - id: contracts
    name: Contracts
    items: [item-request-payment, item-payment-rejected]
plans:
  - id: orders
    name: Orders
    usage: part-orders
    imports: [contracts]
    targets: [csharp, rust]
  - id: payments
    name: Payments
    usage: part-payments
    imports: [contracts]
    targets: [php, powershell]
```

Changing the targets array changes the builds. Moving the retry responsibility to Payments requires editing the allocation in SysML. Renaming a plan changes its display name while its ID and trace links stay stable.

| System facts in the fixture | UML output and observable check |
| --- | --- |
| `orders` owns the retry decision. When enabled, retry once after the first rejection. Ignore stale rejections. | `Orders.uml` owns a coordinator and its handling operation. Trace `SAGA:REQ-006` through the allocated action to that operation. Keep `SAGA:OP-HANDLE` as the existing RaC binding. |
| `payments` processes a payment request and reports rejection for the relevant attempt. | `Payments.uml` owns the adapter and its receiving interface. It imports the request and rejection types. It owns no retry policy. |
| Two directional flows carry `RequestPayment(OrderId, Attempt)` and `PaymentRejected(OrderId, EventId, Attempt)`. | `Contracts.uml` owns both data types once. Both plans reference the same two IDs. A wire binding defines field names, integer bounds and missing-value rules before cross-language testing. |
| Inventory receives `ReleaseStock` after final rejection. The fixture declares inventory external. | Show the boundary and its outgoing message. Generate no inventory project. |
| The verification case linked to `SAGA:AC-RETRY-001` exercises the retry rule. | Keep the verification link and create a pending test. Only a scoped run against a specific build can supply a verdict. |

In the behavior milestone, model the scenario explicitly. For retry enabled, rejection of attempt 1 produces request 2, another rejection of attempt 1 produces nothing, and rejection of attempt 2 produces one release. For retry disabled, the first valid rejection produces a release. Check both traces in the UML interaction and the implemented coordinator. A message list by itself supplies no timing or ordering guarantee.

## 3. Transformation rules

### SysML ↔ UML

Each rule returns the elements it produced, their source links and diagnostics. Report the outcome for every in-scope fact as exact, represented by an explicit convention, retained at source only, or blocked. Include the rule version, source span, affected plans and suggested resolution. An unsupported fact that changes the meaning of a required contract blocks that target.

| Resolved SysML fact | Forward rule | Reverse limit |
| --- | --- | --- |
| Allocated software part usage | Create or bind a UML component and its package. Keep the definition and usage IDs. | Moving a component proposes a plan change. Changing responsibility requires a reviewed allocation edit. |
| Ports, interfaces, connections and flows | Bind UML ports to provided or required interfaces using the declared endpoints. Model message flows separately from synchronous calls. | An endpoint edit must validate against both peers. A class reference alone establishes no system connection. |
| Item or attribute with declared value semantics | Map to a UML data type, enumeration or primitive with typed properties. Use a class for identity when explicitly specified. Preserve bounds, order, uniqueness, units and constraints. | A change to a shared field goes to its owner. Reject implicit unit conversion or a narrowed range without a policy. |
| Allocated action with typed parameters | A declared call binding yields an operation with directions and return mapping. A message binding yields a signal and reception or an explicitly designed handler. | Only a traced signature can propose an action change. A helper method remains local. |
| Explicit states, transitions, guards and ordered scenarios | Map the supported subset to a UML state machine or interaction. Preserve triggers, guards and ordering. | Unmapped concurrency, time or execution semantics stay in SysML and block claims of behavioral equivalence. |
| Requirement, satisfaction assertion, verification case | Keep the full statement, subject and distinct links in the system. Trace them to UML realizations and test IDs. | UML realizations and passing tests do not create or rewrite satisfaction assertions. |
| Physical part, stakeholder, risk or RaC feature | Keep its original meaning and show relevant context at software boundaries. | Require an explicit binding to introduce a software element. |

### UML ↔ language

Build a `ProductModel` per code-bearing package from the effective UML design. Use the existing [type model](src/RaC.Scaffold/Model/ProductModel.cs) for the subset it represents. A component can own many classes. Require a realization for every implementable operation before generating a target. A component alone supplies no class API.

| UML design | Mapping to the current generator |
| --- | --- |
| Class, interface, enumeration, explicitly record-like value type | `Class`, `Interface`, `Enum`, `Record`. Preserve generalization and interface realization separately. |
| Property or directed association end | Select field, property or reference explicitly. Distinguish optionality from nullability, and ordered collections from sets. Preserve association identity in UML. |
| Operation and parameters | Map names, visibility, parameter direction, return type, overload ID and operation binding. Require a policy for multiple outputs. |
| Template parameters, constraints and concrete bindings | Map supported bounds and type arguments. Carry target-only spelling, async conventions and extensions in the relevant target binding. |
| State machine, interaction, constraint or timing budget | Generate traceable test obligations where specified. Keep behavioral models intact. A scaffolded body must fail visibly until implemented. |

Code readers compare observed declarations with **the expected output for that target**. Store the original UML ID and the target-specific transformation for each symbol, including one-to-many expansions. Start with names, public signatures, typed fields and enum literals. Keep unsupported language constructs visible in the report.

| Adapter | Forward behavior to test | Reverse evidence required |
| --- | --- | --- |
| [C#](src/RaC.Templates.CSharp/CSharpTransformer.cs) | Generate product sources and a buildable project. | Roslyn symbols for partial types, overloads, generic arity and nullability. Compare with the [existing compiled round trips](tests/RaC.Scaffold.Tests/CSharpTransformerTests.cs). |
| [PHP](src/RaC.Templates.PHP/PhpTransformer.cs) | Readonly records, property accessors, renamed overloads and PHPDoc templates. | Static syntax and PHPDoc plus recorded bindings. Missing template information stays unknown. |
| [Rust](src/RaC.Templates.Rust/RustTransformer.cs) | Structs, traits, closed enum families and borrowed parameters. | Static declarations plus mapping records for traits and families. Flag macro-generated or configuration-dependent APIs that cannot be resolved. |
| [PowerShell](src/RaC.Templates.PowerShell/PowerShellTransformer.cs) | Module declarations and the companion C# types under `Types/`. | Parse the PowerShell AST and companion C# together. Never import a module to inspect it. |
| Python and TypeScript | Reuse both existing writers after their fixtures pass. | Enable reverse support separately after testing annotated and ambiguous declarations. |

For a shared package, generate a dependency in each selected language and bind the consuming project's dependency version. Test the agreed wire representation with the same valid and invalid payloads on both sides. Matching type names provide no transport, serialization or compatibility guarantee.

## 4. Synchronize without losing work

**Identity.** Assign an immutable project-scoped ID to each tracked definition, usage, relationship, UML element and realization. Preserve incoming persistent IDs with their origin. For text, persist a RaC ID in validated metadata or an explicit binding with a source anchor. Names, short names, file paths and signatures are lookup hints. Require explicit reconciliation if the anchor disappears or duplicates. Never silently match by name.

**Trace.** One correspondence record holds source ID(s), target ID(s), role, plan, rule and version, target profile, accepted field values on both sides and current locations. Give generated elements deterministic IDs from stable source IDs, plan, role and a persistent discriminator. Shared definitions use the shared owner's ID. Keep removed IDs as tombstones. File ownership and symbol identity are separate concerns.

**Update protocol**

1. Read the last accepted baseline, current owner and observed projection. Compare normalized fields per correspondence. Without a baseline, show a proposed initial binding and require review.
2. Accept identical edits once. Regenerate a changed owner into unmodified derived fields. Route an observed-only change to its owner as a proposal. Combine independent edits only if the resulting model validates. Conflicting edits to the same field, deletion versus modification, missing IDs and ambiguous mappings block apply.
3. For code → UML → SysML, inspect each boundary separately. A design-local change stops in UML. A system contract change lists every affected producer, consumer, target and check before approval. Recompute all affected designs from the proposed inputs and verify that the requested change survives regeneration.
4. Preview semantic changes, losses and file diffs together. Recheck input versions and dirty buffers before writing. Stage all workspaces, validate them, then apply with a recovery journal. Restore prior bytes on failure and advance the baseline last. Refuse stale previews. Never silently delete files.
5. Preserve hand-written bodies and comments. Update existing user-owned declarations only through a reviewed syntax-aware patch. Where no safe patcher exists, show the required change and leave the target out of sync. Do not mark it synchronized until a fresh read confirms it.

| Change to the Saga fixture | Required outcome |
| --- | --- |
| Rename `Attempt` in SysML with its ID intact. | One shared property rename, both consumers in the impact report, no drop and recreate. Preserve the wire key unless a separate migration is approved. |
| Add a private cache in PHP. | No UML or SysML proposal. The next generation preserves the implementation. |
| Add a public, design-local operation in C#. | Propose an Orders refinement only. An explicit binding is required to make it a system obligation. |
| Change a traced message field in Rust. | Propose a Contracts change, then a system change if the field is system-owned. Revalidate PHP and every other consumer. |
| Narrow that field in SysML while PHP changes it to text. | One conflict at the field, all affected writes blocked, baseline unchanged. |
| Import an unmodified export or run generation twice. | Zero semantic edits, zero rewritten files and no identity churn. |

## 5. Integrate with RaC

Keep the existing `rac model --spec` and `rac scaffold --spec` behavior in [ScaffoldCommands](src/RaC.Cli/ScaffoldCommands.cs). The C# ownership rule in [PLAN-Bidirectional](PLAN-Bidirectional.md) and [PLAN-Scaffolding](PLAN-Scaffolding.md) continues to govern those workspaces. Opt into the new path with a system manifest. Never let both paths own the same output tree.

| Proposed boundary | Responsibility and reuse |
| --- | --- |
| `RaC.Interchange.Sysml` | Read, resolve and validate text with its imports. Retain source spans and support localized edits. Isolate library types. Add KPAR or JSON interchange only after text works. |
| `RaC.Interchange.Uml` | Load and write UML packages, stable references and XMI. Preserve unrelated external content or refuse a destructive rewrite. |
| `RaC.Modeling.Transformations` | Pure allocation, projection, trace and change planning over the supported semantic elements. No editor, file writes or dependency on a compiled specification. |
| [TraceGraph](src/RaC.Graph/TraceGraph.cs) and [frontend](src/RaC.Frontend/StaticReader.cs) | Expose compatible nodes, edges and locations. Keep requirement text and detailed mapping records alongside the graph. Use separate impact traversal for cross-plan changes. Keep test evidence tied to its build and scope. |
| [ScaffoldModel](src/RaC.Scaffold/Model/ScaffoldModel.cs), [profiles](src/RaC.Scaffold/Profile.cs) and [transformers](src/RaC.Scaffold/ITransformer.cs) | Supply criteria, product and dependency versions directly. The current [ModelBuilder](src/RaC.Modeling/ModelBuilder.cs) evaluates a trusted specification. Avoid it on the modeling path. |
| [FilePlan](src/RaC.Scaffold.Files/FilePlan.cs) and [FileWriter](src/RaC.Scaffold.Files/FileWriter.cs) | Reuse collision checks, preview, hashes and scaffold ownership. Add coordination across workspaces. Preserving an existing scaffold does not prove its signature is current. |

**C# needs a dedicated product profile.** The current [C# profile](src/RaC.Templates.CSharp/CSharpProfile.cs) inherits `WritesProduct = false` and the existing CLI excludes C# from `all`. Reuse `CSharpTransformer.Project` in a new profile with project files, dependency references and tests. Leave the legacy default unchanged.

For an existing product, first import its observed public structure into a proposed UML design. Bind it to selected SysML obligations, list gaps and obtain a clean preview before adopting it. Never fabricate requirements from source code. Keep unbound software designs usable for standalone UML ↔ language work.

## 6. Proposed workflow

The following commands describe a future CLI contract. Checks and previews run in memory by default. Only an explicit apply may update files or the accepted baseline.

```text
rac design check models/plans.yaml
rac design derive models/plans.yaml --diff
rac design generate models/plans.yaml --plan Orders --target csharp --diff
rac design inspect models/plans.yaml --from uml --plan Payments --diff
rac design inspect models/plans.yaml --from rust --plan Orders --diff
rac design apply models/plans.yaml --proposal <reviewed-token>
```

All preview commands should support machine-readable diagnostics and return a proposal token containing the operation, selection and digest of the proposed changes and inputs. Apply recomputes that proposal with the same selection and checks the digest. CI should distinguish a clean result, pending changes, conflicts and invalid inputs. A selected plan limits generation, never the impact analysis.

The editor uses the same operations through [the language server](src/RaC.Frontend/Server/LanguageServer.cs). Show the system boundary and allocations first, then open a plan's component, class or behavior view. Navigate from a requirement to its action, design, code and tests in either direction. Keep layout local. Preview edits against versioned unsaved buffers and undo a reviewed edit as one operation.

## 7. Delivery sequence and release gates

Each stage adds fixtures and regression tests before expanding the supported subset. **M0–M2 deliver the first useful system-to-design workflow.** M3–M4 prove bidirectional editing on one language before scaling it out.

| Stage | Work | Evidence required to finish |
| --- | --- | --- |
| M0 · SysML text | Build a standalone Saga fixture under `tests/RaC.Modeling.Tests/Fixtures/Saga/`. Add imports, two software usages, an external participant, typed flows, an allocated action, requirement, satisfaction and verification links. | Two independent tools resolve the fixture with pinned libraries. An unresolved type and duplicate binding produce located errors. The test needs no product project. |
| M1 · Allocation | Implement the manifest, identity records, ownership checks and dependency sort. | Exactly two software plans, one shared package, one external inventory boundary. A reused definition with two usages stays distinct. Missing or competing owners block generation. |
| M2 · UML exchange | Produce the three UML resources, their trace report and component and contract views. | An independent UML reader resolves every reference from a relocated directory. Verify the two message IDs, endpoint directions, operation binding and requirement trace. Re-import yields no changes. Repeat after a rename. |
| M3 · C# generation | Add the product profile, dependency projects and pending verification scaffolds. | Build Orders and Contracts from UML with no original C# inputs. Read back the supported API. An unimplemented check fails for the expected reason. Running twice changes no files. |
| M4 · Both reverse boundaries | Implement static C# inspection, UML change proposals, localized SysML text edits and recovery. | Run every applicable §4 scenario, including a C# contract change propagated through UML to SysML and back to both plans. Exercise stale inputs and an injected failure after the first write. Preserve unrelated bytes. |
| M5 · Other languages | Add PHP, Rust and PowerShell one at a time, then Python and TypeScript. Track read and write support independently per profile. | Per language, compile or lint, run pending checks, detect one mapped public edit, reject one ambiguous edit and preserve a private change. Exchange payloads between Orders and Payments in different languages. |
| M6 · Behavior and editor | Add the explicit Saga state and interaction subset, then editable views and trace navigation. | Verify enabled, disabled and stale-rejection scenarios. An unsaved change updates the affected views. Undo restores the prior state. Existing views and C# workflows pass unchanged. |

### Tool selection and verification

- **M0** — Evaluate [SysML2Tools](https://github.com/demaconsulting/SysML2Tools) for .NET text processing against the [SysML v2 pilot implementation](https://github.com/Systems-Modeling/SysML-v2-Pilot-Implementation). Test the OMG Simple Vehicle example for independent input alongside the smaller fixture. Compare resolved facts and diagnostics. If the .NET reader misses essential semantics, try an isolated pilot adapter and retain an independent checker. Keep text authoring mandatory.
- **M2** — Probe [uml4net](https://github.com/STARIONGROUP/uml4net) for construction, external references, stable IDs and round trips. Cross-read with [Eclipse UML2](https://projects.eclipse.org/projects/modeling.uml2) or an independent UML tool. Record the exact dialect and any resource mapping required. Test an independently authored model in the opposite direction.
- **Before adopting a dependency** — Record tested versions, redistribution terms for code, metamodels and libraries, supported constructs and observed losses. Evaluate [SysML2.NET](https://github.com/STARIONGROUP/SysML2.NET) separately for archive or structured interchange. Keep unverified capabilities out of the support matrix.
- **Continuous checks** — Integrate semantic fixtures with [Test-Solution.ps1](scripts/Test-Solution.ps1). Add `scripts/Test-ModelInterchange.ps1` and its module for independent tools. Compare normalized facts and stable IDs across tools, deterministic bytes within a pinned writer and exact source preservation outside accepted edits. Include wrong units, multiplicities, broken imports, orphaned refinements and conflicting deletions.
- **Regression checks** — Retain [existing product fixtures](tests/RaC.Scaffold.Tests/Models), particularly Result's generic types and Saga's optional return. Use [Test-RacServer.ps1](scripts/Test-RacServer.ps1) and [Test-Extension.ps1](scripts/Test-Extension.ps1) when editor integration lands. Document supported mappings, migration and known losses alongside each release.

**Definition of done for a bidirectional mapping.** An unchanged round trip is empty. A supported change survives regeneration in both directions. An ambiguous change names the unresolved decision and writes nothing. Facts outside the mapping survive untouched. Advertise this guarantee per tested rule and target, never for a whole language by implication.
