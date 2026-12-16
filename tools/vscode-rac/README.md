# RaC Links

Open the folder containing RaC.slnx. Build and run the checks for at least one framework. Install the local VSIX or build the extension assets before using **Run RaC Links** in the Run and Debug panel (F5). The launch configuration opens the repository through `.vscode/RaC.code-workspace`, because VS Code leaves the extension host empty when asked for a folder that another window already has open. VS Code also reuses an extension host that is already open, whatever folder it shows, so close a stale one first. **Run RaC Links (payment retry diagram)** additionally opens the `FEAT_PAYMENT_RETRY` diagram on start.

Hold Shift before moving the pointer onto FEAT_PAYMENT_RETRY or RetrySwitch in examples/Saga/Saga.Rac/Saga.Specification.cs. The teal node is the selected concept. Arrows retain their graph direction and relationship names. The preview groups peers by direction, relation and kind, with up to four labels per group. Choose **Explore diagram** or run **RaC: Open Diagram Editor** with your cursor on a symbol to open the diagram editor beside the source.

## Diagram editor

The editor is built on Eclipse GLSP. Its server runs inside the extension host, lays the graph out with ELK and reads the newest trace. It shows the selected concept with a teal border, its direct relations and its verification path. A specification is drawn as a frame that nests its concepts, one group per kind, with no **contains** edges. Choosing **Explore diagram** on another symbol reuses the same tab.

| Gesture | Effect |
| --- | --- |
| Right-click a symbol in a C# editor, then **RaC: Show in Diagram** | Open the diagram if needed and explore that concept |
| Double-click a box | Explore that concept |
| Ctrl-click a box | Open its C# declaration |
| Double-click the name of a box | Rename the declaration through the C# language service |
| Pick a relation in the palette, then click the source and the target | Declare the relation in the source |
| Select a relation and press Delete | Withdraw the relation from the source |
| Drag the end of a relation to another box | Move the relation |
| Pick **requirement** or **feature** in the palette, then click the canvas | Append a new declaration to the file of its siblings |
| Ctrl+Z, Ctrl+Y | Undo or redo the last diagram edit, in the source too |
| Drag a box, scroll, drag the background | Arrange, zoom and pan |

**RaC: Lay Out Diagram** computes the layout again and **RaC: Fit Diagram to Screen** shows the whole graph. Positions that you arrange are kept until another concept is explored.

### Relation map and traceability lanes

The buttons in the diagram's title bar switch the specification of the current diagram between three views: **RaC: Show Specification**, **RaC: Show Relation Map** and **RaC: Show Traceability Lanes**.

The relation map draws one box per kind with its number of concepts, for example `Requirement ×12`. It draws one edge per relation between two kinds, labelled with its name and number of links, for example `verifies · 20` from Criterion to Requirement. The amber numbers at each end are the multiplicities found in the trace. The number near Requirement, `1..3`, says that each criterion verifies one to three requirements. The number near Criterion, `0..5`, says that a requirement is verified by zero to five criteria. A lower bound of 0 means that some concept has no such link. Double-click a relation to open its lanes, or a kind to open the lanes of every relation it takes part in.

The traceability lanes draw every concept of the chosen kinds as its own box, from tests on the left to requirements and risks on the right. Each link is drawn with its name. Without a filter they follow **checks**, **verifies**, **satisfies**, **addresses**, **refines** and **derivedFrom**. Each box counts its links per relation: `← verifies 2` on a requirement, `checks → 1` on a test. A zero is shown when most concepts of that kind have the link, and the box then gets a dashed red border. In the Saga example this marks `REQ-004`, which has neither a criterion nor a feature. The boxes are the concepts themselves, so every gesture in the table above also works in the lanes.

### Edits go to the C# source

A relation that the specification declares with a marker interface can be edited: **satisfies**, **verifies**, **refines**, **derivedFrom**, **requires**, **addresses**, **controlledBy**, **whenEnabled** and **whenDisabled**. They are drawn in a lighter blue. Declaring one adds the interface, for example `ISatisfies<REQ_003_Release_Stock_Within_30_Seconds>`, to the base list of the class that declares the source concept, and saves the file. A criterion declares its relations on the class tagged with `[Id(typeof(...))]`. The palette only accepts the kinds a relation may join. Relations that RaC derives from the code, such as **belongsTo**, **checks** and **calls**, are grey and cannot be edited in the diagram. A relation that comes from a generic base type, such as the requirement of a `LatencyMeasure`, is edited in the source.

An edit is drawn at once as *pending*, dashed and amber, because the trace no longer matches the source. The status bar shows the state: current, stale, edits pending checks, or checks running. With the default `rac.checks` setting, `afterDiagramEdit`, the editor then runs `rac.checkCommand` in the workspace folder, once for each framework in `rac.frameworks` (`net10.0` and `net11.0` by default), one after the other. The framework the diagram shows runs last, so its trace is the newest at the end, and the diagram keeps that framework during the run. When the new trace is written the diagram reloads and the pending marks disappear. A check run takes about a minute and a half per framework on this repository, so about three and a half minutes for both. Set `rac.frameworks` to one framework for faster feedback, or set `rac.checks` to `manual` to run **RaC: Run Checks and Refresh Trace** yourself. The command only runs in a trusted workspace. If the checks fail, the diagram keeps its pending edits and offers the output.

Undo restores the exact text that the edit replaced when the file has not changed since. Removing a declaration is left to the source editor, where its references are visible. A new requirement is a `FunctionalRequirement` with the statement you type and a placeholder intent to complete.

### Selections follow each other

With `rac.followSelection` on, selecting a box moves an editor that already shows its file to the declaration, without taking the keyboard. Placing the cursor on a traced symbol in a C# editor selects and centres its box when it is drawn. Positions come from the trace, so the second direction waits for a current trace.

### Test boxes

Feature and requirement diagrams follow direct criteria through **checks** to their tests. Each test box holds its declaration as `file:line` and its own runs as status, scope and environment, with a count when several runs share them. The box takes the colour of its worst run. Green means passed, amber means pending and red means failed. A test without a run is purple. For example, `FEAT_PAYMENT_RETRY` includes `ForeignRejectionCannotUseRetry` in `tests/Saga.Tests/OrderSagaRetryTests.cs`. A run is drawn as its own EVIDENCE box, linked to its test by **resultOf**, only when it is the explored concept. Counts refer to scoped executions.

The boxes of the three Saga.Tests methods also show the seed, Fuzz and Property cases passed, statement Coverage of OrderSaga.cs with the lines never reached, Mutation variants detected and the name of each surviving change. The coverage and mutation denominators are the same for each method. Use **RaC: Show Related Symbols and Evidence** to open the recorded result for the killed changes and the first failing case. Run RaC.Checks to produce scores. Unscored tests have no score rows.

The default `rac.diagramHover` setting is `shift`. VS Code does not include modifiers in its hover request. For local Windows sessions, the packaged .NET 10 helper checks Shift once when a symbol hover is requested while VS Code is focused. It does not listen for keystrokes or keep a history. The helper uses the standard Program Files dotnet installation. Use `always` to skip this check or `off` to hide the RaC hover. Normal C# documentation remains controlled by VS Code. If a hover is already open, move away and re-enter while holding Shift.

Everything is generated locally. The hover preview is drawn with beautiful-mermaid and resvg and embeds its PNG; its Mermaid source is saved in extension storage. The diagram editor bundles Eclipse GLSP, Sprotty and ELK. No graph contents are sent to a remote service. The extension is licensed under MIT. `dist/NOTICE.md` lists every bundled package with its license and source, and the build fails on a license that has not been reviewed.

Use **RaC: Show Change Impact** on a symbol to see the dependencies that a change can affect. All commands use the newest schema 2 .rac/trace.net*.json file. Roslyn resolves exact declaration and reference spans at build and check time. The editor uses those spans and the graph's navigation and impact projections directly. Rebuild and rerun after edits. Dirty or mismatched indexed sources suppress navigation. The index represents declared feature bindings, static references and native check results. It does not prove execution of each method or overall compliance.

From tools/vscode-rac run `npm ci --ignore-scripts`, `npm run build`, `npm run check` and `npm test` after both framework runs. `host-test.js` exercises the editor inside VS Code, including relation edits and undo on the Saga example; run it with `--extensionDevelopmentPath` and `--extensionTestsPath`, and with a separate `--user-data-dir` when VS Code is already open. To run it in your own profile instead, pick **Test RaC Links** in the Run and Debug panel (F5); the result is written to `.rac/host-test.txt`. From the repository root, run `./scripts/New-RacLinksPackage.ps1` to rebuild the offline VSIX in `tools/vscode-rac/vsix_builds`.
