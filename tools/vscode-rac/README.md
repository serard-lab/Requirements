# RaC Links

Open the folder containing RaC.slnx. Build and run the checks for at least one framework. Install the local VSIX or build the extension assets before using **Run RaC Links** in the Run and Debug panel (F5). The launch configuration opens the repository through `.vscode/RaC.code-workspace`, because VS Code leaves the extension host empty when asked for a folder that another window already has open. VS Code also reuses an extension host that is already open, whatever folder it shows, so close a stale one first. **Run RaC Links (payment retry diagram)** additionally opens the `FEAT_PAYMENT_RETRY` diagram on start.

Hold Shift before moving the pointer onto FEAT_PAYMENT_RETRY or RetrySwitch in examples/Saga/Saga.Rac/Saga.Specification.cs. The teal node is the selected concept. Arrows retain their graph direction and relationship names. The preview groups peers by direction, relation and kind, with up to four labels per group. Choose **Explore diagram** or run **RaC: Open Diagram Editor** with your cursor on a symbol to open the diagram editor beside the source.

## The RaC server

The diagram draws the specifications as their sources declare them, from `rac lsp`, a language server that reads them with Roslyn without running them. It reads the text of open editors too, so a relation typed in C# appears without saving or rebuilding. On this repository a warm edit took about 1.2 seconds to reach the live graph on Windows and 1.8 seconds through Podman. The evidence, meaning the runs and their scores, still comes from the newest trace of the same framework.

The extension starts `rac lsp` in a trusted workspace only, because the server loads the analyzers and source generators of the build. By default it starts with VS Code, in the first folder that holds `RaC.slnx` or a trace in `.rac/`, so that the first diagram finds the live graph ready. The status bar shows its progress. Set `rac.startServer` to `onDiagram` to wait for the first diagram instead. It looks for `rac` in `.rac/bin/`, which `scripts/Initialize-Rac.ps1` fills, then on `PATH`. **Run RaC Links** sets `RAC_EXECUTABLE` to the solution's build of `rac.dll`.

Run **RaC: Show Output** or select **RaC** in the Output panel. The log shows the workspace, saved trace, server mode, framework, launch command, build progress, the builds after a change and any errors. The diagram can appear from the saved trace while the server is starting. Wait for **RaC server ready. Editing enabled.** before changing concepts. The same channel records checks, completed edits and reasons for rejected edits. Set the channel's log level to **Debug** to see graph updates and edit requests and retries.

The server reads the specification projects that the workspaces were generated from, their test projects, and the projects that they reference. Each workspace that `rac scaffold` writes, such as `examples/Builder/Builder.PHP`, records its specification project in `.rac-scaffold.json`:

```json
"specification": "../Builder.Rac/Builder.Rac.csproj",
```

The path is relative to the workspace. The RaC output lists the projects and the workspaces that name each, such as `Builder.Rac for Builder.PHP, Builder.Python, Builder.Rust, Builder.TypeScript`. When no record names one, as with records that an older `rac` wrote, the server reads every specification of the solution. Run `rac scaffold` again to add the line, or write it. `rac lsp --project <csproj>` names the projects instead.

The test projects of a specification are those of the workspace that reference it and reference nothing that the named specifications do not already reference, such as `tests/Saga.Tests` for `Saga.Rac`. Their runs are the evidence on the test boxes, such as the Fuzz, Property, Coverage and Mutation rows of the Saga tests: without them, the live graph has no such test and the diagram drops its results. RaC's own tests that read the specifications, such as `RaC.Scaffold.Tests`, would bring RaC's projects and stay out, as do the projects that are not tests, such as `RaC.Checks`. The RaC output lists them after the specifications.

`rac.server` chooses where the server runs. `host` needs the .NET SDK: the server builds the named projects, for its framework only, when their `rac.inputs` is missing or older than the project, and reads them in place. `container` needs only `rac` and Podman or Docker: the server runs in the rac container, with the workspace mounted read-only at `/work`, and the extension maps the paths. `auto`, the default, follows the platforms that `rac.toolchain.json` gives the `rac` target: `windows` means the host, and `linux`, the default, means the container. The setting can only be set per computer or per user, not by a workspace. On the host, the server reuses the workspace's own build.

Without a server, the diagram shows the newest trace and cannot be edited.

### The container's build

The container never sees the host's `bin`, `obj` and `artifacts`, because their paths and tools are those of Windows. So it builds the server, the named specification projects and their tests itself, which writes the `rac.inputs` manifests that it reads. It writes a solution of `src/RaC.Cli` and those projects to `artifacts/rac-lsp.slnx`, in its build folder, and runs one `dotnet build` of it, which restores first. The RaC output shows it:

```text
> write artifacts/rac-lsp.slnx: RaC.Cli, Builder.Rac, Result.Rac, Saga.Rac, Saga.Tests
> dotnet build artifacts/rac-lsp.slnx -c Release -p:RacFramework=net11.0 --nologo -v quiet -p:ShouldUnsetParentConfigurationAndPlatform=false
```

RaC's own tests, the templates and the other projects of `RaC.slnx` are not built. The projects that the solution does not list, such as `Builder.CSharp`, are built with its configuration. When no record names a specification, the container restores and builds the whole of `RaC.slnx` instead. The restore covers every framework, but the build covers only the framework that the server reads, with `-p:RacFramework=<framework>`. `Directory.Build.targets` narrows each project that targets that framework to it. A project that does not target it, such as the `netstandard2.0` source generator of Builder, builds its own. The products that other products take as packages are still packed for every framework. `rac.containerBuild` says what happens to that build:

| Value | Effect |
| --- | --- |
| `keep`, the default | The build goes to a named volume, mounted at `/work/artifacts`, and the registry that it publishes products to goes to a second one, mounted at `/work/Registries/.nuget/feed`. The next start skips the build when nothing that it reads changed, and otherwise restores and builds only what changed. The first start still builds everything. |
| `discard` | Every start builds from the start, and the build goes away with the container. This is `rac lsp --target rac --discard-build`. |

Each workspace and framework has its own volumes, named `rac-build-rac-<framework>-<hash>` and `rac-build-rac-<framework>-<hash>-registries-nuget-feed`, where the hash comes from the workspace's path. The RaC output names them when the server starts. To build from the start once, close the diagram or VS Code, then remove both:

```powershell
podman volume ls --filter name=rac-build-
podman volume rm rac-build-rac-net11.0-<hash> rac-build-rac-net11.0-<hash>-registries-nuget-feed
```

With Docker, run the same commands with `docker`. A new image of the `rac` target builds again at the next start. Remove the volumes too if that build fails: the build files of the older SDK stay in them.

Only one container builds in a volume at a time. When another container uses it, such as the server of a window that is reloading, the new server waits up to 30 seconds for it to stop. If it is still running, as with a second VS Code window on the same folder, the new server builds from the start in its own container and says so in the RaC output.

The container goes away when the server stops. When the launcher is killed instead, as when a debugger stops VS Code with its process tree, the server sees its input close and stops, and the container removes itself 10 seconds later. Before, such a container stayed and kept the volume, so the next start waited 30 seconds, then built from the start. A container that an older `rac` left behind still stays: `podman ps --filter label=io.rac.run=1` lists them, and `podman rm --force <name>` removes one. In this repository, `scripts/Remove-RacContainer.ps1 -Name <name>` removes them by name or ID, and `-All` removes every one, a running server's included; both keep the named volumes.

The products that other products use as packages, such as `Result.CSharp`, are published to the kept registry. NuGet packs one again only when its build changed, so the projects that use it are not compiled again at each start.

Even when nothing changed, MSBuild takes about 30 seconds over the Windows mount to find that out. So before it starts the container, `rac` computes on the host a fingerprint of what the build reads:

- the folders of `src/RaC.Cli`, of the named specification projects and their tests, and of every project that they reference, through a project reference or a package that a project of the workspace makes, such as `Result.CSharp`;
- the `Directory.*`, `global.json`, `nuget.config` and `.editorconfig` files above those folders;
- `Registries/.nuget`, without its feed.

It hashes the path, size and time of each file, without reading them, and leaves out `bin`, `obj` and the other folders that builds and installs fill. The build volume keeps the fingerprint of its last build that succeeded, with the image that ran it. When a start computes the same one, it skips the build and starts the server. Any edit changes a file's time, even an edit that is undone later, so the next start builds again. A project that names another one through a property, an item or a wildcard cannot be followed: the RaC output says so, and the container then builds at each start.

Each phase of the start shows its time in the RaC output:

```text
Read the .rac-scaffold.json files in 0.1 s. They name the specification projects that rac builds and reads: …
Found the test projects of these specifications in 0.2 s: Saga.Tests.
Connected to podman 6.2.1 in 0.5 s.
Fingerprinted 618 files of 21 projects in 0.1 s: 7254fe94048e6b10.
Image localhost/rac-toolchain-rac:004c9a2d80c11453 ready in 0.4 s.
Container rac-rac-3a84313860174d388f29fe2f97cae793 started in 1.1 s.
Checked the tools and the last build in 1.3 s.
Nothing that the build reads changed since the last one (fingerprint 7254fe94048e6b10): its steps are skipped.
> dotnet artifacts/bin/RaC.Cli/release_net11.0/rac.dll lsp --workspace /work --framework net11.0 …
Loaded 7 projects of the Release net11.0 build in 1.2 s: Builder.CSharp, Builder.Rac, Result.CSharp, Result.Rac, Saga.CSharp, Saga.Rac, Saga.Tests.
Read the specifications in 11.0 s: 1975 sites, 0 diagnostics.
```

### Builds after a change

The server reads the text of the sources itself, so an edit needs no build. A build is still needed when a file is added to or removed from a project, when a project file or a `Directory.*` file changes, and when a source generator changes. The server builds these projects again by itself, for its framework only. Without that, the container's build would wait for the next start.

The editor watches the disk for the server: VS Code's file watcher receives the host's file system events for `{examples,src,tests}/**/*.{cs,csproj}`, `**/Directory.*` and `**/rac.inputs`, and passes them on. The server cannot watch the disk itself, because a bind mount from Windows does not pass the host's events to the container.

| What changed on disk | What the server builds |
| --- | --- |
| A source, saved, added or deleted | Its project, the nearest project file above it, such as `Builder.Rac` for `examples/Builder/Builder.Rac/Builder.Criteria.cs`, and every loaded project that compiles it, such as a linked file |
| A project file | That project, after a restore, because it can change the packages |
| A `Directory.*` file | Each named specification project and test project, or the whole solution when none is named, after a restore, when a loaded project is under its folder |
| The output of a build: `bin`, `obj`, `artifacts` | Nothing |
| A project that the server does not load, such as the golden output of a template | Nothing |

The server loads the named specification projects, their test projects, and the projects that they reference. Without named projects, it loads every specification project, the tests that name criteria, and the projects that they reference. A project that a loaded project takes as a reference or an analyzer, such as `Builder.CSharp.Generator`, is built too. The changes of the same second go into one build, and a build includes the projects that it references, as `dotnet build` does.

The diagram stays editable while the server builds, and the status bar shows `RaC: building Builder.Rac`. The RaC output shows the files that changed, the projects built, the time taken and the compiler's errors. A failed build leaves the last good build in use. Then the server compares the manifests with those it loaded. It reads the workspace again only when they changed, such as for a new source, a new reference or a rebuilt reference assembly of `RaC.Sdk`. A rebuilt source generator runs only in a new server: the server says so, and **Developer: Reload Window** starts one.

On this repository, a change to `Builder.Criteria.cs` that adds nothing built `Builder.Rac` again in 1.4 seconds through Podman and 0.7 on Windows, and the workspace stayed loaded. `scripts/Test-RacServer.ps1 -Changed <file>` measures it.

In the container, the server always builds after a change. On the host, it builds only when `rac.checks` is `manual`: with `afterSave`, the checks build the same projects after each save, and two builds at once would write the same `obj` folders. The option is `rac lsp --rebuild-on-change`.

## Diagram editor

The editor is built on Eclipse GLSP. Its server runs inside the extension host, lays the graph out with ELK and draws the live graph of the RaC server. It shows the selected concept with a teal border, its direct relations and its verification path. A specification is drawn as a frame that nests its concepts, one group per kind, with no **contains** edges. Choosing **Explore diagram** on another symbol reuses the same tab.

| Gesture | Effect |
| --- | --- |
| Right-click a C# symbol or PHP declaration, then **RaC: Show in Diagram** | Open the diagram if needed and explore that concept |
| Click a TEST box with `rac.followSelection` on (the default) | Open the test file beside the diagram and select the test declaration. The diagram keeps keyboard focus |
| Double-click a box | Explore that concept |
| Ctrl-click a box | Open its declaration and focus the editor: in the PHP projection on screen if it declares the concept, else in C# |
| Double-click the name of a box | Rename the declaration and every reference to it |
| Pick a relation in the palette, then click the source and the target | Declare the relation in the source |
| Select a relation and press Delete | Withdraw the relation from the source |
| Drag the end of a relation to another box | Move the relation |
| Pick **requirement** or **feature** in the palette, then click the canvas | Add a new declaration after its siblings |
| Ctrl+Z, Ctrl+Y | Undo or redo the last diagram edit, in the source too |
| **RaC: Rename Concept** in a C# editor's context menu | Rename the concept under the cursor, as from the diagram |
| Drag a box, scroll, drag the background | Arrange, zoom and pan |

In PHP, try **RaC: Show in Diagram** on `AbstractBuilder` in [AbstractBuilder.php](../../examples/Builder/Builder.PHP/packages/builder/src/AbstractBuilder.php#L27). It opens the same `BUILDER:PRODUCT` diagram as the C# declaration. Try `buildAsync` to explore `BUILDER:OP-BUILD` in the same tab. RaC matches the product name within the component in `.rac-scaffold.json`, reads operation IDs from method PHPDoc and looks up acceptance test classes and their `check` methods in the scaffold’s criterion list. While an editor shows a file of a PHP projection, selecting a box in the diagram opens the projection's declaration of that concept in the same column, at the method or class name. Select the **Add** box of `AbstractBuilder`, and `add` opens in [ListBuilder.php](../../examples/Builder/Builder.PHP/packages/builder/src/ListBuilder.php#L43): the C# product declares every operation, the PHP projection each in its own class. Concepts that only C# declares, such as requirements, features and test methods, open in C# as before. Diagram edits still use C#.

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

With `rac.followSelection` on, selecting a box moves an editor that already shows its file to the declaration, without taking the keyboard. Placing the cursor on a symbol in a C# editor selects and centres its box when it is drawn. With the server, this follows unsaved text. Without it, positions come from the trace, so the second direction waits for a current trace. In a PHP projection, place the cursor on the line that declares a class, a method with its ID in its PHPDoc, or an acceptance test: the ID comes from the text, so this works on unsaved text and with a stale trace. When an editor shows a file of a PHP projection, selecting a box opens the projection's declaration in that editor's column, even from another file of the projection.

### Test boxes

Feature and requirement diagrams follow direct criteria through **checks** to their tests. Each test box holds its declaration as `file:line` and its own runs as status, scope and environment, with a count when several runs share them. The box takes the colour of its worst run. Green means passed, amber means pending and red means failed. A test without a run is purple. For example, `FEAT_PAYMENT_RETRY` includes `ForeignRejectionCannotUseRetry` in `tests/Saga.Tests/OrderSagaRetryTests.cs`. A run is drawn as its own EVIDENCE box, linked to its test by **resultOf**, only when it is the explored concept. Counts refer to scoped executions.

The boxes of the three Saga.Tests methods also show the seed, Fuzz and Property cases passed, statement Coverage of OrderSaga.cs with the lines never reached, Mutation variants detected and the name of each surviving change. The coverage and mutation denominators are the same for each method. Use **RaC: Show Related Symbols and Evidence** to open the recorded result for the killed changes and the first failing case. Run RaC.Checks to produce scores. Unscored tests have no score rows.

The default `rac.diagramHover` setting is `shift`. VS Code does not include modifiers in its hover request. For local Windows sessions, the packaged .NET 10 helper checks Shift once when a symbol hover is requested while VS Code is focused. It does not listen for keystrokes or keep a history. The helper uses the standard Program Files dotnet installation. Use `always` to skip this check or `off` to hide the RaC hover. Normal C# documentation remains controlled by VS Code. If a hover is already open, move away and re-enter while holding Shift.

Everything is generated locally. The hover preview is drawn with beautiful-mermaid and resvg and embeds its PNG; its Mermaid source is saved in extension storage. The diagram editor bundles Eclipse GLSP, Sprotty and ELK. No graph contents are sent to a remote service. The extension is licensed under MIT. `dist/NOTICE.md` lists every bundled package with its license and source, and the build fails on a license that has not been reviewed.

Use **RaC: Show Change Impact** on a symbol to see the dependencies that a change can affect. All commands use the newest schema 2 .rac/trace.net*.json file. Roslyn resolves exact declaration and reference spans at build and check time. The editor uses those spans and the graph's navigation and impact projections directly. Rebuild and rerun after edits. Dirty or mismatched indexed sources suppress navigation. The index represents declared feature bindings, static references and native check results. It does not prove execution of each method or overall compliance.

## The designs of a SysML system

A system workspace, such as `models/plans.yaml` with its SysML files, has its own server: `rac design serve`, which derives the designs as `rac design derive` does, from the text of open editors too, and writes no file. It needs no build. It runs where `rac.server` says, as the RaC server does: on the computer, with `rac` found as for the RaC server, or in the rac container, which builds rac from the sources of the folder of `rac.toolchain.json` above the system workspace and reads it at `/work`, its paths mapped both ways. The first start in the container builds rac and takes minutes. It starts with the first of these commands, for the workspace of the active file or the one you pick:

| Command | What it does |
| --- | --- |
| **RaC: Open Design Views** | Shows the views of the designs beside the editor: the components of every plan with what is outside, the classes of each design, the state machine of a part and the sequence of each scenario. They are drawn again a moment after each change, saved or not. When the system cannot be read, the last views stay, marked stale, with the errors. The errors are also on their lines in the SysML editors. |
| **RaC: Draw Design View** | Draws a view of the designs in the diagram editor, laid out by ELK: the components inside their plans with the flows between them, the classes of a design with their members, ports and generalizations, or the states of a machine with their transitions. It needs no trace of the specifications, and it is drawn again with the views. A sequence stays in the design views. |
| **RaC: Show Requirement Trace** | In a SysML file, on a requirement, a verification case, what satisfies one or a message of a scenario: the requirement, what satisfies it, the operation of the design that realizes it, its verification cases with their scenarios, the code that names the operation it binds, such as `SAGA:OP-HANDLE`, and the tests that name a verification case, such as `SAGA:AC-RETRY-001`. The code and the tests are searched in the generated workspaces next to the system, such as `Orders.CSharp`. In code or a test, on such an ID: back to the element of the system. |
| **RaC: Rename System Element** | Renames the element under the cursor wherever the system names it. The proposal says how many places change and what changes in the designs. Nothing changes until you apply it; the server then checks that the text is still the one the proposal was made from, and the edit is applied to the editors as one operation, which one undo takes back. The files are not saved. A name that code cannot be made from is refused. |
| **RaC: Change Type of System Feature** | Types the attribute, item or part under the cursor by another definition, such as `String` or `ScalarValues::Integer`, as a proposal reviewed and applied as a rename is. A name that is not one of a definition is refused; one that the system does not resolve is listed among the errors the designs would have. |
| **RaC: Change Multiplicity of System Feature** | Gives the feature under the cursor another multiplicity: `0..1` is written `[0..1]`, after its type when it had none. A lower bound above the upper one is refused. |

### Test the extension

On this repository with net10.0, `./scripts/Test-RacServer.ps1` measured a 293 MiB working set on Windows and 324 MiB with `-Target rac` on Podman after three unsaved edits and their reversals. These figures cover the language server alone. Allow extra memory for VS Code, the C# extension, the build and the container engine. See [the measurements](../../PLAN-Bidirectional.md#13-status) for startup time and edit latency.

Run these scripts from the repository root in PowerShell 7. The first builds the server and writes both traces. The second installs the locked npm packages, builds and checks the extension, runs the Node tests and opens an isolated VS Code Insiders profile for each server mode. The runner looks for `Code - Insiders.exe` on Windows and `code-insiders` on other platforms. CI downloads the Linux x64 Insiders build.

```powershell
./scripts/Test-Solution.ps1 -Checks
./scripts/Test-Extension.ps1 -ServerMode host,container
```

Omit `-ServerMode` to run just the npm steps. To repeat only the editor test, use `./scripts/Test-Extension.ps1 -Step editor -ServerMode host` or select `container`. Supply `-CodePath` if VS Code Insiders is installed elsewhere. Each run uses the Release build of `rac.dll`. The test covers hover, navigation, unsaved edits, diagnostics, undo, version conflicts, rename, stale results and layout on Saga. Results and logs are under `.claude_tmp/vscode-*/`. **Test RaC Links** (F5) uses your editor profile and writes its result under `.claude_tmp/host-<pid>/`. Both use a separate layout file.

Run `./scripts/New-RacLinksPackage.ps1` to rebuild the offline VSIX in `tools/vscode-rac/vsix_builds`.
