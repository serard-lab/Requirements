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
| `StateMachine`, `Region`, `State`, `Pseudostate`, `Transition` | The state that a part usage exhibits, as the `ownedBehavior` of its component. The machine has the `in` parameters of the state definition, one region, an initial pseudostate that leaves at once for the state that `entry; then` names, a state for each state usage and a transition for each `transition`. |
| `Activity` (`entry`, `doActivity`, `exit`), `CallBehaviorAction` | What a state performs when it is entered, while it is in and when it is left: an activity owned by the state, that calls the activity of the action definition that types the action, if one does. Rule `action-to-behavior`. |
| `Activity`, `InitialNode`, `OpaqueAction`, `ActivityFinalNode`, `ControlFlow` | An action definition that a state performs, once in the model: an opaque action for each of its actions, and a control flow for each succession between them, from an initial node to the actions that no succession reaches, and from the actions that no succession leaves to a final node. Actions without any succession give no flow and an `unordered-actions` warning: the text does not say their order. Rule `action-to-activity`. |
| `Trigger`, `CallEvent` | What a transition accepts: the call of the operation through which the component receives that message definition. One event for each operation, in the model, shared by the transitions that it triggers. The trigger takes the name of the accepted parameter. |
| `Constraint`, `OpaqueExpression` | The guard of a transition, owned by it as UML 2.5.1 says, with the SysML text as its `body` and `SysML` as its `language`. RaC evaluates no guard. |
| `Interaction`, `Lifeline`, `Message`, `MessageOccurrenceSpecification` | A verification case with messages, in each plan that realizes a requirement that it verifies: a lifeline for each part that sends or receives, and the messages in the order of the successions, else of the text. A message is an `asynchCall` whose `signature` is the operation of the plan that receives it, else the one that sends it. |

The values that are kept are `name`, `visibility`, `direction`, `aggregation`, `isConjugated`, `isAbstract`, `isReadOnly`, `isDerived`, `isOrdered`, `isUnique`, `messageSort`, `body`, `language` and `value`.

A behavior that the designs cannot hold blocks its plan: a transition that accepts what no port of the part receives (`unreceived-trigger`), a transition between states that its definition does not declare (`unsupported-transition`), two entries (`multiple-entries`), successions that go round in a circle (`unordered-scenario`), and a message that does not go from a part to a part (`unsupported-lifeline`).

## What is not in the files

| Not written | Where it is |
| --- | --- |
| Requirements, satisfactions and verification cases | They stay in SysML. `trace.json` and `trace.md` name each requirement, what realizes it and what verifies it. |
| The operation that RaC binds, such as `SAGA:OP-HANDLE` | In the correspondence of the operation, in the trace and in the baseline. No profile or stereotype is written. |
| Diagrams and layout | `views/*.mmd` are Mermaid texts made from the model. There is no UML DI. |
| Activities, and the actions inside a state (`entry`, `do` and `exit` actions) | Not derived. The reader skips such a declaration and says so. |
| The verdict of a scenario | Only a run against a build gives one. The pending test of the verification case fails with its ID until someone writes it. |
| What a plan adds to its design | In its refinement file, below: operations of its components, and values and enumerations of its own. |
| Profiles and stereotype applications, extensions of a tool | Refused: they are elements of another namespace, which RaC could not write back. |
| Associations, templates and the other metaclasses of UML | Never derived. The reader keeps such an element as it is, and nothing maps it. |

## What a plan adds: the refinement file

A plan may have more than the system asks of it. It says so in `models/design/<Plan>.design.uml`, such as `Orders.design.uml`: a `uml:Package` of its own, which is an input like the SysML files and is committed with them.

| Element | Use |
| --- | --- |
| `Class` | Holds the operations that the plan adds to one component. It takes the name of the component. |
| `Abstraction` | Points from that class (`client`) to the derived component (`supplier`), by its ID in the derived resource: `Orders.uml#orders.component.part-orders`. |
| `Operation`, `Parameter` | An added operation. A parameter is typed by a primitive of UML, by a type of the plan's resource, by a type of a package that the plan imports, or by a type of the file. |
| `DataType`, `Enumeration` | A value or an enumeration of the plan, which the system does not have (`refinement-type`). Its attributes are typed as parameters are, with bounds. RaC gives it the ID `<plan>.design.<type>`, and its members `<type>.<member>`, in words joined by `-`. |

The effective design, which is what `.rac/models/Orders.uml` holds and what code is generated from, is the derived design with those operations in the component and those types beside the system's. A refinement adds and never changes: an operation or a type with the name of one that the system gives is the error `refinement-conflict`, as is an element with the ID of one of the design. A type that points to an element of the file other than a type is the error `refinement`. A refinement of a component that the system no longer gives is `orphaned-refinement`, as is a file whose name is not that of a plan. Other members of the file stay in it and are reported as ignored. [InspectionTests](../../tests/RaC.Modeling.Tests/InspectionTests.cs) covers each case, and that generation writes the C# of the types of a plan.

## Taking a change back

`rac design inspect --from uml` compares UML files with the designs, field by field, and `rac design inspect --from csharp` reaches the same rules through the element behind each declaration of code. Six rules write. Each is advertised for what its test covers, in [InspectionTests](../../tests/RaC.Modeling.Tests/InspectionTests.cs), and for nothing else:

| Rule | From | To | Tested with |
| --- | --- | --- | --- |
| `type-to-type@1.4.0` | The `type` of a property that `attribute-to-property` derived, when it now points to a primitive that RaC maps or to a type that the system declares. | The type name of the SysML attribute. Only that name changes in the file. | A field of a C# record of a shared package: `int` to `string`. A type of the system instead of a primitive takes the same path and has no test yet. |
| `name-to-name@1.4.0` | The `name` of a property that `attribute-to-property` derived. | The name of the SysML attribute where it is declared and wherever the system refers to it. | A property renamed in an exported UML file, and a field renamed in the code of each language with `--decide`, also together with a new type, which gives a `type-to-type` proposal beside it. The names of data types, enumerations and operations of actions take the same path and have no test yet. |
| `multiplicity-to-multiplicity@1.4.0` | The bounds of a property that `attribute-to-property` derived, when the code gives the same type as an optional value (0..1), a list (0..*) or one value (1..1). | The multiplicity of the SysML attribute, in place of the one it has, or after its type: `[0..1]`, `[*]` or `[1]`. | A field of a C# record of a shared package: `int` to `int?`, then to `IReadOnlyList<int>`. The same in PHP (`?int`, then `array` with `@param list<int>`), PowerShell (in the C# of a module), Python (`int | None`, then `tuple[int, ...]`), Rust (`Option<i32>`, then `Vec<i32>`) and TypeScript (`number | undefined`, then `readonly number[]`). |
| `field-to-attribute@1.4.0` | A field of a value of a shared package that the design does not have, typed by a primitive that RaC maps or by a type that the system declares, optional or a list of one. | A new attribute of the item that gives the value, on a line before its `}`, indented as its members, with the ID `<item>-<attribute>` in words joined by `-`, such as `request-payment-currency`. An ID that is taken already is a finding. | A `string? Currency` added to a C# record of a shared package, and the optional text field of the same name in PHP, PowerShell, Python, Rust and TypeScript. |
| `operation-to-refinement@1.4.0` | An operation added to a component, whose parameters are `in` or `return`, typed and exactly one. | The refinement file of the plan. From a UML file, the operation keeps its IDs. | A public method added to a C# component class, and an operation added in an exported UML file. A method that takes a new type of the plan. |
| `type-to-refinement@1.4.0` | A public record with fields only, or an enumeration, that the code of a plan has and its design does not, whose fields are typed by a primitive that RaC maps, a type of the designs or another new type of the plan, optional or a list of one. A type of the plan that the code changed. | A `DataType` or an `Enumeration` of the refinement file of the plan, typed inside the file when it points to a type of the plan. A changed type is written whole: what it had keeps its ID. | A C# record and enumeration that point to each other and to a value of Contracts, then a field added to the record. A copy of `RequestPayment` in the plan in PHP, PowerShell (in the C# of a module), Python, Rust and TypeScript, where a `number` of a new type reads as a `Real`: only a design says that it is an `Integer`. |

After each of them, the test derives again and inspects again: the change is in the designs, and the second inspection is empty. A change that the derived designs would not show is refused before anything is written (`proposal-lost`), as is one that makes the system invalid (`proposal-invalid`). A change of a message's field that the payloads of the message contradict is a warning (`payload`) that names each of them: they belong to the system, and `rac design generate` refuses the package until they agree.

Every other difference is a finding and writes nothing: an added or removed element other than a field of a value, bounds that a UML file changes, visibility, a direction, a new type in the code of a shared package, which the system owns, a new class or interface, a record with members besides its fields, an element that a convention of RaC names, such as an interface of a port, and an element that several SysML elements give. A refinement file that RaC would not write back byte for byte, because its author keeps a comment in it, is not rewritten: the finding shows what to add.

`rac design derive --out <dir>` writes `.rac-uml.json` beside the files: the `name` and the `type` of every element, as the files hold them then. It is the third side for UML, as `.rac-design.json` is for code. A file exported before a later change of the system reads as out of sync, not as asking to undo the change, and an applied inspection moves the record of the elements that agree after it. A folder without the record, written before RaC kept one or by a tool that dropped it, is compared with the accepted baseline alone, and a later change of the system then reads as a proposal to undo it. [InspectionTests](../../tests/RaC.Modeling.Tests/InspectionTests.cs) covers both, and a rename followed by a later change of the system.

## Reading

`Xmi.Read` reads back what `Xmi.Write` wrote. It refuses a file with its name and the line of what it cannot read: an element or an attribute of another namespace than UML and XMI, a missing `xmi:id`, a child that has neither an `xmi:type`, an `xmi:idref` nor an `href`.

`UmlFacts.Problems` checks a set of resources that must stand alone: an ID that cannot be written, a pointer to nothing, a pointer out of the set, and two members that one name cannot tell apart.

## How it is checked

[IndependentUmlReaderTests](../../tests/RaC.Modeling.Tests/IndependentUmlReaderTests.cs) reads the three files of the Saga fixture with uml4net.xmi 9.4.1, a reader that shares no code with RaC, in its strict mode and from a folder other than the one they were written in. It compares every element with RaC's model: metaclass, owner, name, pointers, bounds, parameter directions and comment bodies, and the provided and required interfaces that uml4net computes for each port. The same test runs after a rename in the system. A third test reads a refinement file next to the designs: uml4net resolves its abstraction to the component of the other file, and the types of its operation. A fourth reads the state machine of the coordinator and a scenario: the states, the initial pseudostate, the operation that triggers a transition, its guard, and the lifelines, order and operations of the messages. uml4net 5.1.0 reads a guard but leaves it out of the owned elements of its transition, which UML 2.5.1 derives; the test walks it on its own.

Only that reader has been run. The files have not been opened in an editor such as Papyrus or Enterprise Architect, and no file written by another tool has been read: RaC writes UML and reads its own.
