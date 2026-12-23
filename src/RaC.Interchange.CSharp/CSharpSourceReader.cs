using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RaC.Scaffold.Model;

namespace RaC.Interchange.CSharp;

/// <param name="Path">The file as the locations name it, with / between folders.</param>
public sealed record CSharpSource(string Path, string Text);

/// <summary>A public declaration that the reader does not express, so that nobody takes its absence for agreement.</summary>
/// <param name="Location">The file, the line and the column, such as Orders.CSharp/OrderCoordinator.cs(7,19).</param>
/// <param name="Subject">The declaration, such as OrderCoordinator.Changed.</param>
public sealed record CSharpUnread(string Location, string Subject, string Reason);

/// <summary>The public declarations of a product, as its sources write them.</summary>
/// <param name="Locations">Where each declaration is written, by Type or Type.Member.</param>
/// <param name="Errors">What the C# parser refuses, with its place. A product with one cannot be compared.</param>
public sealed record CSharpProduct(ProductModel Model, IReadOnlyDictionary<string, string> Locations, IReadOnlyList<CSharpUnread> Unread, IReadOnlyList<string> Errors);

/// <summary>
/// Reads the sources of a product without building them. A declaration that is not public is not read: what a product
/// keeps to itself is not part of its design. The types of members are read by name: bool, int, long, double and
/// string, T? for an optional value, IReadOnlyList&lt;T&gt; for a list, and the types that the products declare. Any
/// other type is kept by its text, as a type of no product.
/// </summary>
public static class CSharpSourceReader
{
    /// <summary>The version of what the reader reads. A change of it may change what an inspection finds.</summary>
    public const string Version = "1.0.0";

    /// <summary>The component of a type that no product declares.</summary>
    public const string Unknown = "?";

    /// <param name="product">The name of the product, such as Orders.</param>
    /// <param name="namespace">The namespace of its declarations, such as Orders.CSharp.</param>
    /// <param name="others">The names of the types of the products that this one may use, by product.</param>
    /// <param name="suffix">What follows the name of a product in its namespace, such as .CSharp, to read a qualified name.</param>
    public static CSharpProduct Read(string product, string @namespace, IReadOnlyList<CSharpSource> sources, IReadOnlyDictionary<string, IReadOnlySet<string>> others, string suffix)
    {
        var errors = new List<string>();
        var unread = new List<CSharpUnread>();
        var locations = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var declarations = new List<(CSharpSource Source, MemberDeclarationSyntax Declaration)>();

        foreach (var source in sources.OrderBy(source => source.Path, StringComparer.Ordinal))
        {
            var tree = CSharpSyntaxTree.ParseText(source.Text, path: source.Path);
            foreach (var problem in tree.GetDiagnostics().Where(problem => problem.Severity == DiagnosticSeverity.Error))
                errors.Add($"{Place(source, problem.Location.GetLineSpan().StartLinePosition)}: {problem.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}");
            Collect(source, tree.GetCompilationUnitRoot().Members, "");
        }

        void Collect(CSharpSource source, SyntaxList<MemberDeclarationSyntax> members, string enclosing)
        {
            foreach (var member in members)
            {
                if (member is BaseNamespaceDeclarationSyntax space)
                    Collect(source, space.Members, enclosing.Length == 0 ? space.Name.ToString() : $"{enclosing}.{space.Name}");
                else if (IsPublic(member) && Name(member) is { } name)
                {
                    if (enclosing == @namespace) declarations.Add((source, member));
                    else unread.Add(new(Place(source, member), name.Text, $"It is in the namespace {(enclosing.Length == 0 ? "of no name" : enclosing)}, and the product declares its types in {@namespace}."));
                }
            }
        }

        var own = declarations.Select(pair => Name(pair.Declaration)!.Value.Text).ToHashSet(StringComparer.Ordinal);

        // ---- Types of members ----

        TypeRef Type(TypeSyntax syntax)
        {
            switch (syntax)
            {
                case NullableTypeSyntax nullable:
                    return new OptionalRef(Type(nullable.ElementType));
                case PredefinedTypeSyntax predefined:
                    return predefined.Keyword.Kind() switch
                    {
                        SyntaxKind.BoolKeyword => new BasicRef(BasicType.Bool),
                        SyntaxKind.IntKeyword => new BasicRef(BasicType.Int32),
                        SyntaxKind.LongKeyword => new BasicRef(BasicType.Int64),
                        SyntaxKind.DoubleKeyword => new BasicRef(BasicType.Float64),
                        SyntaxKind.StringKeyword => new BasicRef(BasicType.Text),
                        _ => new DeclaredRef(Unknown, predefined.Keyword.Text, [])
                    };
                case GenericNameSyntax { Identifier.Text: "IReadOnlyList", TypeArgumentList.Arguments: [var item] }:
                    return new ListRef(Type(item));
                case IdentifierNameSyntax identifier:
                    var name = identifier.Identifier.Text;
                    if (own.Contains(name)) return new DeclaredRef(product, name, []);
                    return others.Where(other => other.Value.Contains(name)).Select(other => other.Key).ToArray() is [var owner] ? new DeclaredRef(owner, name, []) : new DeclaredRef(Unknown, name, []);
                case QualifiedNameSyntax { Right: IdentifierNameSyntax right } qualified when qualified.Left.ToString() is var space && space.EndsWith(suffix, StringComparison.Ordinal):
                    var component = space[..^suffix.Length];
                    if (component == product && own.Contains(right.Identifier.Text)) return new DeclaredRef(product, right.Identifier.Text, []);
                    if (others.TryGetValue(component, out var types) && types.Contains(right.Identifier.Text)) return new DeclaredRef(component, right.Identifier.Text, []);
                    break;
            }
            return new DeclaredRef(Unknown, syntax.ToString(), []);
        }

        Parameter Parameter(ParameterSyntax parameter) => new(parameter.Identifier.Text, parameter.Type == null ? new DeclaredRef(Unknown, "?", []) : Type(parameter.Type))
        {
            // What a method gives back through a parameter, or takes by reference, is not a plain input.
            Direction = parameter.Modifiers.Any(modifier => modifier.Kind() is SyntaxKind.OutKeyword or SyntaxKind.RefKeyword) ? ParameterDirection.Out : ParameterDirection.In,
            HasDefault = parameter.Default != null || parameter.Modifiers.Any(SyntaxKind.ParamsKeyword)
        };
        IReadOnlyList<Parameter> Parameters(BaseParameterListSyntax? list) => [.. (list?.Parameters ?? []).Select(Parameter)];

        ProductMethod Method(MethodDeclarationSyntax method) => new(method.Identifier.Text, Parameters(method.ParameterList),
            method.ReturnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword } ? null : Type(method.ReturnType))
        {
            IsStatic = method.Modifiers.Any(SyntaxKind.StaticKeyword),
            TypeParameters = [.. (method.TypeParameterList?.Parameters ?? []).Select(parameter => parameter.Identifier.Text)]
        };

        // ---- Types ----

        var types = new List<ProductType>();
        foreach (var same in declarations.GroupBy(pair => Name(pair.Declaration)!.Value.Text).OrderBy(same => same.Key, StringComparer.Ordinal))
        {
            var (source, first) = same.First();
            var type = same.Key;
            locations[type] = Place(source, Name(first)!.Value);
            void Unread(CSharpSource file, SyntaxNodeOrToken at, string subject, string reason) => unread.Add(new(Place(file, at), subject, reason));
            void Locate(CSharpSource file, string member, SyntaxToken at) => locations.TryAdd($"{type}.{member}", Place(file, at));

            if (same.Count() > 1 && !same.All(pair => pair.Declaration is ClassDeclarationSyntax declared && declared.Modifiers.Any(SyntaxKind.PartialKeyword)))
            {
                Unread(source, Name(first)!.Value, type, $"{same.Count()} declarations have this name, and they are not the parts of one partial class.");
                continue;
            }
            if (first is TypeDeclarationSyntax { TypeParameterList: not null })
            {
                Unread(source, Name(first)!.Value, type, "It has type parameters. No design of RaC has a generic type yet.");
                continue;
            }
            switch (first)
            {
                case EnumDeclarationSyntax enumeration:
                    foreach (var member in enumeration.Members) Locate(source, member.Identifier.Text, member.Identifier);
                    types.Add(new(type, TypeShape.Enum) { Cases = [.. enumeration.Members.Select(member => member.Identifier.Text)] });
                    break;

                case RecordDeclarationSyntax record when !record.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword):
                    foreach (var parameter in record.ParameterList?.Parameters ?? []) Locate(source, parameter.Identifier.Text, parameter.Identifier);
                    var (recordProperties, recordMethods, _) = Members(source, record.Members);
                    types.Add(new(type, TypeShape.Record)
                    {
                        Fields = Parameters(record.ParameterList),
                        Base = record.BaseList?.Types.FirstOrDefault() is { } extended ? Type(extended.Type) : null,
                        IsAbstract = record.Modifiers.Any(SyntaxKind.AbstractKeyword),
                        IsOpen = !record.Modifiers.Any(SyntaxKind.SealedKeyword),
                        Properties = recordProperties,
                        Methods = recordMethods
                    });
                    break;

                case InterfaceDeclarationSyntax contract:
                    var methods = new List<ProductMethod>();
                    foreach (var member in contract.Members)
                    {
                        // A member of an interface is public unless it says otherwise.
                        if (member.Modifiers.Any(modifier => modifier.Kind() is SyntaxKind.PrivateKeyword or SyntaxKind.InternalKeyword or SyntaxKind.ProtectedKeyword)) continue;
                        if (member is MethodDeclarationSyntax { TypeParameterList: null } method && !method.Modifiers.Any(SyntaxKind.StaticKeyword))
                        {
                            Locate(source, method.Identifier.Text, method.Identifier);
                            methods.Add(Method(method));
                        }
                        else Unread(source, member, $"{type}.{Name(member)?.Text ?? member.Kind().ToString()}", "RaC reads the methods of an interface: not its properties, its events, its static or generic members or its nested types.");
                    }
                    if (contract.BaseList != null) Unread(source, contract.BaseList, type, "It extends another interface. No design of RaC has that yet.");
                    types.Add(new(type, TypeShape.Interface) { Methods = methods });
                    break;

                case ClassDeclarationSyntax declared when !declared.Modifiers.Any(SyntaxKind.StaticKeyword):
                    var properties = new List<ProductProperty>();
                    var operations = new List<ProductMethod>();
                    var constructors = new List<IReadOnlyList<Parameter>>();
                    var implements = new List<TypeRef>();
                    var anyConstructor = false;
                    foreach (var (file, part) in same.Select(pair => (pair.Source, (ClassDeclarationSyntax)pair.Declaration)))
                    {
                        implements.AddRange((part.BaseList?.Types ?? []).Select(extended => Type(extended.Type)));
                        // A primary constructor is public, as its class is.
                        if (part.ParameterList != null)
                        {
                            constructors.Add(Parameters(part.ParameterList));
                            anyConstructor = true;
                        }
                        var (partProperties, partMethods, partConstructors) = Members(file, part.Members);
                        properties.AddRange(partProperties);
                        operations.AddRange(partMethods);
                        constructors.AddRange(partConstructors);
                        anyConstructor |= part.Members.OfType<ConstructorDeclarationSyntax>().Any(constructor => !constructor.Modifiers.Any(SyntaxKind.StaticKeyword));
                    }
                    // C# adds a public constructor without parameters to a class that declares none.
                    if (!anyConstructor && !declared.Modifiers.Any(SyntaxKind.AbstractKeyword)) constructors.Add([]);
                    types.Add(new(type, TypeShape.Class)
                    {
                        Implements = implements,
                        IsAbstract = declared.Modifiers.Any(SyntaxKind.AbstractKeyword),
                        IsOpen = !declared.Modifiers.Any(SyntaxKind.SealedKeyword),
                        Constructors = constructors,
                        Properties = properties,
                        Methods = operations
                    });
                    break;

                default:
                    Unread(source, Name(first)!.Value, type, first switch
                    {
                        ClassDeclarationSyntax => "It is a static class. RaC reads enumerations, records, interfaces and classes that are made.",
                        DelegateDeclarationSyntax => "It is a delegate. RaC reads enumerations, records, interfaces and classes.",
                        _ => "It is a struct. RaC reads enumerations, records, interfaces and classes."
                    });
                    break;
            }

            // The public members of a class or of a record. Those that are not public are not read.
            (List<ProductProperty> Properties, List<ProductMethod> Methods, List<IReadOnlyList<Parameter>> Constructors) Members(CSharpSource file, SyntaxList<MemberDeclarationSyntax> members)
            {
                var (properties, methods, constructors) = (new List<ProductProperty>(), new List<ProductMethod>(), new List<IReadOnlyList<Parameter>>());
                foreach (var member in members.Where(IsPublic))
                {
                    switch (member)
                    {
                        case ConstructorDeclarationSyntax constructor when !constructor.Modifiers.Any(SyntaxKind.StaticKeyword):
                            constructors.Add(Parameters(constructor.ParameterList));
                            break;
                        case PropertyDeclarationSyntax property when !property.Modifiers.Any(SyntaxKind.StaticKeyword):
                            Locate(file, property.Identifier.Text, property.Identifier);
                            var writer = property.AccessorList?.Accessors.FirstOrDefault(accessor => accessor.Kind() is SyntaxKind.SetAccessorDeclaration or SyntaxKind.InitAccessorDeclaration);
                            // An accessor with a modifier of its own, such as private set, is not for code outside.
                            properties.Add(new(property.Identifier.Text, Type(property.Type), writer == null || writer.Modifiers.Count > 0 ? PropertyAccess.Read
                                : writer.IsKind(SyntaxKind.InitAccessorDeclaration) ? PropertyAccess.Init : PropertyAccess.Write));
                            break;
                        case MethodDeclarationSyntax method:
                            Locate(file, method.Identifier.Text, method.Identifier);
                            methods.Add(Method(method));
                            break;
                        default:
                            Unread(file, member, $"{type}.{MemberName(member)}", member switch
                            {
                                BaseFieldDeclarationSyntax => "It is a public field or event. RaC reads constructors, properties and methods.",
                                BaseTypeDeclarationSyntax or DelegateDeclarationSyntax => "It is a public type inside another type. RaC reads the types of the namespace.",
                                _ => "RaC reads constructors, properties and methods: not static properties, indexers, operators or conversions."
                            });
                            break;
                    }
                }
                return (properties, methods, constructors);
            }
        }

        return new(new(product, types), locations, unread, errors);
    }

    private static bool IsPublic(MemberDeclarationSyntax member) => member.Modifiers.Any(SyntaxKind.PublicKeyword);

    private static SyntaxToken? Name(MemberDeclarationSyntax member) => member switch
    {
        BaseTypeDeclarationSyntax type => type.Identifier,
        DelegateDeclarationSyntax type => type.Identifier,
        MethodDeclarationSyntax method => method.Identifier,
        PropertyDeclarationSyntax property => property.Identifier,
        EventDeclarationSyntax happening => happening.Identifier,
        _ => null
    };

    private static string MemberName(MemberDeclarationSyntax member) => Name(member)?.Text ?? member switch
    {
        BaseFieldDeclarationSyntax field => string.Join(", ", field.Declaration.Variables.Select(variable => variable.Identifier.Text)),
        IndexerDeclarationSyntax => "this[]",
        OperatorDeclarationSyntax operation => $"operator {operation.OperatorToken.Text}",
        ConversionOperatorDeclarationSyntax conversion => $"operator {conversion.Type}",
        _ => member.Kind().ToString()
    };

    private static string Place(CSharpSource source, SyntaxNodeOrToken at) => Place(source, at.GetLocation()!.GetLineSpan().StartLinePosition);
    private static string Place(CSharpSource source, Microsoft.CodeAnalysis.Text.LinePosition at) => $"{source.Path}({at.Line + 1},{at.Character + 1})";
}
