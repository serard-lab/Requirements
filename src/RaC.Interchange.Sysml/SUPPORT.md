# The SysML v2 text that RaC reads

RaC.Interchange.Sysml reads a subset of the SysML v2 textual notation, the one that `rac design` maps. Reading a file is no claim of conformance: a declaration outside the subset stays in the source, is reported as information (`sysml-unsupported`) and nothing is derived from it.

The reader is version 1.3.0 (`SysmlReader.Version`). A baseline records the version that accepted it. Version 1.1.0 reads a metadata value that names an element, and checks `Rac::Requirement`. Version 1.2.0 reads states, transitions, messages and successions, which 1.1.0 skipped. Version 1.3.0 reads the entry, do and exit actions of a state and the successions between the actions of an action, which 1.2.0 skipped or refused.

## What is read

| In the text | What the reader keeps |
| --- | --- |
| `package`, `library package`, `standard library package` | A namespace. A member may say `public`, `private` or `protected`. |
| `import A::B;`, `import A::*;`, `import A::**;`, with `private` or `public` | The imported name, its members, or its members at every depth. A filter between `[` and `]` is skipped. |
| `alias Name for A::B;` | Another name for one element. |
| `part def`, `item def`, `attribute def`, `port def`, `action def`, `enum def`, `requirement def`, `verification def`, `metadata def` | A definition, with `abstract`, a short name between `<` and `>`, and `:>` or `specializes`. |
| `part`, `item`, `attribute`, `port`, `action`, `requirement`, `verification`, `enum`, `ref`, `subject`, `objective` | A usage, with its type after `:` or `defined by`, `~` for a conjugated port type, `:>` or `subsets`, `:>>` or `redefines`, a direction (`in`, `out`, `inout`), `readonly`, `derived` and a value after `=`, `:=` or `default`. |
| `in rejection : PaymentRejected;` | A parameter: a reference without the keyword. |
| `[1]`, `[0..1]`, `[2..*]`, `[*]`, with `ordered` and `nonunique` | The bounds as numbers. A bound that is an expression is an error. |
| `doc /* ... */` | The text, without the `*` that begins its lines. |
| `@Definition { name = value; }`, `metadata Definition;` | A metadata usage in the body of the element that it annotates. A value is a string, a number, `true`, `false` or a name, such as `Priority::Could`, which is resolved like any other name. Any other expression is kept as text. |
| `flow name of Payload from a.b to c.d;` and `flow a.b to c.d;` | A flow, its payload and both ends as feature chains. |
| `allocate a.b to c.d;` | An allocation between two feature chains. |
| `satisfy requirement by part;`, `assert satisfy ...` | The requirement and what satisfies it. |
| `verify requirement;` in a verification | The requirement that the case verifies. |
| `state def`, `state`, `exhibit state` | A state definition, its states, and the state usage of a part that exhibits one. |
| `entry; then charging;` | The state that a state definition starts in. |
| `transition retryOnce first charging accept rejection : PaymentRejected if paymentRetry then retrying;` | A transition between two states of its definition, the type of what it accepts and the name of the parameter, and its guard as text. |
| `message retry of RequestPayment from system.orders to system.payments;` | A message of a scenario, its payload and both ends as feature chains, as for a flow. |
| `entry action askAgain : AskAgain;`, `do action …`, `exit action …` in a `state` | What a state performs when it is entered, while it is in, and when it is left: an action usage, typed or not, with its role. One of each per state usage; those of a state definition are skipped. The fact is `behavior <action> entry`. |
| `first retry then sameRejectionAgain;`, `succession name first a then b;` | The order of two messages of a scenario, or of two actions of the action or action definition that holds the succession. |
| A name between apostrophes, such as `'part'` | A name that is a reserved word of SysML. |

A name is resolved from its namespace outwards, through what each namespace inherits and imports. A feature chain such as `orders.payment.request` is resolved step by step through the type of each feature, with the conjugation of the port that it crosses.

## What is refused

| Code | When |
| --- | --- |
| `sysml-syntax` | The text of a declaration of the subset cannot be read. The reader goes on at the next member. |
| `sysml-unresolved` | A name, a type, a step of a feature chain or an attribute of a metadata definition is not found, or is not what its place needs. |
| `sysml-duplicate-name` | Two members of one namespace have the same name. |
| `sysml-duplicate-id`, `sysml-invalid-id` | Two elements have the same `Rac::Id`, one element has two, or an ID is not made of words of letters, digits, `-` and `_` with `:` between them, such as `part-orders` or `SAGA:REQ-006`. |
| `sysml-unresolved` (behavior) | The ends of a transition or of an entry are not states, or the ends of a succession are neither messages nor actions of the action that holds it (`start` and `done` included). |
| `sysml-unsupported` (behavior) | An `entry action`, `do action` or `exit action` is written outside a state or a state definition, or a state has two actions of one kind. |
| `sysml-metadata` | `Rac::Call` or `Rac::Message` is not on an action usage, or lacks a value. `Rac::Requirement` is not on a requirement usage, or a value of it is not a literal of the enumeration of its attribute, such as `Priority::Could` for `priority`, or not a string for `version` and `rationale`. |

Every diagnostic has the path of its file from the root of the workspace, the line and the column.

A metadata usage with `about` is refused: write it in the body of the element that it annotates.

## What is outside the subset

Entry, exit and do actions of a state definition, or written without `action` (such as `entry send …;`), a transition without `first` or `then`, an `accept` with `via`, `at` or `after`, a succession without `then` (such as `first start;`: the order of the actions says where an activity starts and ends), forks, joins, decisions and merges, calculations, constraints and their expressions, connections and interfaces, views, variants, individuals, time slices and the KerML layer are skipped whole. An expression that is not a literal is kept as text and never evaluated. KPAR and JSON interchange are not read.

## The libraries

| File | Content |
| --- | --- |
| [Library/Rac.sysml](Library/Rac.sysml) | `Rac::Id`, the persistent ID of an element; `Rac::Call` and `Rac::Message`, which say how the software that an action is allocated to realizes it; `Rac::Requirement`, with the enumerations `Kind`, `Quality`, `Level`, `Priority` and `Lifecycle`, which say of a requirement what RaC.Sdk says of one, with the same names. These names are RaC's, not OMG's. A workspace holds a copy, and its manifest pins the SHA-256 of that copy. |
| [Library/ScalarValues.sysml](Library/ScalarValues.sysml) | The names of the OMG `ScalarValues` package that RaC resolves. RaC wrote this file: it is not the library, which says more. |

## What is written

RaC writes no SysML file whole. `SysmlEdits` gives edits, each a span of the text and what replaces it, and nothing else of a file changes: its comments, its layout, its line ends and a byte order mark keep their bytes. `rac design apply` applies them with the token of an inspection that someone reviewed.

| Edit | What it changes |
| --- | --- |
| `Rename` | The name of an element where it is declared, and each segment of a name that the reader resolved to that element. From UML, the new name must read back as one plain name: no spaces, no keyword. From ReqIF, a name that is not plain, such as `Retry a rejected payment once`, is written between apostrophes. |
| `Retype` | The first type name after the colon of a feature. RaC writes the short name of the type and reads the result back. When the short name does not resolve where the feature is written, it writes the qualified name instead, such as `ScalarValues::String`. |
| `Redoc` | The text of the `doc` of an element, wrapped at 120 columns with its continuation lines under the first, each beginning with `*`. A text with `*/` in it, or whose first word begins with `*`, would not read back the same, and is refused. |
| `Annotate` | The values of one metadata usage of an element: a value that it has is replaced, a missing one is added before its `}`, and an element without the usage gets one line after its first metadata, such as `@Requirement { priority = Priority::Must; }`. |

An element of a library is never edited. A name inside a comment or a `doc` is text and stays as it is. A feature that is written without a type, a multiplicity, a value and a new or removed element have no edit: the finding says what to write.

[InspectionTests](../../tests/RaC.Modeling.Tests/InspectionTests.cs) retypes an attribute in a file with CR LF line ends and a byte order mark and compares every byte, and renames an attribute from a changed UML file. [ReqifInspectionTests](../../tests/RaC.Modeling.Tests/ReqifInspectionTests.cs) rewrites a `doc` in such a file and compares every byte, renames a requirement with a name between apostrophes where the system uses it, and annotates a requirement that has the metadata and one that has none. The qualified spelling of a type has no test yet.

## How it is checked

`scripts/Test-ModelInterchange.ps1` gives the same files to `rac design facts` and to SysML2Tools 0.3.0, a tool that shares no code with RaC, and compares the facts that both state: declarations, types, directions, multiplicities, imports, metadata, the ends of flows and messages, allocations, satisfactions, verifications, the states that transitions join, their guards (without spaces, which the tool drops), entries and successions. On the Saga fixture, both accept the system and the 244 facts are the same, the values of `@Requirement` and the behavior included. The tool resolves the names of a guard, so a guard must name what its state definition declares, such as `in paymentRetry : Boolean;`. On a copy with an unresolved type, both refuse it at the same line and column.

The tool keeps as text, and does not resolve, the type of a conjugated port, the payload of a flow or a message, what a transition accepts, specializations and aliases, and drops the metadata in the body of a flow, a message or a transition. RaC's facts about those are compared with nothing. A second independent reader, such as the OMG pilot implementation, has not been run.
