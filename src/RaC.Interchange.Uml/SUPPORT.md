# The UML that RaC writes and reads

RaC.Interchange.Uml holds a subset of UML 2.5.1 and writes it as XMI 2.5.1, with the namespaces `http://www.omg.org/spec/XMI/20131001` and `http://www.omg.org/spec/UML/20161101`. It is the subset that `rac design derive` produces. It is no UML tool: a file with content that it cannot keep, such as a stereotype application or the extension of a tool, is refused whole, so that writing it again cannot lose it.

The writer is version 1.0.0 (`Xmi.Version`). A baseline records the version that accepted it.

## A resource

One file holds one root, a `uml:Package` for a shared package or a `uml:Model` for a plan. The file is UTF-8 with LF line ends and two spaces of indentation. The same model always gives the same bytes.

An `xmi:id` starts with a letter or `_` and holds letters, digits, `.`, `-` and `_`. RaC derives it from the unit, the role and the persistent IDs of the SysML elements, such as `contracts.type.item-request-payment` or `orders.port.part-orders.order-coordinator-payment`. A rename in SysML changes a `name` and no ID.

A pointer inside the resource is an `xmi:idref`. A pointer to another resource is an `href` with the file and the ID, such as `Contracts.uml#contracts.type.item-request-payment`, so a set of files can move together to any folder. A primitive type points to the library that the specification publishes, `http://www.omg.org/spec/UML/20161101/PrimitiveTypes.xmi#String`.

## The elements

| Metaclass | Use |
| --- | --- |
| `Package`, `Model`, `PackageImport` | A shared package, the design of a plan, and the packages that a plan imports. |
| `DataType`, `Property`, `Generalization` | A value and its attributes. An attribute has bounds when they are not exactly one. |
| `Enumeration`, `EnumerationLiteral` | An enumeration and its values. |
| `Interface`, `Operation`, `Parameter` | A contract of a port: what it handles, or what it sends. A parameter has a direction: `in`, `out`, `inout` or `return`. |
| `Component`, `Port` | The software of a part usage and its ports. A port is typed by the interface that it provides, and is conjugated when that interface is what it requires. |
| `Usage` | The interface that a provided interface needs: what the port requires. |
| `InformationFlow`, `Actor` | A flow of the system between two ports, with what it conveys. The other end is a component of the context package: the peer plan, or an actor for what is outside the software. |
| `Comment` | The `doc` of the SysML element. |
| `LiteralInteger`, `LiteralUnlimitedNatural` | The bounds of a property or a parameter. |

The values that are kept are `name`, `visibility`, `direction`, `aggregation`, `isConjugated`, `isAbstract`, `isReadOnly`, `isDerived`, `isOrdered`, `isUnique`, `body` and `value`.

## What is not in the files

| Not written | Where it is |
| --- | --- |
| Requirements, satisfactions and verification cases | They stay in SysML. `trace.json` and `trace.md` name each requirement, what realizes it and what verifies it. |
| The operation that RaC binds, such as `SAGA:OP-HANDLE` | In the correspondence of the operation, in the trace and in the baseline. No profile or stereotype is written. |
| Diagrams and layout | `views/*.mmd` are Mermaid texts made from the model. There is no UML DI. |
| Behavior: state machines, interactions, activities | Not derived yet. |
| What a plan adds to its design | In its refinement file, below. Operations only. |
| Profiles and stereotype applications, extensions of a tool | Refused: they are elements of another namespace, which RaC could not write back. |
| Associations, templates and the other metaclasses of UML | Never derived. The reader keeps such an element as it is, and nothing maps it. |

## What a plan adds: the refinement file

A plan may have more than the system asks of it. It says so in `models/design/<Plan>.design.uml`, such as `Orders.design.uml`: a `uml:Package` of its own, which is an input like the SysML files and is committed with them.

| Element | Use |
| --- | --- |
| `Class` | Holds the operations that the plan adds to one component. It takes the name of the component. |
| `Abstraction` | Points from that class (`client`) to the derived component (`supplier`), by its ID in the derived resource: `Orders.uml#orders.component.part-orders`. |
| `Operation`, `Parameter` | An added operation. A parameter is typed by a primitive of UML, by a type of the plan's resource or by a type of a package that the plan imports. |

The effective design, which is what `.rac/models/Orders.uml` holds and what code is generated from, is the derived design with those operations in the component. A refinement adds and never changes: an operation with the name of one that the system gives is the error `refinement-conflict`. A refinement of a component that the system no longer gives is `orphaned-refinement`, as is a file whose name is not that of a plan. Other members of the file stay in it and are reported as ignored.

## Taking a change back

`rac design inspect --from uml` compares UML files with the designs, field by field, and `rac design inspect --from csharp` reaches the same rules through the element behind each declaration of code. Three rules write. Each is advertised for what its test covers, in [InspectionTests](../../tests/RaC.Modeling.Tests/InspectionTests.cs), and for nothing else:

| Rule | From | To | Tested with |
| --- | --- | --- | --- |
| `type-to-type@1.1.0` | The `type` of a property that `attribute-to-property` derived, when it now points to a primitive that RaC maps or to a type that the system declares. | The type name of the SysML attribute. Only that name changes in the file. | A field of a C# record of a shared package: `int` to `string`. A type of the system instead of a primitive takes the same path and has no test yet. |
| `name-to-name@1.1.0` | The `name` of a property that `attribute-to-property` derived. | The name of the SysML attribute where it is declared and wherever the system refers to it. | A property renamed in an exported UML file. The names of data types, enumerations and operations of actions take the same path and have no test yet. |
| `operation-to-refinement@1.1.0` | An operation added to a component, whose parameters are `in` or `return`, typed and exactly one. | The refinement file of the plan. From a UML file, the operation keeps its IDs. | A public method added to a C# component class, and an operation added in an exported UML file. |

After each of them, the test derives again and inspects again: the change is in the designs, and the second inspection is empty. A change that the derived designs would not show is refused before anything is written (`proposal-lost`), as is one that makes the system invalid (`proposal-invalid`).

Every other difference is a finding and writes nothing: an added or removed element, bounds, visibility, a direction, an element that a convention of RaC names, such as an interface of a port, and an element that several SysML elements give. A refinement file that RaC would not write back byte for byte, because its author keeps a comment in it, is not rewritten: the finding shows the operation to add.

A UML file has no record of what it agreed with. It is compared with the accepted baseline, so a file that was exported before a later change of the system reads as asking to undo that change. The preview shows it, and the review must catch it.

## Reading

`Xmi.Read` reads back what `Xmi.Write` wrote. It refuses a file with its name and the line of what it cannot read: an element or an attribute of another namespace than UML and XMI, a missing `xmi:id`, a child that has neither an `xmi:type`, an `xmi:idref` nor an `href`.

`UmlFacts.Problems` checks a set of resources that must stand alone: an ID that cannot be written, a pointer to nothing, a pointer out of the set, and two members that one name cannot tell apart.

## How it is checked

[IndependentUmlReaderTests](../../tests/RaC.Modeling.Tests/IndependentUmlReaderTests.cs) reads the three files of the Saga fixture with uml4net.xmi 9.4.1, a reader that shares no code with RaC, in its strict mode and from a folder other than the one they were written in. It compares every element with RaC's model: metaclass, owner, name, pointers, bounds, parameter directions and comment bodies, and the provided and required interfaces that uml4net computes for each port. The same test runs after a rename in the system. A third test reads a refinement file next to the designs: uml4net resolves its abstraction to the component of the other file, and the types of its operation.

Only that reader has been run. The files have not been opened in an editor such as Papyrus or Enterprise Architect, and no file written by another tool has been read: RaC writes UML and reads its own.
