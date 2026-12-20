# Modeling: UML and SysML v2 over the C# sources

**Proposal.** Show and edit the structure of a product as a class diagram in the [RaC diagram editor](tools/vscode-rac/README.md), exchange it with UML tools as XMI through uml4net, and exchange the requirements, their satisfaction and their verification as SysML v2 through SysML2.NET. The C# sources stay the only model. A diagram, an XMI file and a `.sysml` file are projections of them, as a PHP or a Rust project already is. A change made in a projection becomes a C# edit computed by Roslyn, so modeling works code first and model first with one mechanism.

Nothing in this plan is implemented yet. Written on 2026-12-20, on branch `language/php`. It builds on [PLAN-Bidirectional.md](PLAN-Bidirectional.md) (the live server and the diagram edits) and on [PLAN-Scaffolding.md](PLAN-Scaffolding.md) §2 (the neutral model and the transformers).

**How the facts were obtained.** The state of the repository comes from reading the code; nothing was built or run. The capabilities of uml4net and SysML2.NET come from their README, wiki and NuGet pages, read on 2026-12-20; none of their APIs was tried. The SysML v2 text in §4.2 is written from the language as I know it and no tool has parsed it. Steps 4 and 5 therefore start with a probe.

## 1. Where it stands

RaC already holds two models and a live editor. Neither model is drawn as UML or exchanged.

| What | Where | Limit for modeling |
| --- | --- | --- |
| **The structure of a product.** `ProductModel`: types in six shapes (enum, interface, record, class, module, annotation), their fields, properties, methods, type parameters and constraints, and typed references (list, map, optional, async, callback, tuple). | [ProductModel.cs](src/RaC.Scaffold/Model/ProductModel.cs). Read from compiled types by `CSharpTransformer.Read` ([CSharpTransformer.cs:37](src/RaC.Templates.CSharp/CSharpTransformer.cs#L37)), written back as C# by `Project`. `rac model` prints it. | It is read by reflection, after a build, through [ModelBuilder](src/RaC.Modeling/ModelBuilder.cs), which loads and runs the specification. The live server never sees it. |
| **The requirements.** `TraceGraph`: specifications, requirements, features, criteria, tests, operations, risks, toggles, artefacts, and the relations that 16 marker interfaces declare, whose names come from UML and SysML ([PLAN.md](PLAN.md) §2.6). | [TraceGraph.cs](src/RaC.Graph/TraceGraph.cs), read statically by [StaticReader](src/RaC.Frontend/StaticReader.cs). | A node has an ID, a kind and a name. The statement of a requirement is not in the graph. |
| **The live server.** `rac lsp` reads the sources with Roslyn, unsaved text included, and serves `rac/graph`, `rac/at` and `rac/edit`. | [LanguageServer.cs](src/RaC.Frontend/Server/LanguageServer.cs) | It serves the requirement graph only. |
| **The diagram.** Four views (`explore`, `spec`, `map`, `lanes`) over 16 kinds of boxes. | [server.ts:26](tools/vscode-rac/glsp/server.ts#L26), [diagram.js](tools/vscode-rac/diagram.js) | A whole product is one `product` box. Its types and members are not drawn. |
| **The edits.** Nine relations, `newConcept` for a requirement, a feature, a risk, an artefact and a precondition, `rename`, `removeConcept`. | [ConceptEdits.cs](src/RaC.Frontend/Edits/ConceptEdits.cs) | No edit creates a product type or a member. |
| **The projections.** One transformer per language writes `ProductModel` as C#, Rust, TypeScript, Python, PHP and PowerShell. The C# one also reads, and the round trip is tested. | [ITransformer.cs](src/RaC.Scaffold/ITransformer.cs), [CSharpTransformerTests.cs](tests/RaC.Scaffold.Tests/CSharpTransformerTests.cs) | No transformer writes a modeling notation. |

So model-driven development exists already, from C# to five other languages. What is missing is the view of the model as a model, and its exchange with modeling tools.

**The libraries.**

| Library | What it gives | What it does not |
| --- | --- | --- |
| uml4net (Starion Group, Apache-2.0, suite 9.4.1) | The UML 2.5.1 classes, a reader and a writer of XMI 2.5.1, Canonical XMI, stereotype applications read and written, a reader extension for Enterprise Architect exports. | Diagram Interchange is kept as raw XML, not as objects. Creating a model in code is not shown in its documentation. |
| SysML2.NET (Starion Group, Apache-2.0, 0.32.0) | The SysML v2 and KerML classes, generated from the OMG pilot implementation's metamodel; serializers for JSON, XMI, MessagePack and the textual notation; KPAR archives; a REST client. | Its textual notation package holds writers only, as far as its folder names show: no reader of `.sysml` text was found. Version 0.x, eleven releases between June and December 2026. |
| SysML2Tools (DEMA Consulting, MIT) | A .NET parser of `.sysml` text with name resolution and the standard library, a `lint` command and SVG views. | Young: three stars, a command line that still changes, its own object model. |

## 2. Principles

- **C# stays the only source.** This is the first principle of PLAN-Bidirectional §2, and it holds here. An XMI or a `.sysml` file is written from the sources, or read as a proposed change to them. It is never a second model to keep in step.
- **No third metamodel.** RaC keeps `ProductModel` for structure and `TraceGraph` for requirements. The classes of uml4net and SysML2.NET are used inside their transformer only. The server and the extension never see them.
- **Each notation carries what it expresses well.** UML carries the structure of software: classes, members, and generic types as templates. SysML v2 carries requirements, satisfaction, verification, and the structure at the grain of a system. SysML v2 has no type parameters, so it is not the notation for `Result<T, E>`.
- **Model first is the same edit path.** Drawing a class, or importing a model, gives Roslyn edits that the editor applies without saving and undoes like any refactoring. A new method fails until someone writes it, as the methods that `CSharpTransformer.Project` writes do.
- **Reading never runs code.** The live path reads symbols, as StaticReader does.
- **A concept that a notation lacks is kept, not dropped.** It travels in a RaC profile (UML) or a RaC library of metadata (SysML v2), so that reading back what RaC wrote gives the same model.

## 3. Decisions

1. **SysML v2**, not v1. Decided by the user on 2026-12-20.
2. **`.sysml` and `.uml` files are projections.** *To confirm.* The alternative is `.sysml` files as a source next to C#, which needs a rule for every conflict between the two. This plan does not take it.
3. **uml4net is used for XMI only.** The class diagram is drawn from `ProductModel` and needs no UML library.
4. **SysML2.NET holds the SysML v2 model and writes it** as text, JSON and KPAR. **Reading starts with JSON and KPAR**, which SysML2.NET reads and which other SysML v2 tools write. Reading `.sysml` text needs a parser that SysML2.NET does not seem to have; step 8 decides between SysML2Tools and no text import.
5. **The class diagram is a new view. SysML v2 notation is a switch** on the existing views, because it draws the same graph with other labels.
6. **File name of this plan.** *To confirm.* `PLAN.RAC.MODELING.md` follows `PLAN.RAC.RAC.md`.

## 4. Mappings

### 4.1 `ProductModel` to UML 2.5.1

| `ProductModel` | UML |
| --- | --- |
| Product | `Model`, with one `Package` per namespace |
| `Enum` and its cases | `Enumeration` and `EnumerationLiteral` |
| `Interface` | `Interface` |
| `Record` | `DataType`: two values with the same content are equal |
| `Class`, `IsAbstract`, sealed | `Class`, `isAbstract`, `isFinalSpecialization` |
| `Module` | `Class` whose operations are all static |
| `Annotation` | `Stereotype` if step 4's probe allows it, otherwise a `Class` |
| Type parameters and `Constraint.Bounds` | `TemplateSignature`, `ClassifierTemplateParameter` and its constraining classifiers |
| `Base`, `Implements` | `Generalization`, `InterfaceRealization` |
| Fields and properties, `PropertyAccess.Read` | `Property`, `isReadOnly` |
| `OptionalRef`, `ListRef`, `ArrayRef`, `SequenceRef` | Multiplicity `0..1` or `0..*`, with `isOrdered` |
| A property whose type is a type of the model | The same `Property`. The diagram draws it as an association; the XMI holds no `Association`, so that reading it back needs no choice |
| Method, parameters, `ParameterDirection`, `Returns` | `Operation`, `Parameter` with its direction, a `return` parameter |
| `IsStatic`, `Inheritance.Abstract`, `Visibility` | `isStatic`, `isAbstract`, `visibility` |
| `CSharpName`, `Simulates`, `Awaits`, `Operation` (the ID such as `SAGA:OP-HANDLE`), `IsExtension`, `MapRef`, `AsyncRef`, `CallbackRef`, `TupleRef` | Tagged values of a `RaC` profile |

### 4.2 RaC to SysML v2

| RaC | SysML v2 | Note |
| --- | --- | --- |
| Specification `SAGA` | `package SAGA` | |
| Requirement, its stable ID, its `Statement` | `requirement def <'REQ-006'> Name { doc /* statement */ }` | The short name is the stable ID, so an import finds the requirement again after a rename. |
| Kind of requirement (functional, latency…), `Intent`, `Classification`, `Sources` | Metadata of the `RaC` library | |
| `partOf` | A `requirement` usage owned by the parent | |
| `refines`, `derivedFrom` | `#refinement dependency`, `#derivation connection` of the standard library | To check against the library in step 5. |
| Risk, `addresses` | `concern def` marked `#risk`, `frame concern` in the requirement | *To confirm.* A SysML concern belongs to a stakeholder; a risk is close to it but not the same. |
| Feature, `satisfies`, `boundTo` | `part def` marked `#feature`, with `satisfy requirement` and `perform action` | *To confirm.* The feature is the logical element that meets the requirement. |
| Feature `requires` feature, `excludes` | `dependency` marked with RaC metadata | |
| Criterion (`AcceptanceId`), `verifies`, `belongsTo` | `verification def <'AC-RETRY-001'>` with the feature as `subject` and `verify` in its `objective` | |
| Toggle, `controlledBy`, `whenEnabled`, `whenDisabled` | The `attribute` that the toggle reads, and RaC metadata on the feature and the criterion | SysML v2 variation points are a later option. |
| Operation and its parameters | `action def` with `in` and `out` parameters | |
| Product class, record, enum | `part def`, `attribute def`, `enum def` | *To confirm* for records: Saga's messages would read better as `item def`. |
| Product interface | An abstract definition of the kind of the types that implement it | |
| Type parameters, async, constraints | RaC metadata only | UML keeps them (§4.1). |
| Test, evidence | Not exported | See §9. |

The shape expected for one feature of Saga, from [Saga.Specification.cs:62](examples/Saga/Saga.Rac/Saga.Specification.cs#L62) and [Saga.Requirements.cs:85](examples/Saga/Saga.Rac/Saga.Requirements.cs#L85). Step 5 replaces it with text that a parser accepted.

```sysml
package SAGA {
    private import RaC::*;

    part def OrderSaga {
        perform action handle : Handle;
    }
    action def <'OP-HANDLE'> Handle { in message : IEvent; out reply : IMessage[0..1]; }

    requirement def <'REQ-006'> RetryRejectedPaymentOnce {
        doc /* Where payment retry is enabled, the system shall retry once before treating rejection as final. */
    }

    #feature part def <'FEAT-PAYMENT-RETRY'> PaymentRetry {
        perform action handle : Handle;
        satisfy requirement : RetryRejectedPaymentOnce;
    }

    verification def <'AC-RETRY-001'> RetryOnlyOnce {
        subject feature : PaymentRetry;
        objective { verify requirement : RetryRejectedPaymentOnce; }
    }
}
```

## 5. Steps

Parts B and D depend only on part A, not on each other. Part C needs step 1, and its import needs step 3. The order below shows something in the editor first and adds the two libraries afterwards. If SysML v2 matters most, steps 5 and 6 can come right after step 0.

### Part A. The base

**Step 0. Verify what this plan stands on.** [HANDOFF-Bidirectional.md](HANDOFF-Bidirectional.md) lists as never run: the server test of the real binary ([Test-RacServer.ps1](scripts/Test-RacServer.ps1)) on the host and in the container, and the extension's tests after the traces were regenerated. I did not check whether they ran since. Run them, record the timings in PLAN-Bidirectional §13, and commit the work in progress on this branch before adding a new front.

Exit tests: `./scripts/Test-RacServer.ps1` passes on the host and with `-Target rac`; `./scripts/Test-Extension.ps1` passes.

### Part B. The class diagram, code first, then model first

**Step 1. Read `ProductModel` from symbols.**

- Add `ProductReader` to RaC.Frontend. It reads a Roslyn compilation and gives the same `ProductModel` as `CSharpTransformer.Read`, with the site of every type and member. RaC.Frontend references RaC.Scaffold for the model; RaC.Scaffold references only RaC.Scaffold.Files, so RaC.Sdk still does not load.
- Read what the specification adds: the operation of each bound method, which StaticReader already finds, and `Specification.Names`. Result declares its names as `Names => ResultNames.All` ([Result.Specification.cs:14](examples/Result/Result.Rac/Result.Specification.cs#L14)), so the reader follows that member to its initializer. Anything it cannot follow gets RAC307.
- What the model cannot express, such as a struct or a `ref` parameter, becomes a new diagnostic, **RAC308**, at the declaration, with the text that `CSharpTransformer.Read` lists today. The live reader does not throw: it leaves that member out.
- Give each type and member a stable ID: `SAGA:TYPE:OrderSaga` and `SAGA:TYPE:OrderSaga.Handle`, with the neutral name.
- Later in this step, once parity holds: a symbol reader also reads a compiled assembly, through a metadata reference. `ModelBuilder.Product` can then call it and the reflection reader can go, as SourceIndex did, so that two readers never have to agree.

Exit tests:

- `Describe()` of the symbol reader equals the text files of [tests/RaC.Scaffold.Tests/Models](tests/RaC.Scaffold.Tests/Models) for Result, Builder and Saga, and the `library` fixture.
- A struct in a fixture gives RAC308 at its declaration, and the other types are still read.
- No `.Rac` or product assembly is loaded, checked as RaC.Frontend.Tests does today.

**Step 2. Serve the model and draw it.**

- `rac/graph` and `rac/graphChanged` gain `products`: each `ProductModel` as JSON, with the sites and the same version number as the graph. `rac/at` answers with a type or member ID inside a product source.
- A fifth view, `classes <spec>`, and the command **RaC: Show Class Diagram**. A box per type: its shape as a keyword (`«record»`), then its fields and properties, then its methods. Edges: generalization, realization, and an association for a field or property whose type is a type of the model, with its multiplicity. Types of another product are drawn once, at the border, with the name of their product.
- A method that an operation binds shows the operation's ID. Double-click opens the `explore` view of that operation, and the `product` box of the other views opens the class diagram. This is the link between the two models.
- `explore` of a type draws the type and its neighbours only. Result and Builder are whole libraries, so the full view of a product needs this.
- Positions go in `.rac-layout.local.yaml` under `classes <spec>`, keyed by the IDs of step 1.

Exit tests:

- In [host-test.js](tools/vscode-rac/host-test.js): typing a property in `OrderSaga.cs` without saving adds its row in under a second after warm-up.
- In `diagram.test.js`: Saga's class view has 14 type boxes, `OrderSaga.Handle` carries `SAGA:OP-HANDLE`, and `IEvent` has six realizations.
- The four existing views draw the same boxes as before for the three examples.

**Step 3. Edit the structure from the diagram.**

| Operation | Effect |
| --- | --- |
| `newType(product, shape, name)` | A new file `<name>.cs` in the product, in the namespace of its siblings |
| `addMember(type, kind, signature)` | A field of a record, a property or a method. A method's body throws `NotImplementedException` |
| `removeMember(id)` | Refused while the specification binds the member or a recorded source uses it |
| `setBase`, `addImplements`, `removeImplements` | From drawing or deleting a generalization or a realization |
| `rename` | Exists already for types and bound methods; extended to every member |

- The text of a declaration comes from the code that `CSharpTransformer.Project` uses, made callable for one type and one member, so that a drawn class and a projected class are written the same way.
- The rules (a record does not extend a class, an interface has no field) are a table in RaC.Frontend, sent with the model, as `EditRules` is.
- Every operation returns its inverse, and is refused on an outdated version, as in PLAN-Bidirectional §5.

Exit tests: for each operation, on fixtures with LF and CRLF, a file-scoped namespace, a partial class and a primary constructor: the edit compiles, the model read after it holds the change, and the inverse restores the bytes. In host-test.js: a class drawn in the diagram leaves a dirty new document, and Ctrl+Z removes it.

### Part C. UML exchange

**Step 4. XMI through uml4net.**

- **Probe first.** Build `Saga`'s model in memory with uml4net, write it, and read it back. Its documentation shows reading, changing and writing, not creating. Also try a profile with tagged values. Record what works before the rest of the step.
- New project `src/RaC.Interchange.Uml`, with `UmlTransformer`: `Project(ProductModel)` gives one `<Product>.uml` file in Canonical XMI, so that two exports of the same model are the same bytes; `Read(stream)` gives a `ProductModel` and the list of what it could not carry. The mapping is §4.1.
- `rac export uml <spec>` writes the file under `.rac/models/`.
- `rac import uml <file>`:
  - for a product that does not exist, it writes the C# of `CSharpTransformer.Project` through [FileWriter](src/RaC.Scaffold.Files/FileWriter.cs), with the preview and the safe reruns of PLAN-Scaffolding §5;
  - for a product that exists, it compares the two models and gives the operations of step 3, shown as a diff before anything is applied.
- The extension gets **RaC: Export UML Model** and **RaC: Import UML Model…**, which call the same code through `rac lsp`.
- uml4net is added to [Directory.Packages.props](Directory.Packages.props) and to [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Exit tests:

- For Result, Builder, Saga and `library`: `Read(Project(model)).Describe()` equals `model.Describe()`.
- The XMI of the three examples is kept as golden files, compared byte for byte.
- An XMI file written by another tool, kept as a fixture, is read; a type it holds that the model cannot carry is listed, not dropped silently.
- Importing Saga's own export into the Saga product gives no operation.

### Part D. SysML v2

**Step 5. Write SysML v2.**

- **Probe first.** Build the elements of §4.2's sample with SysML2.NET and write them as text. Check `satisfy`, `verify`, `frame concern`, the short names and the user-defined keywords. Replace the sample of §4.2 with what was written, and correct the mapping table.
- Read the texts that the export needs: `Statement`, `Title`, `How`. The static reader takes them when the getter is a string literal, and reports the others once, as PLAN-Bidirectional §8 foresaw for attributes.
- `meta/sysml/RaC.sysml`: the library that declares RaC's metadata (`feature`, `risk`, `toggle`, the kinds of requirements, the C# details of §4.2).
- New project `src/RaC.Interchange.Sysml`. It builds SysML2.NET elements from the graph, the texts and the product models, and writes `.sysml` text, JSON or a KPAR archive: `rac export sysml <spec> [--format text|json|kpar]`.
- SysML2.NET is pinned to one version and used in this project only.

Exit tests: golden `.sysml` files for Result, Builder and Saga; every requirement, feature, criterion and risk of the graph is in the export with its stable ID as short name; a requirement whose statement is computed is exported without `doc` and reported.

**Step 6. Check the export with a tool RaC did not write.** A file that only RaC reads proves nothing. Parse and resolve the three exports, with the RaC library, in a container: SysML2Tools `lint --strict-unresolved` is a .NET tool and fits the `rac` image; the OMG pilot implementation is the reference but needs Java. `scripts/Test-SysmlExport.ps1` and its module run it, and [containers.yml](.github/workflows/containers.yml) calls it.

Exit test: no error and no unresolved name for the three examples.

**Step 7. SysML v2 in the editor.**

- A setting `rac.notation`: `rac` or `sysml`. With `sysml`, the existing views label the boxes `«requirement def»`, `«part def»`, `«verification def»` and the edges `«satisfy»`, `«verify»`. The graph and the edits are the same.
- **RaC: Show SysML v2 Text** opens a read-only document, `rac-sysml:/SAGA.sysml`, that the server writes from the live sources. It follows each change within a second, like the diagram. With it, C#, the diagram and the SysML text are three views of the same declarations, and no file has to be kept in step.

Exit tests: adding `ISatisfies<…>` in C# without saving adds the `satisfy` line in the open SysML document; the document equals `rac export sysml` once the file is saved.

**Step 8. Read SysML v2, model first.**

- Read a KPAR archive or a JSON file with SysML2.NET. Find each element again by its short name. Compare with the live graph and give edit operations: `newConcept`, `addRelation`, `removeRelation`, `rename`, and a new `setText` for a statement that is a string literal.
- `newConcept` gains the kinds it lacks: criterion and toggle.
- Show the operations as a diff, apply them as one edit, undo them as one.
- An element without a RaC keyword is listed with its qualified name and left out. RaC does not guess that a `part def` is a feature.
- **Decide on text.** Try SysML2Tools' parser on the three exports and on one file from the OMG examples. If it reads them, `rac import sysml` also takes `.sysml` text and the document of step 7 can become editable. If not, text import waits for a reader in SysML2.NET.

Exit tests: importing Saga's own export gives no operation; a KPAR with one more requirement and one more `satisfy` gives exactly `newConcept` and `addRelation`, and the workspace builds after them; a renamed requirement with the same short name gives `rename`, not a deletion and a creation.

### Part E. Close

**Step 9. Requirements, documentation, CI.**

- Create `src/RaC.Rac` as step 1 of [PLAN.RAC.RAC.md](PLAN.RAC.RAC.md) describes, and write the requirements of this plan's features in it as each step is built, with the exit tests above as their criteria.
- Both READMEs, THIRD-PARTY-NOTICES, and a status section in this file, as PLAN-Bidirectional §13.
- `Test-Solution.ps1` runs the new test projects; `Test-Extension.ps1` runs the new host tests.

## 6. Files

| New | Changed |
| --- | --- |
| `src/RaC.Frontend/ProductReader.cs`, `src/RaC.Frontend/Edits/StructureEdits.cs` | `RaC.Frontend.csproj` (reference to RaC.Scaffold), `LanguageServer.cs`, `StaticReader.cs` (texts) |
| `src/RaC.Interchange.Uml/`, `src/RaC.Interchange.Sysml/`, `meta/sysml/RaC.sysml` | `RaC.slnx`, `Directory.Packages.props`, `THIRD-PARTY-NOTICES.md` |
| `tests/RaC.Interchange.Tests/` with the golden files | `src/RaC.Cli` (`export`, `import`), `CSharpTransformer.cs` (writer callable per member) |
| `scripts/Test-SysmlExport.ps1`, `scripts/lib/Test-SysmlExport.psm1` | `tools/vscode-rac`: `diagram.js`, `glsp/server.ts`, `glsp/workspace.ts`, `package.json`, the tests |

## 7. Verification

```powershell
./scripts/Test-Solution.ps1 -Checks                # parity of step 1, round trips of steps 4, 5 and 8
./scripts/Test-Extension.ps1                       # the class view, its edits, the SysML document
./scripts/Test-RacServer.ps1                       # the server still answers, with products in the graph
./scripts/Test-SysmlExport.ps1                     # step 6, in the container
rac export uml SAGA ; rac import uml .rac/models/Saga.uml --diff      # no difference
rac export sysml SAGA --format kpar ; rac import sysml .rac/models/SAGA.kpar --diff   # no difference
```

## 8. Risks and open points

- **SysML2.NET moves fast.** It is at 0.x with a release every two or three weeks. It is pinned, used in one project, and the golden files show what an update changes.
- **Its licence needs a look.** The libraries are Apache-2.0, but its README says that files holding metamodel information are under LGPL v3. Check which files the NuGet packages carry before `rac` ships them.
- **No SysML v2 text reader is certain.** Until step 8 decides, import goes through KPAR and JSON, which a person does not write by hand. Model first from SysML then needs another tool to produce the file.
- **SysML v2 loses the generic types.** They travel as metadata, which another tool will show as annotations at best. UML is the exchange format for the software structure.
- **Two readers of `ProductModel`** exist from step 1 until the reflection reader is removed. The parity test is what keeps them equal in between.
- **Large products.** The class view of Result or Builder holds a whole library. The neighbour view of step 2 is the answer; the full view may need filtering by namespace.
- **The mapping of features and risks is a choice**, not a fact of SysML. Another team could map a feature to a use case. The RaC library keeps the import exact whatever the choice, and the choice can change later without touching the sources.

**To confirm.**

- Decision 2: `.sysml` and `.uml` files are projections, and C# stays the only source.
- §4.2: a feature is a `part def`, a risk a `concern def`, a record an `attribute def`.
- The order: the class diagram first, then XMI, then SysML v2; or SysML v2 export (steps 5 and 6) right after step 0.
- The name of this file.

## 9. Later

- **Evidence as verdicts.** A verification case of SysML v2 returns a verdict. A passed criterion could be exported as one, with the basis of its evidence.
- **Behaviour.** A `Process` criterion is a sequence of messages, and `OrderSaga` is a state machine. Neither is read as a model today, so no state or sequence view is planned.
- **The SysML v2 API.** SysML2.NET has a REST client; `rac publish` could send a model to a SysML v2 repository.
- **UML diagrams in XMI.** uml4net keeps Diagram Interchange as raw XML, so the positions of the class view are not exported.
- **`rac mcp`.** The edits of step 3 and the imports are operations that an agent can call, as PLAN-Bidirectional §8 says for the others.
