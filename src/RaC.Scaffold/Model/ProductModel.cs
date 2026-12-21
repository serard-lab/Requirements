using System.Text;

namespace RaC.Scaffold.Model;

/// <summary>
/// The public structure of a product, in terms that belong to no language: its types, their members and the operations
/// that the specification binds. It holds no behaviour. A language's <see cref="ITransformer"/> writes it as code.
/// </summary>
/// <param name="Name">The component, such as Builder.</param>
/// <param name="Types">In the order of their names.</param>
public sealed record ProductModel(string Name, IReadOnlyList<ProductType> Types)
{
    /// <summary>The version that the product is published with, such as 0.1.0. It is not part of the structure.</summary>
    public string Version { get; init; } = "0.0.0";

    /// <summary>What the product's package says about itself, or an empty text.</summary>
    public string Description { get; init; } = "";

    /// <summary>The version that the product uses of each component in <see cref="Dependencies"/>.</summary>
    public IReadOnlyDictionary<string, string> DependencyVersions { get; init; } = new Dictionary<string, string>();

    /// <summary>The other components whose types this one uses, such as Result.</summary>
    public IReadOnlyList<string> Dependencies =>
        [.. Types.SelectMany(type => type.Uses()).Where(name => name != Name).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>The whole structure as text. Two products have the same structure when their descriptions are equal.</summary>
    public string Describe()
    {
        var text = new StringBuilder($"product {Name}");
        if (Dependencies.Count > 0) text.Append($" uses {string.Join(", ", Dependencies)}");
        text.Append('\n');
        foreach (var type in Types)
        {
            var kind = type.Shape.ToString().ToLowerInvariant();
            text.Append($"\n{(type.IsAbstract ? "abstract " : type.IsOpen ? "open " : "")}{kind} {type.Name}{Generic(type.TypeParameters)}{CSharp(type.CSharpName)}");
            if (type.Simulates != null) text.Append($" simulates {type.Simulates}");
            if (type.Awaits != null) text.Append($" awaits {type.Awaits}");
            if (type.Base != null) text.Append($" extends {type.Base}");
            if (type.Implements.Count > 0) text.Append($" : {string.Join(", ", type.Implements)}");
            text.Append('\n');
            foreach (var constraint in type.Where) text.Append($"  where {constraint}\n");
            foreach (var name in type.Cases) text.Append($"  {name}\n");
            foreach (var field in type.Fields) text.Append($"  field {field}\n");
            foreach (var parameters in type.Constructors) text.Append($"  new({string.Join(", ", parameters)})\n");
            foreach (var property in type.Properties)
                text.Append($"  {Modifiers(property.Visibility, property.Inheritance, false)}{property.Access.ToString().ToLowerInvariant()} " +
                    $"{(property.Index.Count > 0 ? $"[{string.Join(", ", property.Index)}]" : property.Name)}: {property.Type}\n");
            foreach (var method in type.Methods)
            {
                text.Append($"  {Modifiers(method.Visibility, method.Inheritance, method.IsStatic)}{(method.IsExtension ? "extension " : "")}{(method.Through == null ? "" : $"{method.Through}.")}{method.Name}" +
                    $"{Generic(method.TypeParameters)}({string.Join(", ", method.Parameters)}){(method.Returns == null ? "" : $": {method.Returns}")}" +
                    $"{CSharp(method.CSharpName)}{(method.Operation == null ? "" : $"  [{method.Operation}]")}\n");
                foreach (var constraint in method.Where) text.Append($"    where {constraint}\n");
            }
        }
        return text.ToString();
    }

    private static string Modifiers(Visibility visibility, Inheritance inheritance, bool isStatic) =>
        (visibility == Visibility.Protected ? "protected " : "") + (isStatic ? "static " : "") +
        (inheritance == Inheritance.None ? "" : $"{inheritance.ToString().ToLowerInvariant()} ");

    private static string CSharp(string? name) => name == null ? "" : $" (C# {name})";

    private static string Generic(IReadOnlyList<string> parameters) => parameters.Count == 0 ? "" : $"<{string.Join(", ", parameters)}>";
}

public enum TypeShape
{
    /// <summary>A closed list of names.</summary>
    Enum,
    /// <summary>What several types have in common. Without members, it names a family, such as the events of a saga.</summary>
    Interface,
    /// <summary>A value: two with the same content are equal.</summary>
    Record,
    /// <summary>An object with an identity and a state.</summary>
    Class,
    /// <summary>
    /// Functions that belong to no type. An extension function belongs to the type of its first parameter in the languages
    /// that cannot add a function to a type from outside it: a method of that type, or of the pending value of an async one.
    /// </summary>
    Module,
    /// <summary>A mark on a declaration, which code generation reads, with its settings as properties.</summary>
    Annotation
}

public sealed record ProductType(string Name, TypeShape Shape)
{
    public IReadOnlyList<string> TypeParameters { get; init; } = [];

    /// <summary>What the type parameters must be, for those that have a constraint.</summary>
    public IReadOnlyList<Constraint> Where { get; init; } = [];

    /// <summary>The name in C#, where the specification gives another one, or null.</summary>
    public string? CSharpName { get; init; }

    /// <summary>
    /// The .NET type that this one stands for in the other languages, such as DataAnnotations' ValidationResult, or null.
    /// The product uses the .NET type itself in C#, so C# does not declare this one.
    /// </summary>
    public string? Simulates { get; init; }

    /// <summary>
    /// The async value that the type holds, which awaiting it gives, or null. <see cref="Lowering"/> adds such a type for
    /// the extensions of a pending value, such as those of Task&lt;Result&lt;T&gt;&gt; in C#.
    /// </summary>
    public TypeRef? Awaits { get; init; }

    /// <summary>The class that a class or a record extends: a type of a product, an error, a list or a map. Null for none.</summary>
    public TypeRef? Base { get; init; }

    /// <summary>Whether other types can extend this class or record. A sealed one cannot.</summary>
    public bool IsOpen { get; init; }

    /// <summary>Whether the class can only be extended, not made. An abstract class is open.</summary>
    public bool IsAbstract { get; init; }

    /// <summary>The interfaces that the type names itself, without those that they inherit or that the base gives.</summary>
    public IReadOnlyList<TypeRef> Implements { get; init; } = [];

    /// <summary>The names of an enumeration, in the order of their values.</summary>
    public IReadOnlyList<string> Cases { get; init; } = [];

    /// <summary>The content of a value, which is also how it is constructed.</summary>
    public IReadOnlyList<Parameter> Fields { get; init; } = [];

    /// <summary>The public constructors. A class or a record with neither these nor fields is made by its static methods.</summary>
    public IReadOnlyList<IReadOnlyList<Parameter>> Constructors { get; init; } = [];

    /// <summary>The public and protected properties, without those that <see cref="Fields"/> gives.</summary>
    public IReadOnlyList<ProductProperty> Properties { get; init; } = [];

    public IReadOnlyList<ProductMethod> Methods { get; init; } = [];

    /// <summary>The components of every type that this one mentions.</summary>
    public IEnumerable<string> Uses() => Mentions().SelectMany(type => type.All()).OfType<DeclaredRef>().Select(type => type.Component).Distinct();

    /// <summary>The types that the declaration and the members mention, without those inside them.</summary>
    public IEnumerable<TypeRef> Mentions() =>
        Implements.Concat(Base is { } extended ? [extended] : []).Concat(Awaits is { } awaited ? [awaited] : [])
            .Concat(Fields.Concat(Constructors.SelectMany(parameters => parameters)).Select(parameter => parameter.Type))
            .Concat(Where.SelectMany(constraint => constraint.Bounds))
            .Concat(Properties.SelectMany(property => property.Index.Select(parameter => parameter.Type).Append(property.Type)))
            .Concat(Methods.SelectMany(method => method.Parameters.Select(parameter => parameter.Type)
                .Concat(method.Where.SelectMany(constraint => constraint.Bounds)).Concat(method.Through is { } through ? [through] : [])
                .Concat(method.Returns is { } returns ? [returns] : [])));
}

/// <summary>What a type parameter must be.</summary>
/// <param name="Parameter">The name of the type parameter, such as T.</param>
public sealed record Constraint(string Parameter)
{
    /// <summary>Its values are never absent.</summary>
    public bool IsNotNull { get; init; }

    /// <summary>Its values are objects with an identity, not numbers or other values.</summary>
    public bool IsObject { get; init; }

    /// <summary>It can be made without arguments, as code that only has the type does.</summary>
    public bool IsConstructible { get; init; }

    /// <summary>The types that it extends or implements, such as an error or IReferenceBuilder&lt;TClass&gt;.</summary>
    public IReadOnlyList<TypeRef> Bounds { get; init; } = [];

    public override string ToString() => $"{Parameter}: {string.Join(", ",
        (IsObject ? [IsNotNull ? "object" : "object?"] : IsNotNull ? ["notnull"] : Array.Empty<string>()).Concat(Bounds.Select(bound => bound.ToString())).Concat(IsConstructible ? ["new"] : []))}";
}

public enum ParameterDirection
{
    /// <summary>The caller gives the value.</summary>
    In,
    /// <summary>The method gives the value back through the parameter, besides what it returns.</summary>
    Out
}

public sealed record Parameter(string Name, TypeRef Type)
{
    public ParameterDirection Direction { get; init; }

    /// <summary>Whether the caller can leave it out. It is then null, or the empty value of its type, such as 0.</summary>
    public bool HasDefault { get; init; }

    public override string ToString() => $"{(Direction == ParameterDirection.Out ? "out " : "")}{Name}: {Type}{(HasDefault ? " = default" : "")}";
}

/// <summary>Who can use a member: any code, or only the types that extend its type.</summary>
public enum Visibility { Public, Protected }

/// <summary>What a member of a class does with those of the classes that it extends or that extend it.</summary>
public enum Inheritance
{
    /// <summary>It cannot be replaced.</summary>
    None,
    /// <summary>A class that extends this one may replace it.</summary>
    Virtual,
    /// <summary>A class that extends this one must give it.</summary>
    Abstract,
    /// <summary>It replaces the member of the class that this one extends.</summary>
    Override,
    /// <summary>It replaces the member of the class that this one extends, and cannot be replaced again.</summary>
    Sealed
}

/// <summary>What code outside the product can do with a property.</summary>
public enum PropertyAccess { Read, Init, Write }

public sealed record ProductProperty(string Name, TypeRef Type, PropertyAccess Access)
{
    /// <summary>The parameters of an indexer, which reads the item at an index. Empty for an ordinary property.</summary>
    public IReadOnlyList<Parameter> Index { get; init; } = [];

    public Visibility Visibility { get; init; }
    public Inheritance Inheritance { get; init; }
}

/// <param name="Returns">Null when the method returns nothing.</param>
public sealed record ProductMethod(string Name, IReadOnlyList<Parameter> Parameters, TypeRef? Returns)
{
    public bool IsStatic { get; init; }
    public IReadOnlyList<string> TypeParameters { get; init; } = [];

    /// <summary>What the method's own type parameters must be, for those that have a constraint.</summary>
    public IReadOnlyList<Constraint> Where { get; init; } = [];

    public Visibility Visibility { get; init; }
    public Inheritance Inheritance { get; init; }

    /// <summary>A function of a <see cref="TypeShape.Module"/> that extends the type of its first parameter.</summary>
    public bool IsExtension { get; init; }

    /// <summary>
    /// The interface whose member this is, when C# gives it only through that interface because the class has another
    /// member with its C# name. Null for an ordinary member.
    /// </summary>
    public TypeRef? Through { get; init; }

    /// <summary>The name in C#, where the specification gives another one, or null.</summary>
    public string? CSharpName { get; init; }

    /// <summary>The qualified ID of the operation that the specification binds to it, such as RESULT:OP-MAP, or null.</summary>
    public string? Operation { get; init; }
}

/// <summary>The type of a value, as a member mentions it.</summary>
public abstract record TypeRef
{
    private protected TypeRef() { }

    protected abstract string Text { get; }
    protected virtual IEnumerable<TypeRef> Parts => [];

    /// <summary>This type and every type inside it.</summary>
    public IEnumerable<TypeRef> All() => Parts.SelectMany(part => part.All()).Prepend(this);

    /// <summary>
    /// What a reader of code expects for an item of a list, from the type that the design has at the same place: the item of the
    /// design's list, or the design's own value when the code made a list of it. A language that says less than the design, such
    /// as the number of TypeScript or the int of Python, takes its kind from there, so that a change of multiplicity in the code
    /// does not read as a change of type too.
    /// </summary>
    public static TypeRef? ItemOf(TypeRef? expected) => expected switch
    {
        ListRef list => list.Item,
        MutableListRef list => list.Item,
        SequenceRef sequence => sequence.Item,
        ArrayRef array => array.Item,
        OptionalRef optional => ItemOf(optional.Value),
        _ => expected
    };

    /// <summary>What a reader of code expects for the value of an optional type: the design's value without its optional, or the item of the design's list.</summary>
    public static TypeRef? ValueOf(TypeRef? expected) => expected is OptionalRef optional ? optional.Value : ItemOf(expected);

    public sealed override string ToString() => Text;
}

public enum BasicType { Bool, Int32, Int64, Float64, Text }

public sealed record BasicRef(BasicType Type) : TypeRef
{
    protected override string Text => Type.ToString().ToLowerInvariant();
}

/// <summary>A type parameter, such as T.</summary>
public sealed record ParameterRef(string Name) : TypeRef
{
    protected override string Text => Name;
}

/// <summary>A type of a product.</summary>
/// <param name="Component">The product that declares it, such as Result.</param>
public sealed record DeclaredRef(string Component, string Name, IReadOnlyList<TypeRef> Arguments) : TypeRef
{
    /// <summary>
    /// The name in C#, where the specification gives another one, or null. For a type that simulates a .NET type, it is
    /// the full name of that type, after global::.
    /// </summary>
    public string? CSharpName { get; init; }

    protected override string Text => Arguments.Count == 0 ? Name : $"{Name}<{string.Join(", ", Arguments)}>";
    protected override IEnumerable<TypeRef> Parts => Arguments;
}

/// <summary>A list that the receiver cannot change.</summary>
public sealed record ListRef(TypeRef Item) : TypeRef
{
    protected override string Text => $"list<{Item}>";
    protected override IEnumerable<TypeRef> Parts => [Item];
}

/// <summary>A list that the receiver can change: add to, insert into and remove from.</summary>
public sealed record MutableListRef(TypeRef Item) : TypeRef
{
    protected override string Text => $"mutable list<{Item}>";
    protected override IEnumerable<TypeRef> Parts => [Item];
}

/// <summary>A list of a fixed length, whose items the receiver can replace.</summary>
public sealed record ArrayRef(TypeRef Item) : TypeRef
{
    protected override string Text => $"array<{Item}>";
    protected override IEnumerable<TypeRef> Parts => [Item];
}

/// <summary>Items that can be gone through once, in order, and perhaps computed only then.</summary>
public sealed record SequenceRef(TypeRef Item) : TypeRef
{
    protected override string Text => $"sequence<{Item}>";
    protected override IEnumerable<TypeRef> Parts => [Item];
}

/// <summary>The position of a pass through a <see cref="SequenceRef"/>, which gives the items one by one.</summary>
public sealed record IteratorRef(TypeRef Item) : TypeRef
{
    protected override string Text => $"iterator<{Item}>";
    protected override IEnumerable<TypeRef> Parts => [Item];
}

/// <summary>Values by key, which the receiver can change.</summary>
public sealed record MapRef(TypeRef Key, TypeRef Value) : TypeRef
{
    protected override string Text => $"map<{Key}, {Value}>";
    protected override IEnumerable<TypeRef> Parts => [Key, Value];
}

/// <summary>A rule that tells whether two values of a type are equal, for the keys of a map.</summary>
public sealed record EqualityRef(TypeRef Item) : TypeRef
{
    protected override string Text => $"equality<{Item}>";
    protected override IEnumerable<TypeRef> Parts => [Item];
}

/// <summary>A fixed number of values of their own types, without names.</summary>
public sealed record TupleRef(IReadOnlyList<TypeRef> Items) : TypeRef
{
    protected override string Text => $"({string.Join(", ", Items)})";
    protected override IEnumerable<TypeRef> Parts => Items;
}

/// <summary>Work that ends later, with a value or, when <see cref="Value"/> is null, without one.</summary>
public sealed record AsyncRef(TypeRef? Value) : TypeRef
{
    protected override string Text => Value == null ? "async" : $"async<{Value}>";
    protected override IEnumerable<TypeRef> Parts => Value == null ? [] : [Value];
}

/// <summary>What a caller uses to ask async work to stop early.</summary>
public sealed record CancellationRef : TypeRef
{
    protected override string Text => "cancellation";
}

/// <summary>A value of any type.</summary>
public sealed record AnyRef : TypeRef
{
    protected override string Text => "any";
}

/// <summary>A type, as a value: what the language knows of it at run time.</summary>
public sealed record TypeInfoRef : TypeRef
{
    protected override string Text => "type";
}

/// <summary>An error that can be thrown, of any kind.</summary>
public sealed record ErrorRef : TypeRef
{
    protected override string Text => "error";
}

/// <param name="Returns">Null when the callback returns nothing.</param>
public sealed record CallbackRef(IReadOnlyList<TypeRef> Parameters, TypeRef? Returns) : TypeRef
{
    protected override string Text => $"({string.Join(", ", Parameters)}) -> {Returns?.ToString() ?? "nothing"}";
    protected override IEnumerable<TypeRef> Parts => Returns == null ? Parameters : [.. Parameters, Returns];
}

/// <summary>A value that can be absent.</summary>
public sealed record OptionalRef(TypeRef Value) : TypeRef
{
    protected override string Text => $"{Value}?";
    protected override IEnumerable<TypeRef> Parts => [Value];
}
