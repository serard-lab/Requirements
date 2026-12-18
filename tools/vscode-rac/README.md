# RaC Links

Open the folder containing RaC.slnx. Build and run the checks for at least one framework. Install the local VSIX or build the extension assets before using **Run RaC Links** in the Run and Debug panel (F5). The launch configuration opens the repository through `.vscode/RaC.code-workspace`, because VS Code leaves the extension host empty when asked for a folder that another window already has open. VS Code also reuses an extension host that is already open, whatever folder it shows, so close a stale one first. **Run RaC Links (payment retry diagram)** additionally opens the `FEAT_PAYMENT_RETRY` diagram on start.

Hold Shift before moving the pointer onto FEAT_PAYMENT_RETRY or RetrySwitch in examples/Saga/Saga.Rac/Saga.Specification.cs. The teal node is the selected concept. Arrows retain their graph direction and relationship names. The preview groups peers by direction, relation and kind, with up to four labels per group. Choose **Explore diagram** or run **RaC: Open Diagram Editor** with your cursor on a symbol to open the diagram editor beside the source.

## The RaC server

The diagram draws the specifications as their sources declare them, from `rac lsp`, a language server that reads them with Roslyn without running them. It reads the text of open editors too, so a relation typed in C# appears without saving or rebuilding. On this repository a warm edit took about 1.2 seconds to reach the live graph on Windows and 1.8 seconds through Podman. The evidence, meaning the runs and their scores, still comes from the newest trace of the same framework.

The extension starts `rac lsp` in a trusted workspace only, because the server loads the analyzers and source generators of the build. It looks for `rac` in `.rac/bin/`, which `scripts/Initialize-Rac.ps1` fills, then on `PATH`. **Run RaC Links** sets `RAC_EXECUTABLE` to the solution's build of `rac.dll`.

Run **RaC: Show Output** or select **RaC** in the Output panel. The log shows the workspace, saved trace, server mode, framework, launch command, build progress and any errors. The diagram can appear from the saved trace while the server is starting. Wait for **RaC server ready. Editing enabled.** before changing concepts. The same channel records checks, completed edits and reasons for rejected edits. Set the channel's log level to **Debug** to see graph updates and edit requests and retries.

`rac.server` chooses where the server runs. `host` needs the .NET SDK: the server builds the recorded projects when their `rac.inputs` is missing or older than the project, and reads them in place. `container` needs only `rac` and Podman or Docker: the server runs in the rac container, with the workspace mounted read-only at `/work`, and the extension maps the paths. `auto`, the default, follows the platforms that `rac.toolchain.json` gives the `rac` target: `windows` means the host, and `linux`, the default, means the container. The setting can only be set per computer or per user, not by a workspace.

Without a server, the diagram shows the newest trace and cannot be edited.

## Diagram editor

The editor is built on Eclipse GLSP. Its server runs inside the extension host, lays the graph out with ELK and draws the live graph of the RaC server. It shows the selected concept with a teal border, its direct relations and its verification path. A specification is drawn as a frame that nests its concepts, one group per kind, with no **contains** edges. Choosing **Explore diagram** on another symbol reuses the same tab.

| Gesture | Effect |
| --- | --- |
| Right-click a symbol in a C# editor, then **RaC: Show in Diagram** | Open the diagram if needed and explore that concept |
| Click a TEST box with `rac.followSelection` on (the default) | Open the test file beside the diagram and select the test declaration. The diagram keeps keyboard focus |
| Double-click a box | Explore that concept |
| Ctrl-click a box | Open its C# declaration and focus the editor |
| Double-click the name of a box | Rename the declaration and every reference to it |
| Pick a relation in the palette, then click the source and the target | Declare the relation in the source |
| Select a relation and press Delete | Withdraw the relation from the source |
| Drag the end of a relation to another box | Move the relation |
| Pick **requirement** or **feature** in the palette, then click the canvas | Add a new declaration after its siblings |
| Ctrl+Z, Ctrl+Y | Undo or redo the last diagram edit, in the source too |
| **RaC: Rename Concept** in a C# editor's context menu | Rename the concept under the cursor, as from the diagram |
| Drag a box, scroll, drag the background | Arrange, zoom and pan |

**RaC: Fit Diagram to Screen** shows the whole graph.

### Box positions

The positions you arrange are kept in `.rac-layout.local.yaml` at the root of the workspace folder, like a `.env`: one file per computer, ignored by Git. Each view is named by its kind and what it shows, such as `explore SAGA:FEAT-PAYMENT-RETRY` or `lanes SAGA`, and each box by its stable ID, so a descriptive rename keeps its place. ELK places the boxes that the file does not list. The extension writes the file a second after a box is moved and reads it again when it changes, so a position typed by hand shows at once. A file that does not match [its schema](../../meta/rac-layout.schema.json) is reported and left unchanged until it is fixed. **RaC: Lay Out Diagram** forgets the positions of the view on screen and lays it out again.

### Relation map and traceability lanes

The buttons in the diagram's title bar switch the specification of the current diagram between three views: **RaC: Show Specification**, **RaC: Show Relation Map** and **RaC: Show Traceability Lanes**.

The relation map draws one box per kind with its number of concepts, for example `Requirement ×12`. It draws one edge per relation between two kinds, labelled with its name and number of links, for example `verifies · 20` from Criterion to Requirement. The amber numbers at each end are the multiplicities found in the trace. The number near Requirement, `1..3`, says that each criterion verifies one to three requirements. The number near Criterion, `0..5`, says that a requirement is verified by zero to five criteria. A lower bound of 0 means that some concept has no such link. Double-click a relation to open its lanes, or a kind to open the lanes of every relation it takes part in.

The traceability lanes draw every concept of the chosen kinds as its own box, from tests on the left to requirements and risks on the right. Each link is drawn with its name. Without a filter they follow **checks**, **verifies**, **satisfies**, **addresses**, **refines** and **derivedFrom**. Each box counts its links per relation: `← verifies 2` on a requirement, `checks → 1` on a test. A zero is shown when most concepts of that kind have the link, and the box then gets a dashed red border. In the Saga example this marks `REQ-004`, which has neither a criterion nor a feature. The boxes are the concepts themselves, so every gesture in the table above also works in the lanes.

### Edits go to the C# editors

A relation that the specification declares with a marker interface can be edited: **satisfies**, **verifies**, **refines**, **derivedFrom**, **requires**, **addresses**, **controlledBy**, **whenEnabled** and **whenDisabled**. They are drawn in a lighter blue. Declaring one adds the interface, for example `ISatisfies<REQ_003_Release_Stock_Within_30_Seconds>`, to the base list of the class that declares the source concept. Roslyn computes the edit on the symbols, so an alias, a qualified name or a partial class is found, and the rest of the file keeps its layout. A criterion declares its relations on the class tagged with `[Id(typeof(...))]`. The palette only accepts the kinds a relation may join; the server gives these rules. Relations that RaC derives from the code, such as **belongsTo**, **checks** and **calls**, are grey and cannot be edited in the diagram. A relation that comes from a generic base type, such as the requirement of a `LatencyMeasure`, is edited in the source.

The edit goes to the editor and is not saved: undo it with Ctrl+Z in the diagram or in the text editor, and save it as any other change. The diagram draws it as soon as the server has read the new text. An edit computed on a graph that the text has outrun is refused and tried again once on the next graph; it is never applied at a shifted offset. Undo in the diagram gives back the exact text that the edit replaced while that text is unchanged.

A rename goes through the server too, in both server modes, and renames every reference in the products, specifications and tests, and a file named after the type. The numbered prefix of a requirement or a criterion is its ID, so `REQ_008_Request_Payment_After_Reservation` renamed to `REQ_008_Request_Payment` stays `REQ-008` and is applied at once. The ID of a feature, a toggle or an operation follows its name: the diagram then names the IDs that change and asks first, because evidence recorded under the old ID no longer attaches until the next run. A new requirement is a `FunctionalRequirement` with the statement you type and a placeholder intent to complete; undo takes it back while it is unchanged.

The same edits are offered in the C# editor as quick fixes: on a feature that satisfies no requirement, *Declare `ISatisfies<…>`*; on a requirement that nothing verifies, *Declare `IVerifies<…>`* on the criteria of the features that satisfy it.

The status bar shows the server's state, then the evidence: results current, or the number of tests with stale results. A test box whose evidence was produced on other code keeps its colour, gets a dashed border and names the concept that changed. The trace records, for each test, a digest of each concept its evidence rests on: the test, its criteria, their features and requirements, and the operations it calls. Formatting and comments do not change a digest. With the default `rac.checks` setting, `afterSave`, saving a specification, product or test file runs `rac.checkCommand` in the workspace folder, once for each framework in `rac.frameworks` (`net10.0` and `net11.0` by default), one after the other. The framework the diagram shows runs last, so its trace is the newest at the end. A check run takes about a minute and a half per framework on this repository. Set `rac.checks` to `manual` to run **RaC: Run Checks and Refresh Trace** yourself. The command only runs in a trusted workspace.

### Selections follow each other

With `rac.followSelection` on, selecting a box moves an editor that already shows its file to the declaration, without taking the keyboard. Placing the cursor on a symbol in a C# editor selects and centres its box when it is drawn. With the server, this follows unsaved text. Without it, positions come from the trace, so the second direction waits for a current trace.

### Test boxes

Feature and requirement diagrams follow direct criteria through **checks** to their tests. Each test box holds its declaration as `file:line` and its own runs as status, scope and environment, with a count when several runs share them. The box takes the colour of its worst run. Green means passed, amber means pending and red means failed. A test without a run is purple. For example, `FEAT_PAYMENT_RETRY` includes `ForeignRejectionCannotUseRetry` in `tests/Saga.Tests/OrderSagaRetryTests.cs`. A run is drawn as its own EVIDENCE box, linked to its test by **resultOf**, only when it is the explored concept. Counts refer to scoped executions.

The boxes of the three Saga.Tests methods also show the seed, Fuzz and Property cases passed, statement Coverage of OrderSaga.cs with the lines never reached, Mutation variants detected and the name of each surviving change. The coverage and mutation denominators are the same for each method. Use **RaC: Show Related Symbols and Evidence** to open the recorded result for the killed changes and the first failing case. Run RaC.Checks to produce scores. Unscored tests have no score rows.

The default `rac.diagramHover` setting is `shift`. VS Code does not include modifiers in its hover request. For local Windows sessions, the packaged .NET 10 helper checks Shift once when a symbol hover is requested while VS Code is focused. It does not listen for keystrokes or keep a history. The helper uses the standard Program Files dotnet installation. Use `always` to skip this check or `off` to hide the RaC hover. Normal C# documentation remains controlled by VS Code. If a hover is already open, move away and re-enter while holding Shift.

Everything is generated locally. The hover preview is drawn with beautiful-mermaid and resvg and embeds its PNG; its Mermaid source is saved in extension storage. The diagram editor bundles Eclipse GLSP, Sprotty and ELK. No graph contents are sent to a remote service. The extension is licensed under MIT. `dist/NOTICE.md` lists every bundled package with its license and source, and the build fails on a license that has not been reviewed.

Use **RaC: Show Change Impact** on a symbol to see the dependencies that a change can affect. All commands use the newest schema 2 .rac/trace.net*.json file. Roslyn resolves exact declaration and reference spans at build and check time. The editor uses those spans and the graph's navigation and impact projections directly. Rebuild and rerun after edits. Dirty or mismatched indexed sources suppress navigation. The index represents declared feature bindings, static references and native check results. It does not prove execution of each method or overall compliance.

### Test the extension

On this repository with net10.0, `./scripts/Test-RacServer.ps1` measured a 293 MiB working set on Windows and 324 MiB with `-Target rac` on Podman after three unsaved edits and their reversals. These figures cover the language server alone. Allow extra memory for VS Code, the C# extension, the build and the container engine. See [the measurements](../../PLAN-Bidirectional.md#13-status) for startup time and edit latency.

Run these scripts from the repository root in PowerShell 7. The first builds the server and writes both traces. The second installs the locked npm packages, builds and checks the extension, runs the Node tests and opens an isolated VS Code Insiders profile for each server mode. The runner looks for `Code - Insiders.exe` on Windows and `code-insiders` on other platforms. CI downloads the Linux x64 Insiders build.

```powershell
./scripts/Test-Solution.ps1 -Checks
./scripts/Test-Extension.ps1 -ServerMode host,container
```

Omit `-ServerMode` to run just the npm steps. To repeat only the editor test, use `./scripts/Test-Extension.ps1 -Step editor -ServerMode host` or select `container`. Supply `-CodePath` if VS Code Insiders is installed elsewhere. Each run uses the Release build of `rac.dll`. The test covers hover, navigation, unsaved edits, diagnostics, undo, version conflicts, rename, stale results and layout on Saga. Results and logs are under `.claude_tmp/vscode-*/`. **Test RaC Links** (F5) uses your editor profile and writes its result under `.claude_tmp/host-<pid>/`. Both use a separate layout file.

Run `./scripts/New-RacLinksPackage.ps1` to rebuild the offline VSIX in `tools/vscode-rac/vsix_builds`.
