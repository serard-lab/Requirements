# The C# that RaC reads back

RaC.Interchange.CSharp reads the sources of a product that `rac design generate` wrote and that someone changed since. It gives the public declarations as a product model, the place of each one, and a list of what it does not read. `rac design inspect --from csharp` compares that model with the design.

The reader is version 1.0.0 (`CSharpSourceReader.Version`). It uses the C# parser of Roslyn and nothing else of it: no project is loaded, nothing is compiled, no assembly is referenced and no code runs. A file that the parser refuses is an error with its line and its column, and the product is then not compared.

## The patcher

`CSharpPatcher` makes code follow its design, for `rac design patch`. It loads every C# file of the workspaces it is given into a Roslyn workspace, one project per workspace, with a project reference to each workspace whose types it uses and the assemblies of the running .NET as references. Nothing is built and no code runs.

- A new type of a field, of a property or of a parameter of a positional record replaces the type at its declaration, with its trivia. The code that uses the member is not changed.
- A rename is `Renamer.RenameSymbolAsync`, Roslyn's own: every use that the compilation binds, in every project given, follows. A member of a positional record is renamed through its parameter, so that the property follows. A renamed type keeps the name of its file: the file moves when it was named after the type.
- A change whose declaration is not found is refused with its reason, and nothing else of it is made.

## Which files

Every `*.cs` file under the project of the product, `<Product>.CSharp/<Product>.CSharp/`, except what is under a `bin` or an `obj` folder. The tests project and the requirements project of the workspace are not read: they are not the product.

## What is read

Only declarations with the `public` modifier, in the namespace of the product, such as `Orders.CSharp`. A private field, an internal class, an explicit implementation of an interface member and the body of any member are not read: what a product keeps to itself is not part of its design.

| Declaration | Read as |
| --- | --- |
| `enum` | An enumeration with its values, in order. |
| `record` with a parameter list | A value: each parameter is a field. Its public properties and methods are read too, so that the comparison can report them. |
| `interface` | A contract with its methods. |
| `class` that is not static | A class: the types after the colon, the public constructors and the primary constructor, the public properties with whether code outside can set them, and the public methods with their parameters and what they return. The parts of a partial class are read as one class. A class that declares no constructor has the public one that C# adds. |

Types are read by name, without a compilation:

| C# | Product type |
| --- | --- |
| `bool`, `int`, `long`, `double`, `string` | bool, int32, int64, float64, text |
| `T?` | An optional `T`. |
| `IReadOnlyList<T>` | A list of `T`. |
| A name that the product declares, or one of the products that it uses, alone or after its namespace | That type of that product. |
| Anything else, such as `decimal`, `Task<bool>` or `Dictionary<string, int>` | Kept by its text, as a type of no product. A member with such a type is compared, and no rule takes it back. |

A parameter with `ref` or `out` is read as one that gives a value back, and a parameter with a default value or `params` as one that the caller can leave out. Neither can be an operation of a design yet.

## What is reported as unread

Each of these is a finding of the inspection, with its place, so that nobody takes its absence for agreement:

- a public type outside the namespace of the product;
- a struct, a record struct, a delegate, a static class and a generic type;
- several declarations of one name that are not the parts of one partial class;
- in a class or a record: a public field, an event, a static property, an indexer, an operator, a conversion and a public type inside the type;
- in an interface: a property, an event, a static or generic member, a nested type, and a base interface.

## What is not seen

The reader has no compilation, so it does not know what a name means beyond the names of the products. A `using` alias, a type of the product that is declared with a name that a .NET type also has, and code under `#if` for a symbol that is not defined are read as the text says, or not at all. A member that a base class or a source generator gives is not seen. Attributes are not read.

## How it is checked

[InspectionTests](../../tests/RaC.Modeling.Tests/InspectionTests.cs) reads sources that hold each kind of declaration above and compares the model, the places and the unread list. The same tests read the C# that the pack of RaC generated for the Saga fixture, unchanged and then changed, and find no difference in the first case. `scripts/Test-DesignInspection.ps1` builds the changed C# with the .NET SDK before it is inspected, so what the reader reads there is C# that compiles.

Only C# that RaC's own pack wrote, and edits of it, have been read. A product that someone wrote by hand in another style has not.
