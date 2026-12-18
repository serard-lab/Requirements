using RaC.Scaffold.Model;

namespace RaC.Scaffold.Verification;

/// <summary>
/// The models that the packs' golden cases are generated from, by name. Result and Builder are small products named
/// after the examples, which test the transformers: the examples themselves are the FrenchExDev libraries.
/// </summary>
public static class StandardFixtures
{
    /// <summary>Six criteria, and a product of one generic record.</summary>
    public static ScaffoldModel Result { get; } = new("RESULT",
    [
        new("AC-MAP-001", "Compare the result with the tabulated callback.") { Kind = CriterionKind.Contract, Feature = "FEAT-MAP" },
        new("AC-MAP-002", "Compare error payloads.") { Kind = CriterionKind.Contract, Feature = "FEAT-MAP" },
        new("AC-MAP-003", "Check the callback log is empty.") { Kind = CriterionKind.Contract, Feature = "FEAT-MAP" },
        new("AC-MAP-004", "Check the call count and argument.") { Kind = CriterionKind.Contract, Feature = "FEAT-MAP" },
        new("AC-MAP-005", "Compare input state before and after.") { Kind = CriterionKind.Contract, Feature = "FEAT-MAP" },
        new("AC-MAP-006", "Compare sequential and composed mappings.") { Kind = CriterionKind.Invariant, Feature = "FEAT-MAP" }
    ])
    {
        Product = new("Result",
        [
            new("Result", TypeShape.Record)
            {
                TypeParameters = ["T", "E"],
                Properties =
                [
                    new("IsOk", new BasicRef(BasicType.Bool), PropertyAccess.Read),
                    new("Value", new ParameterRef("T"), PropertyAccess.Read),
                    new("Error", new ParameterRef("E"), PropertyAccess.Read)
                ],
                Methods =
                [
                    new("Ok", [new("value", new ParameterRef("T"))], ResultOf(new ParameterRef("T"), new ParameterRef("E"))) { IsStatic = true },
                    new("Err", [new("error", new ParameterRef("E"))], ResultOf(new ParameterRef("T"), new ParameterRef("E"))) { IsStatic = true },
                    new("Map", [new("transform", new CallbackRef([new ParameterRef("T")], new ParameterRef("U")))], ResultOf(new ParameterRef("U"), new ParameterRef("E")))
                        { TypeParameters = ["U"], Operation = "RESULT:OP-MAP" }
                ]
            }
        ]) { Version = "0.1.0", Description = "A value or an error, with a map that transforms the value." }
    };

    /// <summary>
    /// Three criteria, and a product of an enumeration, a value, and an object with a
    /// state. It uses the product of <see cref="Result"/>.
    /// </summary>
    public static ScaffoldModel Builder { get; } = new("BUILDER",
    [
        new("AC-BUILD-001", "Check the error and subsequent success.") { Kind = CriterionKind.Scenario, Feature = "FEAT-BUILD" },
        new("AC-BUILD-002", "Compare both documents after the second build.") { Kind = CriterionKind.Scenario, Feature = "FEAT-BUILD" },
        new("AC-BUILD-003", "Compare build results to current state and check for mutation.") { Kind = CriterionKind.Invariant, Feature = "FEAT-BUILD" }
    ])
    {
        Product = new("Builder",
        [
            new("BuildError", TypeShape.Enum) { Cases = ["MissingTitle"] },
            new("Document", TypeShape.Record) { Fields = [new("Title", Text), new("Sections", new ListRef(Text))] },
            new("DocumentBuilder", TypeShape.Class)
            {
                Constructors = [[]],
                Properties = [new("Title", new OptionalRef(Text), PropertyAccess.Read), new("Sections", new ListRef(Text), PropertyAccess.Read)],
                Methods =
                [
                    new("SetTitle", [new("title", Text)], new DeclaredRef("Builder", "DocumentBuilder", [])) { Operation = "BUILDER:OP-SET-TITLE" },
                    new("AddSection", [new("section", Text)], new DeclaredRef("Builder", "DocumentBuilder", [])) { Operation = "BUILDER:OP-ADD-SECTION" },
                    new("Build", [], ResultOf(new DeclaredRef("Builder", "Document", []), new DeclaredRef("Builder", "BuildError", []))) { Operation = "BUILDER:OP-BUILD" }
                ]
            }
        ])
        {
            Version = "0.1.0", Description = "Build a document step by step.",
            DependencyVersions = new Dictionary<string, string> { ["Result"] = "0.1.0" }
        }
    };

    /// <summary>
    /// A product that nobody would write, for the packs that write products: what the two examples do not use. It has
    /// families inside families, interfaces with members, a value that holds another one of its type, overloads,
    /// callbacks and signatures that are too long for one line.
    /// </summary>
    public static ScaffoldModel Shapes { get; } = new("SHAPES", [new("AC-SHAPE-001", "Compile every shape.") { Kind = CriterionKind.Contract, Feature = "FEAT-SHAPE" }])
    {
        Product = new("Shapes",
        [
            new("Closed", TypeShape.Record) { Implements = [Shape("IEvent")], Fields = [new("At", new BasicRef(BasicType.Int64)), new("Reason", new OptionalRef(Text))] },
            new("Color", TypeShape.Enum) { Cases = ["Red", "Green"] },
            new("IEvent", TypeShape.Interface) { Implements = [Shape("IMessage")] },
            new("IMessage", TypeShape.Interface),
            new("INamed", TypeShape.Interface)
            {
                TypeParameters = ["T"],
                Properties = [new("Name", Text, PropertyAccess.Read), new("Nick", new OptionalRef(Text), PropertyAccess.Write)],
                Methods =
                [
                    new("Rename", [new("name", Text)], null),
                    new("Visit", [new("each", new CallbackRef([new ParameterRef("T")], new BasicRef(BasicType.Bool)))], new ListRef(new ParameterRef("T")))
                ]
            },
            new("ITagged", TypeShape.Interface)
            {
                Properties = [new("Title", Text, PropertyAccess.Read), new("Tags", new OptionalRef(new ListRef(Text)), PropertyAccess.Read), new("Color", Shape("Color"), PropertyAccess.Read)]
            },
            new("Label", TypeShape.Record)
            {
                Implements = [Shape("ITagged")],
                Fields = [new("Title", Text), new("Tags", new OptionalRef(new ListRef(Text))), new("Color", Shape("Color"))]
            },
            new("Node", TypeShape.Record) { Implements = [Shape("IMessage")], Fields = [new("Value", new BasicRef(BasicType.Float64)), new("Next", new OptionalRef(Shape("Node")))] },
            new("Options", TypeShape.Record)
            {
                Constructors = [[]],
                Properties = [new("Count", new BasicRef(BasicType.Int32), PropertyAccess.Init), new("Note", new OptionalRef(Text), PropertyAccess.Init)]
            },
            new("Thing", TypeShape.Class)
            {
                TypeParameters = ["T"],
                Implements = [Shape("INamed", new ParameterRef("T"))],
                Constructors =
                [
                    [new("item", new ParameterRef("T"))],
                    [new("item", new ParameterRef("T")), new("size", new BasicRef(BasicType.Int64)), new("ratio", new OptionalRef(new BasicRef(BasicType.Float64)))]
                ],
                Properties =
                [
                    new("Item", new ParameterRef("T"), PropertyAccess.Read), new("Last", new OptionalRef(new ParameterRef("T")), PropertyAccess.Read),
                    new("Size", new BasicRef(BasicType.Int64), PropertyAccess.Write), new("Name", Text, PropertyAccess.Read), new("Nick", new OptionalRef(Text), PropertyAccess.Write)
                ],
                Methods =
                [
                    new("Rename", [new("name", Text)], null),
                    new("Visit", [new("each", new CallbackRef([new ParameterRef("T")], new BasicRef(BasicType.Bool)))], new ListRef(new ParameterRef("T"))),
                    new("Find", [new("name", Text)], new OptionalRef(new ParameterRef("T"))),
                    new("Find", [new("key", new CallbackRef([new ParameterRef("T")], new OptionalRef(Text))), new("done", new CallbackRef([], null))], new OptionalRef(new ListRef(new OptionalRef(Text)))),
                    new("Send", [new("message", Shape("IMessage"))], new OptionalRef(Shape("IEvent"))) { Operation = "SHAPES:OP-SEND" },
                    new("Link", [new("other", Shape("ITagged")), new("type", Shape("Color"))], Shape("ITagged")),
                    new("Make", [new("first", new ParameterRef("U")), new("all", new ListRef(new OptionalRef(new ParameterRef("U"))))], Shape("Options")) { IsStatic = true, TypeParameters = ["U"] }
                ]
            }
        ]) { Version = "0.1.0" }
    };

    /// <summary>
    /// A product that nobody would write either: every construct that the FrenchExDev libraries of the examples need and
    /// that <see cref="Shapes"/> does not have. It has an abstract class and one that extends it, protected, virtual,
    /// abstract, overriding and sealed members, an explicit implementation, classes that extend an error, a list and a
    /// map, an annotation, a module with extensions, one of them on a pending value, constraints of every kind, async
    /// work and its cancellation, defaults, an out parameter, an indexer, tuples, sequences, iterators, arrays, maps,
    /// equality rules, types as values, values of any type, the type that stands for DataAnnotations' ValidationResult,
    /// and the names that C# gives where the neutral ones differ.
    /// </summary>
    public static ScaffoldModel Library { get; } = new("LIBRARY", [new("AC-LIBRARY-001", "Compile every construct.") { Kind = CriterionKind.Contract, Feature = "FEAT-LIBRARY" }])
    {
        Product = new("Library",
        [
            new("AbstractStore", TypeShape.Class)
            {
                TypeParameters = ["T"],
                Where = [new("T") { IsNotNull = true }],
                IsOpen = true,
                IsAbstract = true,
                Implements = [Lib("IStore", T)],
                Methods =
                [
                    new("LoadAsync", [new("token", new CancellationRef()) { HasDefault = true }], new AsyncRef(T)) { Inheritance = Inheritance.Virtual, Operation = "LIBRARY:OP-LOAD" },
                    new("Key", [], Text),
                    new("SaveAsync", [new("value", T), new("token", new CancellationRef()) { HasDefault = true }], new AsyncRef(null))
                        { Visibility = Visibility.Protected, Inheritance = Inheritance.Virtual },
                    new("Check", [new("value", T)], new ErrorRef()) { Visibility = Visibility.Protected, Inheritance = Inheritance.Abstract },
                    new("Describe", [new("value", new OptionalRef(new AnyRef()))], Text) { Visibility = Visibility.Protected, IsStatic = true }
                ]
            },
            new("AbstractTypedStore", TypeShape.Class)
            {
                CSharpName = "AbstractStore",
                TypeParameters = ["T", "TError"],
                Where = [new("T") { IsNotNull = true }, new("TError") { Bounds = [new ErrorRef()] }],
                IsOpen = true,
                IsAbstract = true,
                Base = Lib("AbstractStore", T),
                Implements = [Lib("ITypedStore", T, new ParameterRef("TError"), csharp: "IStore")],
                Methods =
                [
                    new("LoadAsync", [new("token", new CancellationRef()) { HasDefault = true }], new AsyncRef(T)) { Inheritance = Inheritance.Override },
                    new("Check", [new("value", T)], new ErrorRef()) { Visibility = Visibility.Protected, Inheritance = Inheritance.Sealed },
                    new("TypedKey", [], new TupleRef([Text, Int])) { Through = Lib("ITypedStore", T, new ParameterRef("TError"), csharp: "IStore"), CSharpName = "Key" }
                ]
            },
            new("Entries", TypeShape.Class)
            {
                TypeParameters = ["T"],
                Where = [new("T") { IsNotNull = true, IsObject = true }],
                IsOpen = true,
                Base = new MutableListRef(T),
                Constructors = [[]],
                Methods = [new("Snapshot", [], new ArrayRef(T)), new("Recent", [new("count", Int)], new MutableListRef(T))]
            },
            new("Failure", TypeShape.Class) { IsOpen = true, Base = new ErrorRef(), Constructors = [[new("message", Text)]] },
            new("Grid", TypeShape.Class)
            {
                Constructors = [[]],
                Properties = [new("Item", Text, PropertyAccess.Write) { Index = [new("row", Int), new("column", Int)] }],
                Methods =
                [
                    new("TryFind", [new("name", Text), new("position", Int) { Direction = ParameterDirection.Out }], new BasicRef(BasicType.Bool)),
                    new("Positions", [], new IteratorRef(Int)),
                    new("Pairs", [], new SequenceRef(new TupleRef([Text, new OptionalRef(Int)]))),
                    new("Validate", [new("kind", new TypeInfoRef())], Lib("ValidationError", csharp: "global::System.ComponentModel.DataAnnotations.ValidationResult"))
                ]
            },
            new("IStore", TypeShape.Interface)
            {
                TypeParameters = ["T"],
                Where = [new("T") { IsNotNull = true }],
                Methods = [new("LoadAsync", [new("token", new CancellationRef()) { HasDefault = true }], new AsyncRef(T)), new("Key", [], Text)]
            },
            new("ITypedStore", TypeShape.Interface)
            {
                CSharpName = "IStore",
                TypeParameters = ["T", "TError"],
                Where = [new("T") { IsNotNull = true }, new("TError") { Bounds = [new ErrorRef()] }],
                Methods = [new("TypedKey", [], new TupleRef([Text, Int])) { CSharpName = "Key" }]
            },
            new("Index", TypeShape.Class)
            {
                TypeParameters = ["TKey"],
                Where = [new("TKey") { IsNotNull = true }],
                IsOpen = true,
                Base = new MapRef(new ParameterRef("TKey"), new SequenceRef(Text)),
                Constructors = [[], [new("comparer", new EqualityRef(new ParameterRef("TKey")))]]
            },
            new("Lookup", TypeShape.Class)
            {
                TypeParameters = ["TKey", "TValue", "TMaker"],
                Where = [new("TKey") { IsNotNull = true }, new("TValue") { IsNotNull = true }, new("TMaker") { IsConstructible = true, Bounds = [Lib("AbstractStore", new ParameterRef("TValue"))] }],
                Constructors = [[]],
                Methods = [new("Make", [new("key", new ParameterRef("TKey"))], new ParameterRef("TMaker"))]
            },
            new("Parcel", TypeShape.Record) { TypeParameters = ["T"], Where = [new("T") { IsNotNull = true }], Fields = [new("Content", T)] },
            new("Shelves", TypeShape.Module)
            {
                Methods =
                [
                    new("Open", [new("parcel", Lib("Parcel", new ParameterRef("TItem")))], new ParameterRef("TItem"))
                        { IsStatic = true, IsExtension = true, TypeParameters = ["TItem"], Where = [new("TItem") { IsNotNull = true }] },
                    new("Wrap", [new("parcel", Lib("Parcel", T)), new("map", new CallbackRef([T], new ParameterRef("U")))], new AsyncRef(Lib("Parcel", new ParameterRef("U"))))
                        { IsStatic = true, IsExtension = true, TypeParameters = ["T", "U"], Where = [new("T") { IsNotNull = true }, new("U") { IsNotNull = true }] },
                    new("OpenAsync", [new("pending", new AsyncRef(Lib("Parcel", T)))], new AsyncRef(T))
                        { IsStatic = true, IsExtension = true, TypeParameters = ["T"], Where = [new("T") { IsNotNull = true }], Operation = "LIBRARY:OP-OPEN" },
                    new("Fill", [new("store", new ParameterRef("TStore")), new("values", new SequenceRef(T))], new ParameterRef("TStore"))
                    {
                        IsStatic = true,
                        TypeParameters = ["T", "TStore"],
                        Where = [new("T") { IsNotNull = true }, new("TStore") { Bounds = [Lib("IStore", T)] }],
                        Operation = "LIBRARY:OP-FILL"
                    }
                ]
            },
            new("StoredAttribute", TypeShape.Annotation)
            {
                Constructors = [[]],
                Properties = [new("Name", new OptionalRef(Text), PropertyAccess.Write), new("Kind", new OptionalRef(new TypeInfoRef()), PropertyAccess.Write)]
            },
            new("ValidationError", TypeShape.Record)
            {
                Simulates = "System.ComponentModel.DataAnnotations.ValidationResult",
                Fields = [new("ErrorMessage", new OptionalRef(Text)), new("MemberNames", new SequenceRef(Text))]
            }
        ]) { Version = "0.1.0" }
    };

    /// <summary>In an order where each product comes after those that it uses.</summary>
    public static IReadOnlyDictionary<string, ScaffoldModel> All { get; } =
        new Dictionary<string, ScaffoldModel> { ["result"] = Result, ["builder"] = Builder, ["shapes"] = Shapes, ["library"] = Library };

    private static TypeRef Text => new BasicRef(BasicType.Text);

    private static TypeRef Int => new BasicRef(BasicType.Int32);

    private static TypeRef T => new ParameterRef("T");

    private static DeclaredRef Lib(string name, params TypeRef[] arguments) => new("Library", name, arguments);

    private static DeclaredRef Lib(string name, TypeRef first, TypeRef second, string csharp) => new("Library", name, [first, second]) { CSharpName = csharp };

    private static DeclaredRef Lib(string name, string csharp) => new("Library", name, []) { CSharpName = csharp };

    private static DeclaredRef Shape(string name, params TypeRef[] arguments) => new("Shapes", name, arguments);

    private static DeclaredRef ResultOf(TypeRef value, TypeRef error) => new("Result", "Result", [value, error]);
}
