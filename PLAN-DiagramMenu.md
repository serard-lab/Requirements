# Right-click menu in the diagram editor

**Proposal.** Add a native VS Code context menu to the [RaC diagram editor](tools/vscode-rac/README.md). The items depend on the box under the pointer. From the diagram you can explore, navigate, check RaC and run the tests behind a concept. There are three ways to run tests, and the user picks one each time or sets a default.

Today the diagram has no context menu. Its commands live in the title bar (`rac.spec`, `rac.map`, `rac.lanes`), the command palette (`rac.check`, `rac.layout`, `rac.fit`) and mouse gestures. Nothing is implemented yet.

## 1. How the menu reaches VS Code

VS Code builds a webview context menu from `webview/context` contributions. Their `when` clauses read the `data-vscode-context` JSON of the element under the pointer, merged with the values of its ancestors. Inner values win. The webview host reads the attribute with `Element.closest`, so it also works on SVG elements.

1. **Mark the elements.** Each box view in [webview.ts](tools/vscode-rac/glsp/webview.ts) adds `data-vscode-context` to its SVG group, using a `RoundedCornerNodeView` subclass:

   ```json
   {"webviewSection":"node","racId":"SAGA:FEAT-PAYMENT-RETRY","racKind":"feature","racRunnable":true,"preventDefaultContextMenuItems":true}
   ```

   The graph root carries `{"webviewSection":"canvas","racSpec":"SAGA"}`. An edge carries `{"webviewSection":"edge","racRelation":"satisfies","racEditable":true}`. The server already knows each node's ID and kind ([server.ts](tools/vscode-rac/glsp/server.ts)). It adds `racId`, `racKind` and `racRunnable` to the `GNode` args, so the view does not need to parse element IDs.
2. **Remove one blocker.** GLSP's VS Code widget cancels every `contextmenu` event "for now" ([glsp-diagram-widget.js](tools/vscode-rac/node_modules/@eclipse-glsp/vscode-integration-webview/lib/glsp-diagram-widget.js)). VS Code skips its menu when `defaultPrevented` is set. Rebind the widget in `RacStarter`'s container to a subclass whose `handleContextMenu` only calls `window.focus()`. The webview host then calls `preventDefault` itself.
3. **Contribute the items.** [package.json](tools/vscode-rac/package.json) declares `webview/context` entries with `when` clauses such as `webviewId == 'rac.diagram' && webviewSection == 'node' && racKind == 'test'`. A command receives the merged context object as its first argument and reads `racId` from it. Commands that only make sense from the diagram are hidden from the command palette (`commandPalette` with `when: false`).
4. **Select on right-click.** A right-click also selects the box, through a `contextMenu` handler on `RacMouseListener`. The highlighted box and the command target are then always the same.

## 2. Items

Use groups to order the menu: `1_explore`, `2_run`, `3_view`, `9_copy`.

| Right-click on | Item | Command | Notes |
| --- | --- | --- | --- |
| Any box | Explore | `rac.diagram.explore` | Same as double-click |
| Any box but evidence | Open declaration | `rac.diagram.open` | Same as Ctrl-click |
| Any box | Show change impact | `rac.impact` | Accepts a `racId`, not only the cursor |
| Any box | Show related symbols and evidence | `rac.links` | Accepts a `racId` |
| Any box | Copy ID | `rac.diagram.copyId` | The qualified ID, e.g. `SAGA:AC-RETRY-001` |
| Requirement, feature, criterion, spec | **Run tests ▸** | Submenu `rac.run` | The tests found through the graph (§3) |
| Test | **Run test ▸** | Submenu `rac.run` | This test only |
| Test | Debug test | `rac.diagram.debug` | §4 |
| Test with a run | Open last result | `rac.links` on the evidence | |
| Canvas, spec | **Check RaC** | `rac.check` | The existing full run, which rebuilds the trace |
| Canvas | Specification · Relation map · Lanes · Lay out · Fit | existing commands | Also in the title bar |
| Edge, editable | Withdraw relation | `rac.diagram.withdraw` | Same as Delete |

The `rac.run` submenu offers the three modes of §4 as separate items:
- **Quick run (not in the trace)**
- **Run and merge into the trace**
- **Full Check RaC**

The setting `rac.testRun` (`ask`, the default, or `quick`, `merge`, `fullCheck`) controls a fourth, plain **Run tests** item at the top of the submenu. With `ask`, that item shows a quick pick of the three modes, with the last choice first.

**Host .NET in the hover.** The Shift-key helper ([ShiftState](tools/vscode-rac/ShiftState/Program.cs)) starts the host's `dotnet.exe`. Publish it as a self-contained executable, so the extension works without .NET installed.

**Later.** Once [PLAN-Scaffolding.md](PLAN-Scaffolding.md) is implemented, add two items:
- **Check implementations**: `rac check --target …` on a product or operation box. It compares the spec with each declared implementation.
- **Scaffold…**: on a spec, it shows the `--diff` preview before writing.

## 3. Which tests a concept runs

A pure function `testsFor(trace, id)` in [trace.js](tools/vscode-rac/trace.js) returns the test node IDs, unit-tested in [trace.test.js](tools/vscode-rac/trace.test.js).

| Kind | Tests |
| --- | --- |
| Test | Itself |
| Criterion | Tests with `checks` → the criterion |
| Feature | The tests of every criterion that `belongsTo` it |
| Requirement | The tests of every criterion that `verifies` it. A feature that `satisfies` it does not add its other criteria: for `REQ-009`, [GraphChecks](tests/RaC.Checks/GraphChecks.cs) expects only the two latency tests. Requirements that `refine` it or are `partOf` it are followed transitively. |
| Spec | Every test it `contains` |

The result is grouped by runner:
- **native checks**: `…:TEST:AC-…`, run by RaC.Checks;
- **MSTest methods**: `…:TEST:<assembly>:<class>.<method>`, run through VSTest by RaC.Checks.

Before running, the command shows the count, for example "Run 4 tests for FEAT-PAYMENT-RETRY". An empty result explains which link is missing.

## 4. Three ways to run tests

Tests of scaffolded workspaces in other languages, such as TypeScript, Rust, PHP or Python, run through `rac test` ([PLAN-Scaffolding.md §8.4](PLAN-Scaffolding.md)). It runs them in a container, with the engine and image that the workspace's `rac.toolchain.json` names (§8.2). Once `rac collect` exists, their results come back to the trace. For the current C# examples, all three modes go through RaC.Checks in the `rac` container, so native checks and MSTest methods share one runner and one mapping to IDs ([SagaTestRun.cs](tests/RaC.Checks/SagaTestRun.cs)). Like `rac.check`, merge and full runs go through every framework in `rac.frameworks`, ending with the framework on screen. A quick run uses only the framework on screen. A run is allowed only in a trusted workspace.

| Mode | RaC.Checks arguments | Writes | Diagram |
| --- | --- | --- | --- |
| **Quick** | `--only <ids> --results .rac/quick/<fw>.json` | A small result file. The trace is untouched. | The selected boxes get a dashed overlay with the local status and the tooltip "run locally, not in the trace". The overlay is cleared when the trace reloads or a traced source changes. |
| **Merge** | `--only <ids> --merge` | `.rac/trace.<fw>.json`, with only the selected tests' evidence replaced | Reloads. A merged result is marked "merged run". The status bar warns that the trace mixes runs until the next full check. |
| **Full Check RaC** | none (the current `rac.check`) | The whole trace | Reloads, as today |

Changes to [RaC.Checks](tests/RaC.Checks/Program.cs):
- **`--only <id,…>`**:
  - The native criterion loop runs only the selected checks.
  - VSTest receives `--TestCaseFilter` built from the selected MSTest methods. [SagaTestRun](tests/RaC.Checks/SagaTestRun.cs) must then expect only those results, because it rejects any other count.
  - The framework's own self-checks (graph, SLA, policy) still run. They are fast and guard the runner.
  - Mutation and coverage scoring are skipped. Fuzz and property cases still run for the selected Saga methods, so `SagaMutations.Execute`, which does all four today, has to be split.
  - An unknown ID is an error, listed with its closest match.
- **`--results <file>`** writes `{framework, started, build, results: [{testId, scope, environment, status, reason}]}` and does not save the trace.
- **`--merge`**:
  - Loads the existing trace for the framework.
  - Refuses to run when any traced source hash differs from the current build inputs. The message says "sources changed since the trace; run Check RaC". A merge must never pair new evidence with stale declarations.
  - Replaces the `resultOf` evidence of the selected tests and keeps every other node.
  - Records the run in a new optional snapshot field, `merged: [{started, build, only}]`. The schema stays at 2 because the field is optional. [RaC.Graph](src/RaC.Graph/TraceGraph.cs), the CLI `summary` and the extension's status bar read it.
  - A merged test keeps no scores. Its box says "scores from the last full check only".

The extension's `Workspace.check` in [workspace.ts](tools/vscode-rac/glsp/workspace.ts) becomes `run(mode, ids?)`, keeping one queue. A run started while another is running waits, and a later full check supersedes queued quick and merge runs. A new setting, `rac.runCommand`, defaults to `rac test --target rac --framework ${framework} -- ${arguments}`. The default of `rac.checkCommand` changes to `rac test --target rac --framework ${framework}`, so neither needs .NET on the host. A value set by the user keeps working. The extension looks for `rac` in `.rac/bin/`, then on `PATH`, and offers to run `scripts/Initialize-Rac.ps1` when it finds none. For merge and quick runs, the container reads the current trace from `.rac/`, which is mounted. Both settings are added to `restrictedConfigurations`.

**Debug test.** Both cases below need .NET on the host, so the item appears only when the root `rac.toolchain.json` lists the `windows` platform for `rac`. Debugging inside the container needs a debugger in the image and a `pipeTransport` configuration. Add it as a later step.

- A native check starts `vscode.debug.startDebugging` with a `coreclr` configuration that runs the built RaC.Checks with `--only <id> --results …`.
- An MSTest method opens its declaration and runs `testing.debugAtCursor`, which needs the C# Dev Kit. Without it, the item explains what is missing.

## 5. Implementation order

1. **Menu plumbing.** Add the context attributes, the widget rebind and the right-click selection. Add `Explore`, `Open declaration`, `Copy ID`, `Check RaC` and the existing view commands. Make `rac.impact` and `rac.links` accept a `racId`.
2. **Graph selection.** Write `testsFor` and its unit tests against the Saga trace fixture.
3. **Runner.** Add `--only` and `--results` to RaC.Checks, then quick mode and the overlay in the diagram.
4. **Merge.** Add `--merge`, the `merged` field and its readers, and the status bar warning.
5. **Debug, documentation and settings.** Add Debug test. Update the [extension README](tools/vscode-rac/README.md) table of gestures and its settings section, and the root [README.md](README.md).

## 6. Verification

- `npm run check` and `npm test` in `tools/vscode-rac`. New unit tests cover `testsFor` for each kind (Saga: `FEAT-PAYMENT-RETRY`, `REQ-006`, a criterion, a test, the spec) and the context JSON each kind of box emits.
- [host-test.js](tools/vscode-rac/host-test.js) cannot open a native context menu. Instead it:
  - invokes each new command with the context object the menu would pass;
  - checks that a quick run leaves `.rac/trace.<fw>.json` byte for byte unchanged and draws the overlay;
  - checks that a merge changes only the selected evidence;
  - checks that a merge after a source edit is refused.
- RaC.Checks:
  - `--only SAGA:TEST:Saga.Tests:Saga.Tests.OrderSagaRetryTests.ForeignRejectionCannotUseRetry --results …` reports exactly one result.
  - An unknown ID exits with code 2.
  - The full runs on net10.0 and net11.0 still pass.
- Manual, in VS Code: right-click each kind of box, the canvas and an editable edge, and check the items and their order. Then run each of the three modes on `FEAT_PAYMENT_RETRY`.
