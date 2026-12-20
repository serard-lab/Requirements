# The ReqIF that RaC writes and reads

RaC.Interchange.ReqIF writes the requirements of a C# specification or of a SysML system as ReqIF 1.2 (namespace `http://www.omg.org/spec/ReqIF/20110401/reqif.xsd`), and reads back what a requirements tool changed. It uses [ReqIFSharp](https://www.nuget.org/packages/ReqIFSharp) 11.0.0 for the object model, the schema and the XML. Writing and reading a file is no claim that every tool reads it: no tool other than RaC has read these files yet.

The profile is version 1.0.0 (`ReqifProfile.Version`). A file says which one wrote it, in `REQ-IF-TOOL-ID`, and the rules that write back carry it, such as `reqif-text@1.0.0`.

## What is written

| In the file | What it holds |
| --- | --- |
| `SPEC-OBJECT-TYPE` `RaC Requirement` | A requirement: a requirement class of a C# specification, or a `requirement` usage of SysML. |
| `SPEC-OBJECT-TYPE` `RaC Verification` | What verifies a requirement: a criterion of a specification, or a `verification` usage. |
| `SPEC-OBJECT-TYPE` `RaC Element` | What a relation names besides: a feature of a specification, the part or the action that satisfies a requirement. |
| `ReqIF.ForeignID` | The persistent ID of the object, such as `SAGA:REQ-006`. It is how RaC finds the object again. |
| `ReqIF.Name` | Its name: the `Title` of a C# requirement or feature, the name of a criterion class after its ID, the name of a SysML element. |
| `ReqIF.Text` | Its text, as XHTML: the `Statement` of a requirement, the `How` of a criterion, the `doc` of a SysML element. |
| `RaC.ShortName` | The ID without its prefix, such as `REQ-006`, or the short name of a SysML element. |
| `RaC.Kind`, `RaC.Quality`, `RaC.Level`, `RaC.Priority`, `RaC.Status` | Enumerations with the names of the members of `Kind`, `Quality`, `Level`, `Priority` and `Lifecycle` of RaC.Sdk. |
| `RaC.Version`, `RaC.Rationale` | The version of a C# requirement; the `Why` of its intent, or the `rationale` of `@Requirement`. |
| `RaC.Location` | Where RaC read the object, as `file(line,column)`. Written for a person, never read back. |
| `SPEC-RELATION` | A relation, with RaC's name and direction as the `LONG-NAME` of its type, such as `satisfies` from a feature to a requirement, or `verifies` from a criterion. |
| `SPECIFICATION` | One section per type of object, and one chapter per C# specification or SysML package in it. |

A field that the source does not state is not written, which is not the same as an empty value. The same requirements and the same `--as-of` time give the same bytes: identifiers are derived from the IDs, objects and relations are sorted, and the line ends are LF. A name ending in `.reqifz` gives the archive, with the file inside.

## What is read

RaC finds a type and an attribute by its `LONG-NAME`, and an object by its `ReqIF.ForeignID`. An identifier is never used to match anything, and neither is a name: a tool may give new identifiers to everything when it saves. The file is checked against the ReqIF schema while it is read.

| Code | Severity | When |
| --- | --- | --- |
| `reqif-read` | error | The file is not a ReqIF document. |
| `reqif-schema` | error or warning | What the schema says of the file, with the line and the column. An error refuses the file. |
| `reqif-several` | error | The file holds more than one ReqIF document. |
| `reqif-duplicate-id` | error | Two objects have the same ForeignID. |
| `reqif-type` | warning | Objects of a type that the profile does not name. They are not read. |
| `reqif-value` | warning | An enumeration value that is not a member of RaC.Sdk's enumeration, or more than one value. It is not read. |
| `reqif-relation` | warning | A relation from or to an object that RaC does not read. It is not read. |
| `reqif-attribute` | information | An attribute that no field is written in, such as one of the tool's own. It is not read. |
| `reqif-formatting` | information | Formatted text: RaC reads its words, with their white space as single spaces, and the formatting is lost. |

An object of a RaC type without a ForeignID is one that someone created in the tool: it is read, and it is new.

## How a file is compared

`.rac-reqif.json` holds what the file and RaC last agreed on: the export writes it, and an applied inspection updates it with what both sides now share (`ReqifComparison.Agree`). It is the first of three sides: what was agreed, what RaC holds now, and what the file holds. For each field of each object:

| Agreed, RaC, file | Finding |
| --- | --- |
| RaC and the file hold the same value | None, whatever was agreed. |
| Only the file changed it | A proposal, when a rule writes it back. Otherwise `unmapped`, with what to change. |
| Only RaC changed it | `out-of-sync`: export again. |
| Both changed it, each its own way | `conflict`. Nothing is written while one stands. |

Text is compared with its white space as single spaces, so that a line break that a tool adds is no change. A field that the file does not hold is not read; a relation that it does not hold is absent. An object that the file no longer holds is `unmapped`: RaC never deletes what a tool removed. An object that only the file holds is `unmapped` as well, with the source to paste.

## What writes back

| Rule | C# specification (`rac reqif`) | SysML system (`rac design --from reqif`) |
| --- | --- | --- |
| `reqif-name` | The string literal of `Title`, when the class overrides it with one. | `Rename`, with the name between apostrophes when it is not plain, where the system declares and uses it. |
| `reqif-text` | The string literal of `Statement`, of the `Why` of the intent, or of the `How` of a criterion. | `Redoc` of the requirement or the verification case. |
| `reqif-classification` | The enumeration member of `Kind`, `Quality`, `Classification`, `Lifecycle` that the class writes. | `Annotate` with `Rac::Requirement`, added when the requirement has none. |
| `reqif-relation` | An added or removed relation that the diagram edits too (`satisfies`, `verifies`, `refines`, `derivedFrom`, `requires`, `addresses`, `controlledBy`, `whenEnabled`, `whenDisabled`), through the same edit of the base list. | None: a relation of the system is a decision of the system. |

A value that the class writes as an expression rather than one literal, a title that it does not override, a field that it does not write, a version, a short name: each is `unmapped`, with what to write. Before anything is proposed, the sources that the proposals give are read again in memory, and a proposal whose value does not read back is refused (`proposal-lost`). `apply` writes the files under a journal, the record last: when a write fails, every file gets its bytes back, and the next run restores what a process that died left. Only the characters of a value change: the line ends, the byte order mark, the comments and the layout of each file keep their bytes.

## What is lost

- Formatting of `ReqIF.Text`: lists, tables, emphasis and images become words.
- The attributes, types and enumeration values that a tool adds: they are not read, and an export does not write them back.
- `RELATION-GROUP`s, and the attachments of a `.reqifz` archive.
- Relations that end outside the specification or the system, such as an artefact of another project that satisfies a requirement.
- The order of objects that a tool chose: an export sorts them by their IDs.

## How it is checked

[ReqifTests](../../tests/RaC.Modeling.Tests/ReqifTests.cs) writes a document twice and compares the bytes, checks identifiers, ForeignIDs and the ends of relations with System.Xml.Linq rather than with ReqIFSharp, reads a file whose identifiers were all regenerated, and covers each diagnostic. [ReqifInspectionTests](../../tests/RaC.Modeling.Tests/ReqifInspectionTests.cs) and [SpecificationExchangeTests](../../tests/RaC.Frontend.Exchange.Tests/SpecificationExchangeTests.cs) play the tool with edits of the XML, and compare every byte of a CR LF file with a byte order mark after each rule. `scripts/Test-ReqifExchange.ps1` does it with the `rac` command on copies of Saga, from both paths, and checks that both write the same `SAGA:REQ-006`.
