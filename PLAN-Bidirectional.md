# Code and diagram in both directions

**Proposal.** Make the [RaC diagram editor](tools/vscode-rac/README.md) and the C# source two live views of the same declarations. A change typed in C# appears in the diagram within a second, without a build or a check run. A change made in the diagram becomes a C# edit computed by Roslyn, applied like any refactoring and undone like one. Test results stay where they are today, in the trace that RaC.Checks writes, and are marked stale box by box instead of as a whole.

The plan is implemented as of 2026-12-18; §13 says where the implementation differs and what is not verified yet. §1 describes the state before it. It follows [PLAN-CSharp.md](PLAN-CSharp.md) §3.5 (open work: workspace discovery, incremental indexing) and §4 (read Roslyn symbols, never run the specification), and milestone 5 (analyzer fixes, navigation). It implements the `rac lsp` of [PLAN.md](PLAN.md) §9.6 for C#.

## 1. Where it stands

| Direction | Today | Limit |
| --- | --- | --- |
| Diagram → code | [source-edit.js](tools/vscode-rac/source-edit.js) finds the class with regular expressions, after blanking comments and strings, and adds or removes an entry such as `ISatisfies<REQ_003_…>` in its base list. [workspace.ts](tools/vscode-rac/glsp/workspace.ts) applies the edit and saves the file. Renames go through the C# language service. | No symbols: an alias, a `global using`, a qualified name or a second partial declaration is missed or edited in the wrong place. Every edit saves the file. The rules about which kinds a relation joins live in JavaScript. |
| Code → diagram | The diagram reads `.rac/trace.net*.json`. After any edit, from the diagram or the keyboard, the trace is stale until RaC.Checks has built and run everything again: about a minute and a half per framework, three and a half for both. | Until then the diagram shows amber pending edges, or nothing new for an edit typed in C#. Moving the cursor in C# selects no box while the trace is stale. |

The cause is the way the graph is built. [NativeCompiler](src/RaC.Compiler/NativeCompiler.cs) loads the compiled `.Rac` assemblies and reads them by reflection. It also calls `Activator.CreateInstance` to read `Applicability.Switches`, `ILatencyBinding.ProcessType` and `Toggle.Read`, so it runs specification code. [SourceIndex](src/RaC.Compiler/SourceIndex.cs) then compiles the same sources with Roslyn, but only to find positions. The structure of the specification (what is declared) and the evidence (what ran) come out of the same run, so neither can be refreshed alone.

## 2. Principles

- **C# stays the only source.** The diagram is a projection of the code plus a set of edit commands. No diagram model is saved, merged or synchronised. There is nothing to reconcile, because there is only one model.
- **Structure and evidence are separate layers.** The structure is read live from the sources, including unsaved buffers. Evidence comes from runs and is attached to the structure by stable ID.
- **Reading never runs code.** The static frontend reads syntax and symbols only (PLAN-CSharp §4). A declaration that cannot be read without running it gets a diagnostic. It is never guessed.
- **One implementation per edit, in C#.** The diagram, the code actions of the C# editor and, later, the agent through `rac mcp` call the same operations. The rules live in `rac`, not in the extension (PLAN.md §9.6).
- **What only the diagram knows stays apart.** Box positions are not part of the specification. They are kept in a local file, ignored by Git, keyed by stable ID (§7).
- **Host or container, same behaviour.** The server runs on the host or in the `rac` container with the workspace mounted. The extension and the protocol do not depend on the mode (§4).

## 3. Step 1: read the structure statically

A new project, `RaC.Frontend`, builds the structural graph from Roslyn compilations. It references RaC.Graph and `Microsoft.CodeAnalysis.CSharp.Workspaces` (same version as `Microsoft.CodeAnalysis.CSharp` in [Directory.Packages.props](Directory.Packages.props)). It does not reference RaC.Sdk: it matches SDK symbols by metadata name, such as `RaC.Sdk.ISatisfies`1`, so it can read a specification built against another SDK version.

**Compilations.** Every `.Rac`, product and test project already writes `obj/<configuration>/<framework>/rac.inputs` ([Directory.Build.targets](Directory.Build.targets)): references, sources with their hash, analyzers and preprocessor symbols. Move the code that turns a manifest into a compilation, including source generators, from SourceIndex into `RaC.Frontend`. SourceIndex then calls it. (Done: SourceIndex is gone. Its indexing is part of the static reader, and [TraceBuilder](src/RaC.Compiler/TraceBuilder.cs) adds the native evidence to the static structure.)

**Reading.** Each reflection read of NativeCompiler gets a static equivalent:

| NativeCompiler reads | The static frontend reads |
| --- | --- |
| The kind of a type: subclass of `Criterion`, `Toggle`, `Requirement`, `Feature`, `AcceptanceId`, `Risk`, `Record` | The base type chain of the `INamedTypeSymbol` |
| `[Id(typeof(X))]` on a criterion class or a test method | The `typeof` argument of the `AttributeData` |
| Marker interfaces: `ISatisfies<R>`, `IVerifies<R>` and the 14 others | `AllInterfaces`, by `OriginalDefinition`, with the type argument |
| The feature `F` of `Criterion<F>` | The base type chain |
| `ILatencyBinding.ProcessType`, by creating an instance | The `P` type argument of `LatencyMeasure<F, R, P>` |
| `Requirement.Applicability.Switches`, by creating an instance | The expression body of `Applicability`: `Applicability.Always`, or `Applicability.When<T>(…)` with a constant argument |
| `Toggle.Read`, by creating an instance | The member access in the lambda of `Read`, such as `order => order.PaymentRetry` |
| `Specification.Subject` and `Operations` | `typeof(…)` in `Subject`. In `Operations`, each `Operation.Bind(lambda, preconditions…)` with its called method symbol, its `new P(…)` preconditions and its `.For<F>()` calls |
| `RacId.Format(type)` | The same rule on the symbol's name and base types. Move the rule into a function of a name and a kind that both callers share, so that the two IDs cannot differ |

Anything else in those places, such as an `Applicability` returned by a helper method, gets a new diagnostic. **RAC307**: "This declaration can only be read by running it. Write it as an expression RaC reads statically." It joins the RAC301 to RAC306 proposals of PLAN-CSharp §4.

**Parity.** In [GraphChecks](tests/RaC.Checks/GraphChecks.cs), compare the static graph with the native one for Result, Builder and Saga, on net10.0 and net11.0. Nodes are compared by ID, kind and name. Edges are compared by source, relation and target. Evidence and `resultOf` are excluded. The `calls` and `usesType` edges that SourceIndex adds are compared as well. Any difference fails the run.

**Switch-over.** Once parity holds, [TraceReport](tests/RaC.Checks/TraceReport.cs) takes the structure and the sites from the static frontend. NativeCompiler only registers what a run observes. The native checks still create instances, because running them is their purpose, but reading the specification no longer does.

**Exit tests.**

- Parity on both frameworks for the three examples.
- A fixture whose `Applicability` comes from a helper method gives RAC307 at the helper call, and no `whenEnabled` edge.
- The static frontend reads the three examples without loading any `.Rac` assembly into the process. Check this with `AppDomain.CurrentDomain.GetAssemblies()`.

## 4. Step 2: a live server, `rac lsp`

`rac lsp` is a RaC.Cli subcommand that speaks the Language Server Protocol over stdio. Its logic lives in `RaC.Frontend`. The JSON-RPC layer is a small reader and writer of the LSP base protocol, [JsonRpc](src/RaC.Frontend/Server/JsonRpc.cs), on System.Text.Json: the server handles one message at a time and needs none of StreamJsonRpc's features, so no package was added.

**Workspace.** At start, the server reads every `rac.inputs` of the last build for one framework, the one the diagram shows. It finds them with [Manifest.Discover](src/RaC.Frontend/Manifest.cs): in each project's `obj/`, or under `artifacts/` when the sources are mounted read-only. If a manifest is missing, or older than its project file, the server builds that framework first and reports it in the status bar. A reference to another recorded project's `obj/…/ref/*.dll` becomes a project reference. An edit to `Saga.CSharp` therefore reaches `Saga.Rac` without a build. Open documents replace their file on disk, with the text that `didOpen` and `didChange` send. Recomputation starts 250 ms after the last change. It reuses Roslyn's incremental compilation (`WithChangedText`) and runs the generators again only for the project that changed.

**Messages.** Standard LSP covers documents and diagnostics. RaC adds four methods:

| Method | Direction | Content |
| --- | --- | --- |
| `rac/graph` | request | The structure for one framework: nodes, edges, sites, the rules of §5 and a version number |
| `rac/graphChanged` | notification | The whole new graph and its version. The examples hold a few hundred nodes, so deltas are not worth their complexity yet |
| `rac/at` | request | The ID of the concept under a position, from live sites. It replaces `trace.at` in [trace.js](tools/vscode-rac/trace.js) |
| `rac/edit` | request | §5 |

`textDocument/publishDiagnostics` reports RAC305 and RAC307 on the `.cs` files of `.Rac` projects. The C# extension's own diagnostics are not affected.

**Lifecycle.** The extension starts the server with `vscode-languageclient` (MIT, added to the reviewed licenses of [build.cjs](tools/vscode-rac/build.cjs)). It looks for `rac` in `.rac/bin/`, then on `PATH`, as PLAN-DiagramMenu §4 does. On the host, the server reloads when a `rac.inputs` file changes, which means a build ran. A source file that is not in any manifest, such as a file created after the last build, is reported once: "Build once so that RaC reads this file." **The server runs only in a trusted workspace**, because it loads the analyzers and generators that the build uses, and those are code.

**Host or container.** Both modes run the same `rac lsp`. Only the way it is started differs.

| | Host | Container |
| --- | --- | --- |
| Started by | The extension runs `rac lsp --framework <fw>` | The extension runs `rac lsp --target rac --framework <fw>`. The host `rac` starts the `rac` container, like `rac test` does, and relays stdin and stdout with `exec -i`. The engine and machine come from `.container.yaml` and `.container.local.yaml`. |
| Needs on the host | The .NET SDK, which builds the recorded projects and provides the reference assemblies that `rac.inputs` names | Only `rac` and the container engine |
| Sources | Read in place | The workspace mounted read-only at `/work` by [WorkspaceMounts](src/RaC.Toolchain/WorkspaceMounts.cs), with `.rac/` writable. The server never writes a source file: its edits go back to the extension, which applies them on the host. A read-only mount is therefore enough. |
| Build files | The host's `obj/` | Under `artifacts/` inside the container, which keeps its NuGet cache in a named volume. The container lives as long as the session, so it builds only once. |
| Paths | Host paths | The extension maps `file:///<workspace>/…` to `file:///work/…` and back with the `uriConverters` option of `vscode-languageclient`. The graph uses workspace-relative paths, as the trace does, so it needs no mapping. |

The setting `rac.server` chooses the mode: `auto` (default), `host` or `container`. With `auto`, the extension follows the platforms that [rac.toolchain.json](rac.toolchain.json) gives the `rac` target: `windows` means the host, and `linux`, the default, means the container. It takes the first platform that works on this computer. The setting is machine-overridable and listed in `restrictedConfigurations`, so a workspace cannot choose for an untrusted folder.

In both modes, the server learns that a saved file changed from `workspace/didChangeWatchedFiles`, which the client sends. It does not watch the disk itself. A Podman or Docker machine on Windows does not reliably pass file events through a bind mount, and one code path for both modes is simpler to test. When a project file or a `Directory.*` file changes, the server builds again and reloads.

**Extension.** [workspace.ts](tools/vscode-rac/glsp/workspace.ts) takes its structure from `rac/graph` and keeps reading the trace files for evidence only. The `effective()` merge of pending edits disappears: the server's graph already contains them. Following the selection from C# to the diagram works on unsaved text. Without `rac lsp`, the extension keeps today's trace-only behaviour.

**Exit tests.**

- Typing `, ISatisfies<REQ_004_…>` in Saga.Rac, without saving, draws the edge in under a second after warm-up. Measure it in [host-test.js](tools/vscode-rac/host-test.js) and write the timing to the test output.
- Renaming a product method used by `Operation.Bind` with F2 updates the operation box without a build.
- A deleted `rac.inputs` makes the server build that project again, and the status bar says so. It never draws an empty graph.
- In container mode, on Windows with a Podman machine:
  - the same edge appears, with unsaved text and after saving;
  - diagnostics land on the host file, which checks the URI mapping;
  - no file of the workspace is written by the container, except under `.rac/`.

## 5. Step 3: edits computed by Roslyn

**Operations.** `rac/edit` takes one operation, the document versions it was computed on, and returns a `WorkspaceEdit` and the inverse operation, or a refusal with its reason.

| Operation | Effect |
| --- | --- |
| `addRelation(from, relation, to)` | Adds the marker interface to the class that declares `from`: the class tagged `[Id(typeof(…))]` for a criterion, otherwise the class itself. Among partial declarations, it picks the one that already has a base list. The type argument is written with `ToMinimalDisplayString` at that position, and a `using` is added if needed. |
| `removeRelation(from, relation, to)` | Removes the base list entry whose symbol is that marker with that target, whatever its spelling: alias, qualified name, `global using`. A relation that comes from a generic base type, such as `LatencyMeasure<F, R, P>`, is refused, as today. |
| `moveRelation(before, after)` | One edit that does both of the above |
| `newConcept(spec, kind, name, text)` | Appends a requirement or a feature to the file of its siblings, as today, and returns its real ID right away instead of `…:NEW:…` |
| `rename(id, name)` | Renames the symbol behind a concept, and every reference to it, with Roslyn's `Renamer` |

Each relation edit changes the spans of the syntax nodes Roslyn binds. It keeps the file's line endings and puts a new entry on its own line when the others are, at their indentation. Adding then removing gives back the same bytes. [EditRules](src/RaC.Frontend/Edits/ConceptEdits.cs) lists the relations and the kinds they join. The server sends the table with `rac/graph` for the palette and `allows()`.

**Renaming a concept.** Today the diagram asks the C# language service to rename. In container mode that service may not work on the host, so the rename moves into `rac lsp`, which works the same way in both modes.

- **What can be renamed.** Every concept that a declaration in the recorded sources stands for:
  - a type of any kind: class, struct, record, record struct, interface or enum. This covers specifications, requirements, features, criteria, toggles, risks, artefacts, preconditions, product types and contexts;
  - the method of an operation or of a test;
  - the property that a toggle reads.

  Evidence and derived concepts have no declaration and cannot be renamed.
- **References.** All recorded projects share one workspace, so `Renamer` reaches every reference: products, `.Rac` projects and tests. A file named after a type is renamed with it, as the C# editor does. The rename is refused when the new name is not a C# identifier, already exists in the same scope, or the symbol is declared outside the recorded sources, such as in a package.
- **Effect on the stable ID.** The server tells the diagram what the rename does to the ID before applying it:
  - **ID kept.** The numbered prefix of a requirement or a criterion survives a descriptive rename: `REQ_008_Request_Payment_After_Reservation` stays `REQ-008`. The rename is applied at once.
  - **ID changed.** The ID of a feature, a toggle or an operation follows its name: `FEAT_PAYMENT_RETRY` is `FEAT-PAYMENT-RETRY`. Changing a requirement's number changes its ID too. The diagram then asks for confirmation and names the consequences. Evidence recorded under the old ID no longer attaches until the next run, and PLAN-CSharp §3 requires an ID migration for a released specification. The layout file of §7 follows the new ID.
- **Undo.** The inverse operation is the rename back. When no document has changed since, the exact text that was replaced is restored instead.
- **Where to start it.** Start it from the diagram, by double-clicking a box's name as today or with *Rename* in the context menu of PLAN-DiagramMenu §2, or with the command **RaC: Rename Concept** in a C# editor. `rac lsp` does not register as a rename provider, so F2 stays with the C# extension. The live graph of §4 follows a rename made with F2 anyway.

**Applying.** The extension applies the returned edit with `workspace.applyEdit` and **does not save**. The edit is in the text editor's undo stack like any refactoring. The diagram's undo, in [server.ts](tools/vscode-rac/glsp/server.ts), sends the inverse operation. When the document is still at the version the edit produced, the server returns the exact text it replaced, as the `inverse` map of workspace.ts does today. An operation computed on an outdated version is refused and the diagram reloads. It is never applied at a shifted offset.

**Code actions.** The same operations are offered in the C# editor through `textDocument/codeAction`. Examples: on RAC305 "requirement has no witness", *Declare `IVerifies<REQ_…>` on …* for each criterion of a feature that satisfies the requirement. On a feature with no requirement, *Declare `ISatisfies<…>`*. Keep `RaC.Frontend`'s operations free of LSP types, so that a later analyzer package (PLAN-CSharp milestone 5) and `rac mcp` can call them.

source-edit.js and its tests are deleted at the end of this step.

**Exit tests.**

- C# unit tests for each relation operation on fixtures: a partial class over two files, an alias, a qualified target, a comment inside the base list, a `where` clause, a primary constructor, a record, a file-scoped namespace, CRLF and LF. Adding then removing restores the original bytes.
- C# unit tests for `rename`:
  - a struct product type bound by `Operation.Bind`, a record precondition, an interface, an operation method and a toggle's property, each with references in another project;
  - a type whose file is renamed with it;
  - a refusal for a name that already exists and for a symbol from a package.
- The rename's effect on the ID:
  - `REQ_008_Request_Payment_After_Reservation` renamed to `REQ_008_Request_Payment` keeps `SAGA:REQ-008` and is applied without confirmation;
  - `FEAT_PAYMENT_RETRY` renamed asks for confirmation and reports the new ID.
- In host-test.js:
  - an edit in the diagram leaves the document dirty;
  - Ctrl+Z in the diagram restores it, and so does Ctrl+Z in the text editor;
  - an edit computed on an old version is refused;
  - the same cases pass with `rac.server` set to `host` and to `container`.
- No trace run is started by a diagram edit.

## 6. Step 4: evidence that goes stale box by box

Once the structure is live, "the trace is stale" no longer means "the diagram is wrong". It means "some results were produced on other code". This step says which.

- **Digests.** The static frontend gives each node a digest: SHA-256 of its declaration's syntax without trivia, over all its partial declarations. A test method and a bound operation get the digest of their method. Formatting and comments therefore change nothing.
- **Basis of a result.** The basis of a test's evidence is the set of digests of the test, its criterion, the concepts on its verification path and the operations it `calls`. RaC.Checks records it in the trace as a new optional field, `basis: {testId: {nodeId: digest}}`. The schema stays at 2, as for `merged` in PLAN-DiagramMenu §4.
- **Display.** A test box keeps its colour while its basis matches the live digests. Otherwise it gets the dashed "stale" border, with a tooltip that names the first node that changed. The status bar shows "3 tests with stale results" instead of "trace is stale".
- **Limit.** This is a display hint, not the gate's freshness. It does not follow every method a test reaches through the product. The gate keeps the content and signature checks of PLAN-CSharp §6.

With per-node staleness, the PLAN-DiagramMenu §2 menu can offer *Run stale tests* through its quick and merge modes.

**Exit tests.**

- Editing a comment in OrderSaga.cs leaves every box current.
- Editing the body of `OrderSaga.Handle` makes the three Saga.Tests boxes stale and leaves the Result boxes current.
- A trace without `basis` is read as today.

## 7. Step 5: box positions in a local file

Today the positions you arrange are lost when another concept is explored. They are kept instead in a file of this computer, like a `.env`: `.rac-layout.local.yaml` at the root of the workspace folder. Git ignores it, as it ignores `.container.local.yaml`. You can edit it by hand.

```yaml
# yaml-language-server: $schema=meta/rac-layout.schema.json
# This computer's box positions, by stable ID. Ignored by Git.
schema: 1
views:
  explore SAGA:FEAT-PAYMENT-RETRY:   # the view and the concept it explores
    SAGA:FEAT-PAYMENT-RETRY: { x: 0, y: 0 }
    SAGA:REQ-006: { x: 320, y: -40 }
  lanes SAGA:
    SAGA:REQ-004: { x: 960, y: 120 }
```

- **Keys.** Each view is named by its kind (`explore`, `spec`, `map` or `lanes`) and by the concept or specification it shows. Each box is keyed by its stable ID, so a descriptive rename keeps its position. When a rename changes an ID (§5), the extension rewrites the keys.
- **Layout.** ELK places the boxes that the file does not list. The boxes it lists keep their position. An ID that is no longer in the graph is ignored but kept in the file, because it may come back on another branch. **RaC: Lay Out Diagram** forgets the positions of the view on screen and lays it out again.
- **Writing.** The extension writes the file one second after the last box was moved. It reads it again when the file changes, so a hand edit shows at once. A file that does not match the schema is reported with its line and is not overwritten until it is fixed.
- **Who reads it.** Only the extension, on the host. The server does not need positions, so this works the same way in both modes of §4.
- **Schema.** `meta/rac-layout.schema.json`, next to `rac-container.schema.json`. The extension parses the file with the `yaml` package (ISC), added to the reviewed licenses of build.cjs.

**Exit tests.**

- Moving a box, closing the diagram and exploring the same concept again shows the box where it was left.
- A position typed by hand in the file moves the box without a reload.
- A malformed file is reported and left unchanged.
- Renaming `FEAT_PAYMENT_RETRY` moves its key to the new ID.

## 8. Later

- **`rac mcp` edit tools.** The agent calls the same operations as the diagram. Outside the editor, they write the file. A structural change still changes the specification's hash and needs approval, which stays outside MCP (PLAN.md §1.3).
- **Attributes in the diagram.** Edit `Statement` and `Title` when their getter is a string literal, and refuse otherwise. Attributes in records, computed getters and `Intent` stay in the source.
- **A shared layout.** If a team wants one layout, a committed `.rac-layout.yaml` can sit under the local file. The local file would then change it key by key, as `.container.local.yaml` changes `.container.yaml`.

## 9. Implementation order

1. Extract the manifest compilation from SourceIndex into `RaC.Frontend`. Share the ID rule of `RacId.Format`.
2. Static reading, RAC307 and the parity check in GraphChecks. Switch TraceReport to the static structure.
3. `rac lsp` on the host, with `rac/graph`, `rac/graphChanged`, `rac/at` and diagnostics. Switch workspace.ts to it, keeping the trace fallback.
4. `rac lsp --target rac` in the container: stdio through `exec -i`, the URI mapping, the build inside the container, and the `rac.server` setting.
5. `rac/edit` with the relation operations, `rename` and its ID report, undo by inverse operation, and code actions. Delete source-edit.js.
6. Digests, `basis` in the trace, and stale boxes.
7. `.rac-layout.local.yaml`, its schema and its line in `.gitignore`.
8. Update the [extension README](tools/vscode-rac/README.md): edits no longer save, the server and its two modes, trust, renaming, the layout file. Update the root [README.md](README.md), with the layout file in the table next to `.container.local.yaml`, and PLAN-CSharp §3.5.

Steps 1 and 2 are worth doing on their own. They remove the code that reading the specification runs today.

## 10. Decisions

Taken on 2026-12-18.

1. **Where `rac lsp` runs: on the host and in the container.** Both modes are supported and behave the same way. The `rac` container gets the workspace through the existing mounts, and the extension maps the paths. `rac.server` chooses, following `rac.toolchain.json` by default (§4).
2. **Box positions: in a local file, like a `.env`.** `.rac-layout.local.yaml` is ignored by Git and can be edited by hand (§7). A shared layout is left for later (§8).
3. **Renaming: every concept that has a declaration.** Classes, structs, records, interfaces and enums, plus operation and test methods and toggle properties. The rename is done by `rac lsp` in both modes and reports its effect on the stable ID (§5). Editing other attributes in the diagram is left for later (§8).
4. **Saving: diagram edits do not save.** `rac.checks: afterDiagramEdit` becomes `afterSave`, because with a live structure only evidence needs the checks.

## 11. Risks

- **Two Roslyn workspaces.** The C# extension and `rac lsp` both hold compilations. The server loads only the projects that have a `rac.inputs`. Measure its memory on this repository in both modes and record it in the README. In container mode, it counts against the machine's memory in `.container.yaml`.
- **First start in a container.** The first build inside the container takes minutes. The trace fallback keeps the diagram usable until the server is ready, and the status bar says what it is waiting for.
- **Static and native disagree during the transition.** The parity check fails the run, so the difference is seen at once and never shipped.
- **A stale manifest.** A new package or project reference is only seen after a build. The server says so instead of drawing a partial graph.
- **A rename that changes an ID.** It detaches recorded evidence and, once a specification is released, needs a migration. The confirmation names both, and the rename is never applied silently.
- **Generators are code.** The server runs the same analyzers and generators as the build, so it runs only in a trusted workspace. It never runs specification code itself.

## 12. Verification

- `scripts/Test-Solution.ps1 -Checks` runs the parity check and the operation unit tests on both frameworks.
- `scripts/Test-Extension.ps1` runs `npm run check`, `npm test` and host-test.js. Extend host-test.js with the edge-latency, dirty-buffer, undo, refused-version, rename, layout and stale-box cases above. Give the script a parameter that chooses the server mode, so CI runs host-test.js once on the host and once in the container.
- Manual check in VS Code on Saga, with the diagram open on `FEAT_PAYMENT_RETRY`, once per mode:
  1. Type a relation in C# and watch the edge appear.
  2. Draw one in the diagram and watch the base list change, unsaved.
  3. Undo from both sides.
  4. Rename `RetrySwitch` from the diagram and check its references, its ID confirmation and its position.
  5. Move a box, reopen the diagram and find it in place.
  6. Edit `OrderSaga.Handle` and watch only its tests turn stale.

## 13. Status

Implemented on 2026-12-18, in the order of §9.

**Where the implementation differs from the plan.**

- **JSON-RPC.** A minimal LSP base protocol in RaC.Frontend instead of StreamJsonRpc (§4).
- **SourceIndex.** Deleted rather than kept as a caller of RaC.Frontend. RaC.Compiler no longer references Roslyn directly.
- **Relation edits.** Text changes at Roslyn's syntax spans rather than `SyntaxEditor` and `Formatter` (§5).
- **Renamed files.** Roslyn's own file rename also renamed a file that holds several types and is not named after the one renamed. The server renames a file only when it is named exactly after the type.
- **Stale edits.** `rac/edit` carries the graph version that the diagram drew. When the editor has changed a file since, the server reads it again first, and refuses the edit with `ContentModified` if the version moved. The extension tries once more on the next graph. The `WorkspaceEdit` also names each open document's version, so VS Code refuses it rather than shift it.
- **Undo without a server round trip on the text.** The server keeps, for each edit, the texts it left. The inverse operation restores the exact text it replaced while those texts are unchanged. A rename is undone by renaming back.
- **Container mode.** The steps of a run can now be interactive (`exec --interactive`), and `HostCommands` can send the output of every other command, the image build included, to standard error, so that standard output carries only the protocol.
- **Which `rac`.** `RAC_EXECUTABLE` names a build to run instead of `.rac/bin/rac`: an executable, or `rac.dll` run with `dotnet`. The launch configurations of this repository set it, so that a change to RaC.Frontend is seen without `Initialize-Rac.ps1`.
- **Basis.** Computed by [EvidenceBasis](src/RaC.Frontend/EvidenceBasis.cs). The test, its criteria, their features, requirements and toggles, the operations the features bind and those the test calls.

**Verified.**

- tests/RaC.Frontend.Tests:
  - the relation operations, with the cases of §5: LF and CRLF, add then remove, a qualified or aliased marker, a comment in the base list, partial declarations, moving in place, the refusals;
  - `newConcept`, and `rename` with its ID report and file rename;
  - the server over pipes: unsaved text, the version check, exact undo, quick fixes, diagnostics;
  - the stale-evidence case of §6 on the examples.
- RaC.Checks still reads the same graph as before.

**Verification on 2026-12-18**

- `./scripts/Test-Solution.ps1 -Checks` passed on net10.0 and net11.0. All 18 frontend tests passed on each framework. The checks reported zero failures and six pending verification obligations on each.
- The extension bundle, license review, TypeScript checks and Node tests passed with both regenerated traces.
- `./scripts/Test-RacServer.ps1` and `./scripts/Test-RacServer.ps1 -Target rac` exercised the Release CLI over stdio on Windows and Podman. Both graphs with the added relation contained 370 nodes, 1,142 edges, 2,007 sites and zero diagnostics. The test verifies shutdown, rejects stray output on stdout and checks that the file on disk stays unchanged. The Podman container was removed.
- `rac/memory` reports the server process's working set in bytes. This keeps the host launcher and build processes out of the container measurement.

The following net10.0 measurements were taken while other tests were running. Times include protocol processing in the PowerShell client and exclude drawing in VS Code. Container startup includes restore and build.

| Server | First graph | First edit | Next two edits | Working set after three edit and undo cycles |
| --- | ---: | ---: | ---: | ---: |
| Windows host | 59.5 s | 2,637 ms | 1,458 and 1,324 ms | 293 MiB |
| Podman | 502.1 s | 4,558 ms | 1,498 and 1,369 ms | 324 MiB |

These runs exceeded the one-second target under load. The extension forwards full-text changes immediately so that only the server waits for a pause in typing.

With the other checks finished, `./scripts/Test-RacServer.ps1 -Repeat 4` on the host returned its first graph in 23.4 s. The first edit took 1,373 ms and the next three took 917, 831 and 842 ms. The server used 309 MiB at the end of that run.

**Editor tests**

Run `./scripts/Test-Extension.ps1 -ServerMode host,container` after the solution checks. The CI workflow runs the host test on each build and the Docker test on main and on manual runs. Each test uses its own profile and layout under `.claude_tmp/`.

The VS Code tests passed on Windows with both the host and the Podman server. They exercised unsaved typing, diagnostics on the host file, relation edits, both undo paths, stale edit refusal, rename, stale test boxes and changes to the layout file. The host test also closed and reopened the diagram and verified the saved position. Podman removed the test container on exit. The Linux CI workflow and Docker remain unverified locally.

The runner now uses VS Code Insiders locally and in CI. The Windows host test passed with the installed Insiders build and measured 732 ms from a warm edit to the graph notification. The earlier stable build measured 1,172 ms on the host and 1,798 ms with Podman. The Podman measurement used 100 ms polling. The test checks the diagram separately after receiving the graph. Consistently meeting the one-second goal in §4 remains open.

