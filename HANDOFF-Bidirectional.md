# Handoff: PLAN-Bidirectional.md, implementation in progress

Written 2026-12-18 for the agent that takes over. It continues carrying out [PLAN-Bidirectional.md](PLAN-Bidirectional.md). Read that plan first, then §13 of it, which records where the implementation differs from the plan. Follow [AGENTS.md](AGENTS.md):
- English only.
- Every command is a script: a `scripts/Verb-Noun.ps1` facade plus a `scripts/lib/*.psm1` module.
- Temporary files go in `.claude_tmp/`.
- Commit only when the user asks.

The user writes in French. Answer in English.

Branch `develop`. **Nothing is committed.** The whole change is in the working tree (see "Files" below). Delete this file once the work is finished or committed.

## Goal in one paragraph

The C# sources are the only source of truth. `rac lsp`, a language server in `RaC.Frontend`, reads the specifications statically with Roslyn, from the `rac.inputs` manifests that the build writes. It never runs them, and it reads unsaved editor text. It serves the graph to the VS Code diagram (GLSP) and computes the diagram's edits as Roslyn edits, which the extension applies without saving. Test evidence still comes from `.rac/trace.<fw>.json`, which RaC.Checks writes. Each test there carries a `basis` of digests, so the diagram marks individual test boxes stale. The server runs on the host or in the `rac` container (`rac lsp --target rac`).

## State: what is done

All eight steps of the plan's §9 have code.

| Step | Status |
| --- | --- |
| 1. Manifest compilation in RaC.Frontend, shared ID rule | Done. `SourceIndex.cs` deleted. `src/RaC.Sdk/RacIdRule.cs` is linked into RaC.Frontend. |
| 2. Static reading, RAC307, parity, TraceReport on the static structure | Done. `TraceBuilder.Merge` fails the run if the native and static graphs disagree. |
| 3. `rac lsp` on the host + extension switched to it | Done, not yet run inside VS Code. |
| 4. Container mode | Code done, **never run** against Podman/Docker. |
| 5. `rac/edit` operations, rename, undo, code actions; `source-edit.js` deleted | Done and unit-tested. |
| 6. Digests, `basis` in the trace, stale boxes | Done. The traces in `.rac/` were regenerated with `basis`. |
| 7. `.rac-layout.local.yaml` + schema + `.gitignore` | Done. |
| 8. Documentation | Done: both READMEs, THIRD-PARTY-NOTICES, PLAN-CSharp, PLAN-Scaffolding, PLAN.RAC.RAC.md, and PLAN-Bidirectional §13. |

### Verified

- `./scripts/Test-Solution.ps1 -Checks` passed on net10.0 and net11.0:
  - RaC.Frontend.Tests 17/17;
  - RaC.Scaffold.Tests 261;
  - RaC.Toolchain.Tests 77;
  - Builder.CSharp.Tests 90;
  - Result.CSharp.Tests 219;
  - RaC.Checks: "Check failures: 0. Pending verification obligations: 6", as before the change.
- Extension:
  - `npm run build` succeeds, including the license review;
  - `npx tsc -p glsp` is clean;
  - `node --test diagram.test.js layout.test.js` passes 12/12.

**Caveat.** `src/RaC.Frontend/Server/LanguageServer.cs` (build without `-f`) and `src/RaC.Cli/EditorCommands.cs` (no `--no-build` in the container step) were edited while that run was going. Rebuild before trusting it.

### Not verified yet: the next things to do

1. **Rebuild and rerun the quick checks.**
   - `dotnet build RaC.slnx -c Release`
   - `./scripts/Test-Solution.ps1 -Project RaC.Frontend*`
   - `cd tools/vscode-rac; npm test`. This includes `trace.test.js`, which reads `.rac/trace.*.json`. It needed the regenerated traces, which now exist; check that it passes.
2. **Run the new smoke test of the real binary:** `./scripts/Test-RacServer.ps1` (host). It is written but **has never been run**, so expect fixes. Its module, `scripts/lib/Test-RacServer.psm1`, holds a small PowerShell LSP client class (`RacServerClient`). It measures:
   - `FirstGraphSeconds`. Expect about 10 to 15 s cold.
   - `EdgeMilliseconds`: the time for a typed `ISatisfies<REQ_004_…>` on FEAT_PAYMENT_RETRY to appear. The plan's target is under 1 s after warm-up; in-process measurements of a re-read were about 0.5 s.

   Record the numbers in PLAN-Bidirectional §13 and in the extension README if useful.
3. **Container mode:** `./scripts/Test-RacServer.ps1 -Target rac -Rac <a rac that has the lsp command>`.
   - `.rac/bin/rac.exe` predates this work and has **no** `lsp` command. Rebuild it with `./scripts/Initialize-Rac.ps1`, or run the solution build of `rac.dll`, which still needs the engine on the host.
   - Check:
     - stdout carries only LSP framing. Build output must go to stderr, through `HostCommands(Console.Error)` and `Step.Interactive`;
     - paths are `/work/...`;
     - the container is removed on exit.
4. **host-test.js** (`tools/vscode-rac/host-test.js`) has been updated but **not run**. It runs inside VS Code: use the launch configuration **Test RaC Links** in `.vscode/launch.json`, which sets `RAC_EXECUTABLE` to `src/RaC.Cli/bin/Release/net11.0/rac.dll`. `RAC_SERVER=container` switches mode. The result goes to `.rac/host-test.txt`. Ask the user to run it, or run it with `--extensionDevelopmentPath/--extensionTestsPath` and a separate `--user-data-dir`.
5. **Plan §12, still open:**
   - add a server-mode parameter to `scripts/Test-Extension.ps1` / its module, so CI can run host-test.js on the host and in the container;
   - measure the server's memory (§11) and record it.
6. **Open decision for the user.** `vscode-languageclient` pulls in `minimatch`, licensed **BlueOak-1.0.0**. It was added to the reviewed licenses in `tools/vscode-rac/build.cjs` and to `THIRD-PARTY-NOTICES.md`, judged permissive like MIT. The user has not confirmed. If they refuse, an alternative to `vscode-languageclient` is needed.
7. Clean `.claude_tmp/` (`./scripts/Clear-ClaudeTemp.ps1`). It holds baseline traces, logs and a timing project from this session.

## Architecture: where things are

### C# (`src/RaC.Frontend`, new project; Roslyn `Microsoft.CodeAnalysis.CSharp.Workspaces` 5.13.0 via central package management)

- **`Manifest.cs`.** Parses `rac.inputs`. Line prefixes:
  - `N` name, `P` project file, `O` outputs, `R` references, `S|digest|path` sources, `A` analyzers;
  - a bare line is a preprocessor symbol.

  `Directory.Build.targets` writes the file before CoreCompile; this session added the `N/P/O` lines. `Discover(root, cfg, fw)` looks in `{examples,src,tests}/**/obj/<cfg>/<fw>/`, and in `artifacts/obj/<proj>/<cfg lower>_<fw>/` in the container. `ForSpecifications` keeps the projects that reference RaC.Sdk.dll and their transitive references.
- **`ManifestWorkspace.cs`.** An `AdhocWorkspace` built from manifests:
  - an R line that matches another manifest's O line becomes a project reference;
  - analyzers and generators are loaded;
  - `verify` compares source digests.
- **`StaticReader.cs`.** Builds the graph without running code.
  - Returns a `StaticModel`: Graph, Sites, Sources, Diagnostics, Declarations (id→ISymbol), Digests (16-hex SHA-256 of tokens without trivia).
  - Reports RAC307 for a declaration that only running it could read, and RAC300 for an invalid one.
  - `IndexCache` caches per-tree sites, keyed by content hash.
  - `StaticReader.Markers` maps relation names to marker interfaces.
- **`StaticTrace.cs`.** `ReadAsync(root, cfg, fw, verify)` returns `(Snapshot, StaticModel)`.
- **`EvidenceBasis.cs`.** Which nodes a test's evidence rests on: the test, its criteria, their features, requirements and toggles, the operations the features bind (`boundTo`) and the operations the test `calls`. `Record()` builds the trace's `basis`.
- **`Edits/ConceptEdits.cs`.** No LSP types, on purpose: an analyzer or `rac mcp` can reuse it.
  - `EditRules.All` holds the relation→marker/kinds table that used to live in source-edit.js; the server sends it with the graph.
  - `ApplyAsync(solution, model, EditOperation)` handles `addRelation`, `removeRelation`, `moveRelation` (in place on the same class), `newConcept` (requirement and feature only; returns the real ID), `rename` (Roslyn `Renamer`; a file is renamed only when named exactly `<Type>.cs`) and `removeConcept`, which is always refused here because the server's memo handles it.
  - Relation edits are **text changes at syntax spans**, not SyntaxEditor/Formatter, so that adding then removing restores the bytes. They keep CRLF/LF, and a multi-line base list gets a new line at the same indentation.
  - `IdsAfterRename` reports how stable IDs change, using `RacIdRule`.
- **`Server/JsonRpc.cs`.** A minimal LSP base protocol, handling messages sequentially; error codes include ContentModified -32801.
- **`Server/LanguageServer.cs` + `LanguageServer.Edits.cs`.**
  - Messages:
    - `initialize` (initializationOptions framework/configuration);
    - `initialized`, which loads, building first if a manifest is missing or older than its project file;
    - `didOpen/didChange/didClose`, with full-text sync;
    - `workspace/didChangeWatchedFiles`: a project file, `Directory.*` or `rac.inputs` triggers a reload;
    - `rac/graph`, `rac/graphChanged` (notification), `rac/at`;
    - `rac/edit {operation, version?}`, which returns `{edit: WorkspaceEdit(documentChanges with open versions), inverse, id, ids}` or `{refusal}`;
    - `textDocument/codeAction` (quick fixes: ISatisfies on a feature with no satisfies, IVerifies on a requirement with no verifies);
    - `publishDiagnostics`.
  - The graph is read again 250 ms after the last change.
  - Exact undo: a memo keyed by the inverse operation's JSON restores the exact text while the edited files are unchanged.
- **`src/RaC.Cli/EditorCommands.cs`.**
  - `rac graph [--json]`.
  - `rac lsp [--framework] [--configuration] [--workspace] [--no-build] [--target rac] [--engine] [--machine]`. With `--target rac`, a `ToolchainRunner` runs restore, then build, then an interactive step: `dotnet artifacts/bin/RaC.Cli/<cfg>_<fw>/rac.dll lsp --workspace /work …`.
- **`src/RaC.Toolchain`.**
  - `Step.Interactive` makes `exec` use `--interactive` (`ToolchainRunner.Interactive`).
  - `HostCommands(TextWriter? output)` sends the output of non-interactive commands to that writer.
- **`src/RaC.Compiler/TraceBuilder.cs`.** `Merge(native, static)` keeps the static structure, adds the native evidence and `resultOf`, and throws when they disagree. RaC.Compiler has no direct Roslyn reference any more.
- **`src/RaC.Graph/TraceGraph.cs`.** `Snapshot` gained an optional `Basis`. The schema stays 2.
- **`tests/RaC.Checks/TraceReport.cs`.** Uses `StaticTrace` + `TraceBuilder.Merge` and writes `Basis`.

### Tests (`tests/RaC.Frontend.Tests`, new; deliberately no reference to RaC.Sdk)

- `Fixture.cs` writes a project and its manifest under the test output.
- `StaticReaderTests` (5 tests): applicability, RAC307, digests ignore trivia, the examples are read without loading them, and evidence basis or staleness on Saga.
- `ConceptEditsTests` (9): every edit case above.
- `LanguageServerTests` (3, in-process over anonymous pipes): unsaved text, the version check, exact undo, code actions.

### Extension (`tools/vscode-rac`)

- **`glsp/live.ts`.** `LiveGraph` wraps `vscode-languageclient` 12.0.0.
  - `findRac`: `RAC_EXECUTABLE` (an executable or a `.dll`), then `.rac/bin/rac(.exe)`, then `rac` on PATH.
  - `mode()`: setting `rac.server` (auto/host/container). Auto follows `rac.toolchain.json` targets.rac.platforms: windows means the host, otherwise the container.
  - In container mode, uriConverters map the workspace folder to `file:///work`.
  - `edit()` retries once on ContentModified and checks open-document versions itself, because a VS Code WorkspaceEdit drops versions.
- **`glsp/workspace.ts`.**
  - `effective()` merges the live graph with the trace's evidence nodes and `resultOf` edges, and marks a test `outdated` from `basis` against the live digests.
  - `apply(op, {undo})` applies the edit **without saving** and asks for confirmation when stable IDs change. The layout keys follow the new IDs.
  - It also has `relate`, `move`, `rename` and `create`.
  - `rules` (Map) comes from the server.
  - Without a server, the diagram shows the trace and refuses edits.
- **`glsp/server.ts`.**
  - `sourceCommand` keeps the inverse operations for the diagram's undo and redo.
  - Stale tests get the `outdated` CSS class and a row `stale: X changed`.
  - `RacLayoutEngine`/`RacElkLayoutModule`: ELK lays out, then the saved positions are reapplied.
  - Layout keys: the stable ID, `spec#kind` for groups, `#kind` for relation-map boxes.
- **`glsp/host.ts`.**
  - The status bar shows the server's state and the number of tests with stale results.
  - `ready()` waits for the first graph: 20 s with a trace, 180 s without.
  - `rac.layout` forgets the view's positions.
  - `renameAt` implements **RaC: Rename Concept** (`rac.rename`, registered in `extension.js`).
- **`glsp/layout.ts` + `layout.js` (+ `layout.test.js`).** `.rac-layout.local.yaml` with the `yaml` package. The file is written 1 s after a change and on dispose. A malformed file is reported and never overwritten.
- **`package.json`.**
  - engines `^1.91.0`;
  - `rac.server` is `machine-overridable` and listed in restrictedConfigurations;
  - `rac.checks` is `afterSave|manual`, default afterSave;
  - new command `rac.rename`;
  - the test script runs `trace`, `diagram` and `layout` tests.
- **`build.cjs`.** Accepts `github:` repository URLs and reviews BlueOak-1.0.0 (see the open decision).
- `meta/rac-layout.schema.json` is new. `.gitignore` has a `.rac-layout.local.yaml` line.
- `scripts/lib/New-RacLinksPackage.psm1` no longer packages `source-edit.js`.

## Gotchas learned

- `dotnet build RaC.slnx -f <fw>` fails: Builder.CSharp.Generator and part of Result.CSharp target only netstandard2.0. Build without `-f`.
- Roslyn `Renamer` with `RenameFile: true` renamed `Fixture.Specification.cs` when a type inside it was renamed. That is why the file rename is done by hand.
- The NuGet cache can lack `result.csharp`, because the repo's `RefreshPublishedProduct` target removes it after a pack. `ManifestWorkspace` then falls back to the project of the same name.
- `ForSpecifications` also pulls in RaC.Checks (it references RaC.Sdk), so the sources of RaC.Compiler and RaC.Frontend are part of the read. `verify: true` (RaC.Checks) fails if a manifest source changed since the build: rebuild first.
- The static name filter must include `var`, or the `var` sites that bind to `*:PRODUCT` are lost.
- GLSP element IDs are base64url, which can contain `_`. The existing `conceptOf` splits on `_`. This predates this work; it is mentioned in case box keys misbehave.
- `PLAN.RAC.RAC.md` was untracked before this session (it is not this session's file); one line in it was edited, the row for requirement 042.

## Commands

```powershell
dotnet build RaC.slnx -c Release
./scripts/Test-Solution.ps1 -Project RaC.Frontend*          # quick
./scripts/Test-Solution.ps1 -Checks                          # full, rewrites .rac/trace.*.json (about 10 min)
./scripts/Test-RacServer.ps1                                 # rac lsp smoke test on the host (new, never run)
./scripts/Test-RacServer.ps1 -Target rac -Rac <rac with lsp> # in the container
./scripts/Test-Extension.ps1                                 # npm ci, build, check, test
dotnet run --project src/RaC.Cli -c Release --no-build -f net10.0 -- graph --framework net10.0
```
