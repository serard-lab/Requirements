using System.Text.RegularExpressions;
using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PHP;

/// <summary>
/// Writes a product's structure as the classes of a Composer package, one file per type under the product's namespace,
/// as PSR-4 finds them. PHP checks the types of values but not their generics, which PHPDoc gives PHPStan. Where PHP
/// lacks a concept:
/// <list type="bullet">
/// <item>A record becomes a final readonly class, whose constructor promotes its fields.</item>
/// <item>A property becomes a method of the same name, such as isSuccess(), and setX() when it can be set.</item>
/// <item>PHP has no overloading. The first function keeps its name, and the others add the names of their parameters.
/// A class has one constructor, and its other constructors are static functions.</item>
/// <item>A static function cannot use its class's templates, so it declares its own: T becomes T2.</item>
/// <item>An extension function becomes a method of the type that it extends, as <see cref="Lowering"/> says. One that
/// extends an async value becomes a method of a pending type, which holds an Amp future and awaits it.</item>
/// <item>A module of functions becomes a final class of static functions.</item>
/// <item>Async values are Amp futures, and a cancellation is an Amp Cancellation.</item>
/// <item>An indexer becomes item and setItem. A list or a map is IteratorAggregate and Countable, and ArrayAccess when a
/// class extends one. Out parameters are returned: alone, or after the result in an array, or as null when the
/// function says false.</item>
/// <item>Types are erased, so a type parameter that must be constructed, or whose errors are caught, is also passed as a
/// class-string: the type parameter TMaker gives the parameter $makerClass.</item>
/// </list>
/// </summary>
public sealed partial class PhpTransformer : ITransformer
{
    /// <summary>The Composer vendor of the products' packages, which the workspace takes from its own repositories only.</summary>
    public const string Vendor = "rac-local";

    /// <summary>The Composer package that gives futures and cancellations.</summary>
    public const string Amp = "amphp/amp";

    public IReadOnlyList<PlannedFile> Project(ProductModel product) => new Writer(Lowering.Extensions(product)).Files();

    /// <summary>The package of a component, without its vendor: Builder gives builder, and Shop.HTTPServer gives shop-http-server.</summary>
    public static string Package(string component)
    {
        var name = Hump().Replace(component.Replace('.', '-'), "-").Replace('_', '-').ToLowerInvariant();
        return PackageName().IsMatch(name) ? name : throw new ArgumentException($"A Composer package cannot be named {name}.", nameof(component));
    }

    /// <summary>The namespace of a component: Shop.Orders gives Shop\Orders.</summary>
    public static string Namespace(string component) => string.Join('\\', component.Split('.').Select(part => PhpLanguage.Instance.Identifier(part).Text));

    /// <summary>Whether the product's code needs Amp: it has async values or cancellations.</summary>
    public static bool UsesAmp(ProductModel product) =>
        product.Types.SelectMany(type => type.Mentions()).SelectMany(type => type.All()).Any(type => type is AsyncRef or CancellationRef);

    /// <summary>The name of a member, field or parameter: its first capitals in lower case, as ProcessPayment gives processPayment and URLMap urlMap.</summary>
    internal static string Camel(string name) => Capitals().Replace(name, match => match.Value.ToLowerInvariant(), 1);

    internal static string Pascal(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex Hump();

    [GeneratedRegex("^[A-Z]+(?=[A-Z][a-z])|^[A-Z]+")]
    private static partial Regex Capitals();

    [GeneratedRegex(@"\A[a-z][a-z0-9]*(-[a-z0-9]+)*\z")]
    private static partial Regex PackageName();

    /// <summary>A type as PHP declares it, and as PHPDoc says it to PHPStan.</summary>
    private sealed record PhpType(string Native, string Doc)
    {
        /// <summary>Whether PHPDoc says more than the declaration.</summary>
        public bool NeedsDoc => Doc != Native && !(Native.StartsWith('?') && Doc == Native[1..] + "|null");
    }

    private sealed record Argument(string Name, PhpType Type, bool HasDefault = false);

    private sealed record Member(string Name, IReadOnlyList<Argument> Parameters, PhpType? Returns)
    {
        /// <summary>Such as abstract protected, or public static.</summary>
        public string Modifiers { get; init; } = "public";
        public IReadOnlyList<string> Templates { get; init; } = [];
        public IReadOnlyList<string> Attributes { get; init; } = [];
        public string? Operation { get; init; }
        public bool IsStatic => Modifiers.Contains("static", StringComparison.Ordinal);
        public bool IsAbstract => Modifiers.StartsWith("abstract", StringComparison.Ordinal);

        /// <summary>Whether it only declares, as in an interface.</summary>
        public bool IsDeclaration { get; init; }
    }

    private sealed class Writer
    {
        private readonly ProductModel product;
        private readonly Dictionary<string, ProductType> types;
        private readonly string space;

        // The file being written: the classes of other namespaces that it uses, by their short name.
        private readonly SortedDictionary<string, string> uses = new(StringComparer.Ordinal);
        private ProductType current = null!;

        // The type parameters of the class that a static function names otherwise, as T2 for T.
        private IReadOnlyDictionary<string, string> renamed = new Dictionary<string, string>();

        public Writer(ProductModel product)
        {
            this.product = product;
            types = product.Types.ToDictionary(type => type.Name);
            space = Namespace(product.Name);
        }

        public IReadOnlyList<PlannedFile> Files()
        {
            Unique(product.Types.Select(type => type.Name.ToLowerInvariant()), $"{product.Name} has two types, which differ by case only, named");
            return [.. product.Types.Select(type => new PlannedFile($"src/{type.Name}.php", Source(type).Text.TrimEnd('\n') + "\n"))];
        }

        private Code Source(ProductType type)
        {
            uses.Clear();
            current = type;
            var declaration = type.Shape switch
            {
                TypeShape.Enum => Enumeration(type),
                TypeShape.Interface => Interface(type),
                TypeShape.Module => Functions(type),
                _ => Class(type)
            };
            var imports = uses.Count == 0 ? "" : string.Join("\n", uses.Values.Select(name => $"use {name};")) + "\n\n";
            return Code.Escaped($"<?php\n\ndeclare(strict_types=1);\n\nnamespace {space};\n\n{imports}{declaration.Text}");
        }

        // ---- Declarations ----

        private static Code Enumeration(ProductType type)
        {
            var cases = type.Cases.Select(@case => $"    case {Identifier(Pascal(@case))};");
            return Code.Escaped(type.Cases.Count == 0 ? $"enum {Identifier(type.Name)} {{}}" : $"enum {Identifier(type.Name)}\n{{\n{string.Join("\n", cases)}\n}}");
        }

        private Code Interface(ProductType type)
        {
            foreach (var method in type.Methods.Where(method => method.IsStatic))
                throw Refused($"{type.Name}.{method.Name} is static, which an interface of PHPStan cannot declare");
            var parents = Contracts(type.Implements).ToList();
            List<string> docs = [.. Templates(type.TypeParameters, type.Where), .. parents.Where(parent => parent.Arguments.Count > 0).Select(parent => $"@extends {Doc(parent)}")];
            List<string> names = [.. parents.Select(parent => Type(parent).Native)];
            if (Iterated(type) is { } item)
            {
                names.AddRange(["\\IteratorAggregate", "\\Countable"]);
                docs.Add($"@extends \\IteratorAggregate<{item.Key}, {item.Value}>");
            }
            var members = Properties(type.Properties, declaration: true).Concat(Methods(type, type.Methods, declaration: true)).ToArray();
            Unique(members.Select(member => member.Name.ToLowerInvariant()), $"{type.Name} has two members named");
            var head = $"{Block(docs, "")}interface {Identifier(type.Name)}{(names.Count == 0 ? "" : $" extends {string.Join(", ", names)}")}";
            return Code.Escaped(members.Length == 0 ? $"{head} {{}}" : $"{head}\n{{\n{string.Join("\n\n", members.Select(member => Indent(Function(member))))}\n}}");
        }

        /// <summary>A module's functions: a final class of static functions, which nothing creates.</summary>
        private Code Functions(ProductType type)
        {
            if (type.Methods.FirstOrDefault(method => !method.IsStatic) is { } instance) throw Refused($"{type.Name}.{instance.Name} is a function of a module that is not static");
            var members = Methods(type, type.Methods, declaration: false).ToArray();
            Unique(members.Select(member => member.Name.ToLowerInvariant()), $"{type.Name} has two functions named");
            string[] parts = ["private function __construct() {}", .. members.Select(Function)];
            return Code.Escaped($"final class {Identifier(type.Name)}\n{{\n{string.Join("\n\n", parts.Select(Indent))}\n}}");
        }

        /// <summary>A record, a class or an annotation: its fields, its constructors, its properties and its methods.</summary>
        private Code Class(ProductType type)
        {
            var docs = Templates(type.TypeParameters, type.Where).ToList();
            var implemented = Contracts(type.Implements).ToList();
            var names = implemented.Select(contract => Type(contract).Native).ToList();
            docs.AddRange(implemented.Where(contract => contract.Arguments.Count > 0).Select(contract => $"@implements {Doc(contract)}"));
            string? extended = null;
            var protocol = type.Base is MutableListRef or MapRef ? Iterated(type.Base) : Iterated(type);
            switch (type.Base)
            {
                case null or MutableListRef or MapRef: break;
                case DeclaredRef declared when Declaration(declared) is { Shape: TypeShape.Class }:
                    extended = Type(declared).Native;
                    if (declared.Arguments.Count > 0) docs.Add($"@extends {Doc(declared)}");
                    break;
                case ErrorRef: extended = "\\Exception"; break;
                default: throw Refused($"{type.Name} extends {type.Base}, which a PHP class cannot extend");
            }
            if (protocol is { } iterated)
            {
                names.AddRange(["\\IteratorAggregate", "\\Countable", .. type.Base is MutableListRef or MapRef ? ["\\ArrayAccess"] : Array.Empty<string>()]);
                docs.Add($"@implements \\IteratorAggregate<{iterated.Key}, {iterated.Value}>");
                if (type.Base is MutableListRef or MapRef) docs.Add($"@implements \\ArrayAccess<{iterated.Key}, {iterated.Value}>");
            }

            var own = Own(type);
            var classes = Classes(type.TypeParameters, type.Where, []).ToArray();
            var fields = type.Fields.Select(field => new Argument(Camel(field.Name), Type(field.Type, held: true))).ToArray();
            Unique(fields.Select(field => field.Name), $"{type.Name} has two fields named");
            var members = new List<Member>();
            var parts = new List<string>();
            var constructors = type.Constructors.OrderBy(parameters => parameters.Count > 0).ToList();
            if (fields.Length > 0)
            {
                // The constructor promotes the fields: a record's cannot change.
                var promoted = fields.Select(field => $"public {field.Type.Native} ${field.Name}");
                List<string> fieldDocs = [.. fields.Where(field => field.Type.NeedsDoc).Select(field => $"@param {field.Type.Doc} ${field.Name}")];
                parts.Add($"{Block(fieldDocs, "")}public function __construct({string.Join(", ", [.. classes.Select(Parameter), .. promoted])}) {{}}");
                constructors.Clear();
            }
            else
            {
                parts.Add("// The state goes here.");
                if (constructors.Count == 0)
                {
                    // Only its static functions make one. A class that others extend lets them call it.
                    if (!type.IsAbstract) parts.Add($"{(type.IsOpen ? "protected" : "private")} function __construct() {{}}");
                }
                else
                {
                    if (constructors[0].Count > 0 || classes.Length > 0) members.Add(new("__construct", [.. classes, .. Parameters(constructors[0])], null));
                    constructors.RemoveAt(0);
                }
            }
            // The other constructors are static functions: create, or with and the names of their parameters.
            foreach (var parameters in constructors)
                members.Add(Static(type, new(parameters.Count == 0 ? "create" : $"with{string.Join("And", parameters.Select(parameter => Pascal(parameter.Name)))}", parameters, own), classes));

            members.AddRange(Properties(type.Properties, declaration: false, own));
            members.AddRange(Methods(type, type.Methods, declaration: false));
            if (type.Awaits is { } awaited)
                members.Add(new("await", [new("cancellation", Type(new OptionalRef(new CancellationRef())), HasDefault: true)], Type(awaited)));

            // What an interface asks for and neither the class nor its bases show: C# implements it explicitly.
            var known = members.Where(member => !member.IsStatic).Select(member => member.Name.ToLowerInvariant()).Concat(Inherited(type)).ToHashSet();
            foreach (var contract in AllContracts(type))
            {
                var definition = types[contract.Name];
                var arguments = Arguments(contract, definition);
                var properties = definition.Properties.Select(property => property with
                {
                    Type = Lowering.Substitute(property.Type, arguments),
                    Index = [.. property.Index.Select(parameter => parameter with { Type = Lowering.Substitute(parameter.Type, arguments) })]
                });
                var methods = definition.Methods.Select(method => method with
                {
                    Parameters = [.. method.Parameters.Select(parameter => parameter with { Type = Lowering.Substitute(parameter.Type, arguments) })],
                    Returns = method.Returns == null ? null : Lowering.Substitute(method.Returns, arguments)
                });
                var missing = Properties(properties, declaration: false, own).Concat(Methods(definition, methods, declaration: false))
                    .Where(member => !known.Contains(member.Name.ToLowerInvariant())).ToArray();
                members.AddRange(missing);
                known.UnionWith(missing.Select(member => member.Name.ToLowerInvariant()));
            }
            if (protocol is { } item) members.AddRange(Protocol(item, type.Base is MutableListRef or MapRef).Where(member => !known.Contains(member.Name.ToLowerInvariant())));

            Unique(members.Where(member => !member.IsStatic).Select(member => member.Name.ToLowerInvariant()), $"{type.Name} has two members named");
            Unique(members.Where(member => member.IsStatic).Select(member => member.Name.ToLowerInvariant()), $"{type.Name} has two static functions named");
            parts.AddRange(members.Select(Function));
            var kind = type.Shape switch
            {
                TypeShape.Record => type.IsOpen ? "readonly class" : "final readonly class",
                _ when type.IsAbstract => "abstract class",
                _ => type.IsOpen ? "class" : "final class"
            };
            var attribute = type.Shape == TypeShape.Annotation ? "#[\\Attribute]\n" : "";
            var head = $"{Block(docs, "")}{attribute}{kind} {Identifier(type.Name)}{(extended == null ? "" : $" extends {extended}")}{(names.Count == 0 ? "" : $" implements {string.Join(", ", names)}")}";
            return Code.Escaped($"{head}\n{{\n{string.Join("\n\n", parts.Select(Indent))}\n}}");
        }

        /// <summary>What a list or a map does: it iterates and counts, and an object of a class that extends one is indexed.</summary>
        private IEnumerable<Member> Protocol((string Key, string Value) item, bool indexed)
        {
            yield return new("getIterator", [], new("\\Iterator", $"\\Iterator<{item.Key}, {item.Value}>"));
            yield return new("count", [], new("int", "int"));
            if (!indexed) yield break;
            yield return new("offsetExists", [new("offset", new("mixed", item.Key))], new("bool", "bool"));
            yield return new("offsetGet", [new("offset", new("mixed", item.Key))], new("mixed", item.Value));
            yield return new("offsetSet", [new("offset", new("mixed", $"{item.Key}|null")), new("value", new("mixed", item.Value))], new("void", "void"));
            yield return new("offsetUnset", [new("offset", new("mixed", item.Key))], new("void", "void"));
        }

        // ---- Members ----

        private IEnumerable<Member> Properties(IEnumerable<ProductProperty> properties, bool declaration, DeclaredRef? own = null)
        {
            foreach (var property in properties)
            {
                var type = Type(property.Type);
                var modifiers = Modifiers(property.Visibility, declaration ? Inheritance.None : property.Inheritance, isStatic: false);
                Member Make(string name, IReadOnlyList<Argument> parameters, PhpType returns) =>
                    new(name, parameters, returns) { Modifiers = modifiers, Attributes = Override(property.Inheritance, declaration), IsDeclaration = declaration };
                if (property.Index.Count > 0)
                {
                    // PHP cannot index an object of a class by several values, so the item has functions of its own.
                    var index = Parameters(property.Index);
                    yield return Make("item", index, type);
                    if (property.Access == PropertyAccess.Write) yield return Make("setItem", [.. index, new("value", type)], new("void", "void"));
                    continue;
                }
                yield return Make(Camel(property.Name), [], type);
                if (property.Access == PropertyAccess.Init && own != null)
                    yield return Make($"with{Pascal(property.Name)}", [new(Camel(property.Name), type)], new("static", Doc(own)));
                if (property.Access == PropertyAccess.Write)
                    yield return Make($"set{Pascal(property.Name)}", [new(Camel(property.Name), type)], new("void", "void"));
            }
        }

        private IEnumerable<Member> Methods(ProductType type, IEnumerable<ProductMethod> methods, bool declaration)
        {
            var own = Own(type);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var method in methods)
            {
                var camel = Camel(method.Name);
                var inputs = method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In);
                var name = used.Add(camel) ? camel : $"{camel}With{string.Join("And", inputs.Select(parameter => Pascal(parameter.Name)))}";
                if (method.IsStatic || type.Shape == TypeShape.Module)
                {
                    yield return Static(type, method with { Name = name, IsStatic = true }, []) with { Operation = method.Operation };
                    continue;
                }
                // A method of an object that returns the object's type is made to be chained.
                var chained = type.Shape == TypeShape.Class && method.Returns?.ToString() == own.ToString() && method.Returns is DeclaredRef { Component: var component } && component == product.Name;
                yield return new(name, [.. Classes(method.TypeParameters, method.Where, method.Parameters), .. Parameters(method.Parameters)],
                    chained ? new("static", "static") : Returns(method))
                {
                    Modifiers = Modifiers(method.Visibility, declaration ? Inheritance.None : method.Inheritance, isStatic: false),
                    Templates = Templates(method.TypeParameters, method.Where),
                    Attributes = Override(method.Inheritance, declaration),
                    Operation = method.Operation,
                    IsDeclaration = declaration
                };
            }
        }

        /// <summary>A static function, which names the templates of its class that it uses after its own, as T2 for T.</summary>
        private Member Static(ProductType type, ProductMethod method, IReadOnlyList<Argument> classes)
        {
            var taken = type.TypeParameters.Concat(method.TypeParameters).ToHashSet();
            string Free(string name) => taken.Contains(name) ? Free(name + "2") : name;
            var map = type.TypeParameters.ToDictionary(parameter => parameter, parameter => Free(parameter + "2"));
            var arguments = map.ToDictionary(pair => pair.Key, pair => (TypeRef)new ParameterRef(pair.Value));
            var renamedMethod = method with
            {
                Parameters = [.. method.Parameters.Select(parameter => parameter with { Type = Lowering.Substitute(parameter.Type, arguments) })],
                Returns = method.Returns == null ? null : Lowering.Substitute(method.Returns, arguments)
            };
            // PHPStan refuses a template that no parameter mentions. Such a template of the class, as E in Result<T, E>::ok(T),
            // has no value in the call, so the function gives never for it.
            var mentioned = renamedMethod.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In).Select(parameter => parameter.Type)
                .SelectMany(type => type.All()).OfType<ParameterRef>().Select(parameter => parameter.Name).ToHashSet();
            var outer = type.TypeParameters.Where(parameter => mentioned.Contains(map[parameter]) || classes.Count > 0 && IsConstructible(type.Where, parameter)).ToArray();
            var where = type.Where.Select(constraint => constraint with { Parameter = map.GetValueOrDefault(constraint.Parameter, constraint.Parameter), Bounds = [.. constraint.Bounds.Select(bound => Lowering.Substitute(bound, arguments))] });
            var previous = renamed;
            renamed = map.SelectMany(pair => new[] { pair.Key, pair.Value }.Select(name => KeyValuePair.Create(name, outer.Contains(pair.Key) ? pair.Value : "never")))
                .ToDictionary();
            try
            {
                var own = Classes([.. outer.Select(parameter => map[parameter])], [.. where], []).ToArray();
                return new(method.Name, [.. classes.Count > 0 ? own : [], .. Classes(method.TypeParameters, method.Where, method.Parameters), .. Parameters(renamedMethod.Parameters)], Returns(renamedMethod))
                {
                    Modifiers = Modifiers(method.Visibility, Inheritance.None, isStatic: true),
                    Templates = [.. Templates([.. outer.Select(parameter => map[parameter])], [.. where]), .. Templates(method.TypeParameters, method.Where)],
                    Operation = method.Operation
                };
            }
            finally { renamed = previous; }
        }

        private static bool IsConstructible(IReadOnlyList<Constraint> where, string parameter) => where.Any(constraint => constraint.Parameter == parameter && constraint.IsConstructible);

        /// <summary>The parameters that the caller gives: those that are out are returned. One with a default value takes null.</summary>
        private IReadOnlyList<Argument> Parameters(IEnumerable<Parameter> parameters) =>
            [.. parameters.Where(parameter => parameter.Direction == ParameterDirection.In).Select(parameter =>
                new Argument(Camel(parameter.Name), Type(parameter.HasDefault && parameter.Type is not OptionalRef ? new OptionalRef(parameter.Type) : parameter.Type), parameter.HasDefault))];

        /// <summary>
        /// What a function returns. Out parameters come after the result, in an array. A function that says whether it found
        /// what it gives out returns it, or null.
        /// </summary>
        private PhpType Returns(ProductMethod method)
        {
            var outs = method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.Out).ToArray();
            if (outs.Length == 0) return method.Returns is { } returns ? Type(returns) : new("void", "void");
            if (outs.Length == 1 && method.Returns is BasicRef { Type: BasicType.Bool } && outs[0].Type is not OptionalRef) return Type(new OptionalRef(outs[0].Type));
            if (outs.Length == 1 && method.Returns == null) return Type(outs[0].Type);
            return Type(new TupleRef([.. method.Returns is { } result ? [result] : Array.Empty<TypeRef>(), .. outs.Select(parameter => parameter.Type)]));
        }

        /// <summary>
        /// The classes of the type parameters that a function constructs, and of the errors that it catches when nothing else
        /// says their type: TMaker gives $makerClass.
        /// </summary>
        private IEnumerable<Argument> Classes(IReadOnlyList<string> parameters, IReadOnlyList<Constraint> where, IReadOnlyList<Parameter> given)
        {
            var mentioned = given.SelectMany(parameter => parameter.Type.All()).OfType<ParameterRef>().Select(parameter => parameter.Name).ToHashSet();
            foreach (var parameter in parameters)
            {
                var constraint = where.FirstOrDefault(constraint => constraint.Parameter == parameter);
                var stem = parameter.TrimEnd('2');
                var name = Camel((stem.Length > 1 && stem[0] == 'T' && char.IsUpper(stem[1]) ? stem[1..] : stem) + "Class");
                if (constraint?.IsConstructible == true || constraint?.Bounds.Any(bound => bound is ErrorRef) == true && !mentioned.Contains(parameter))
                    yield return new(name, new("string", $"class-string<{parameter}>"));
            }
        }

        private static string Modifiers(Visibility visibility, Inheritance inheritance, bool isStatic)
        {
            var access = visibility == Visibility.Protected ? "protected" : "public";
            var prefix = inheritance switch { Inheritance.Abstract => "abstract ", Inheritance.Sealed => "final ", _ => "" };
            return $"{prefix}{access}{(isStatic ? " static" : "")}";
        }

        private static IReadOnlyList<string> Override(Inheritance inheritance, bool declaration) =>
            !declaration && inheritance is Inheritance.Override or Inheritance.Sealed ? ["#[\\Override]"] : [];

        /// <summary>A function with its PHPDoc. A body that nobody has written throws.</summary>
        private static string Function(Member member)
        {
            var docs = new List<string>(member.Templates);
            docs.AddRange(member.Parameters.Where(parameter => parameter.Type.NeedsDoc).Select(parameter => $"@param {parameter.Type.Doc} ${parameter.Name}"));
            if (member.Returns is { NeedsDoc: true } returns) docs.Add($"@return {returns.Doc}");
            // PHPStan finds that a constructor that nobody has written does not use its parameters.
            if (member.Name == "__construct" && member.Parameters.Count > 0) docs.Add("@phpstan-ignore constructor.unusedParameter");
            var parameters = string.Join(", ", member.Parameters.Select(Parameter));
            var signature = $"{member.Modifiers} function {member.Name}({parameters}){(member.Returns is { } type ? $": {type.Native}" : "")}";
            var head = $"{Block(docs, member.Operation)}{string.Concat(member.Attributes.Select(attribute => attribute + "\n"))}{signature}";
            if (member.IsDeclaration || member.IsAbstract) return $"{head};";
            var message = member.Operation == null ? "Not yet implemented" : $"Not yet implemented: {member.Operation}";
            return $"{head}\n{{\n    throw new \\LogicException({PhpLanguage.Instance.Literal(message).Text});\n}}";
        }

        private static string Parameter(Argument parameter) => $"{parameter.Type.Native} ${parameter.Name}{(parameter.HasDefault ? " = null" : "")}";

        /// <summary>A PHPDoc block: the summary, then the tags, or nothing.</summary>
        private static string Block(IReadOnlyList<string> tags, string? summary)
        {
            if (string.IsNullOrWhiteSpace(summary)) summary = null;
            List<string> lines = [.. summary == null ? [] : new[] { PhpLanguage.Instance.Comment(summary).Text }, .. summary != null && tags.Count > 0 ? [""] : Array.Empty<string>(), .. tags];
            return lines.Count == 0 ? "" : $"/**\n{string.Join("\n", lines.Select(line => line.Length == 0 ? " *" : $" * {line}"))}\n */\n";
        }

        private List<string> Templates(IReadOnlyList<string> parameters, IReadOnlyList<Constraint> where) => [.. parameters.Select(parameter =>
        {
            var constraint = where.FirstOrDefault(constraint => constraint.Parameter == parameter);
            string[] bounds = [.. (constraint?.Bounds ?? []).Select(bound => Type(bound).Doc)];
            if (bounds.Length == 0 && constraint?.IsObject == true) bounds = ["object"];
            return $"@template {parameter}{(bounds.Length == 0 ? "" : $" of {string.Join("&", bounds)}")}";
        })];

        // ---- References to types ----

        /// <param name="held">Whether a promoted property holds the value, which cannot be callable then.</param>
        private PhpType Type(TypeRef type, bool held = false)
        {
            switch (type)
            {
                case BasicRef { Type: BasicType.Bool }: return new("bool", "bool");
                case BasicRef { Type: BasicType.Int32 or BasicType.Int64 }: return new("int", "int");
                case BasicRef { Type: BasicType.Float64 }: return new("float", "float");
                case BasicRef { Type: BasicType.Text }: return new("string", "string");
                case ParameterRef parameter: return new("mixed", renamed.GetValueOrDefault(parameter.Name, parameter.Name));
                case ListRef list: return new("array", $"list<{Type(list.Item).Doc}>");
                case MutableListRef list: return new("array", $"list<{Type(list.Item).Doc}>");
                case ArrayRef array: return new("array", $"list<{Type(array.Item).Doc}>");
                case SequenceRef sequence: return new("iterable", $"iterable<{Type(sequence.Item).Doc}>");
                case IteratorRef iterator: return new("\\Iterator", $"\\Iterator<int, {Type(iterator.Item).Doc}>");
                case MapRef map:
                    // An array's keys are integers or strings. A map of other keys is iterable.
                    var key = Type(map.Key).Doc;
                    return map.Key is BasicRef { Type: BasicType.Text or BasicType.Int32 or BasicType.Int64 } ? new("array", $"array<{key}, {Type(map.Value).Doc}>")
                        : new("iterable", $"iterable<{key}, {Type(map.Value).Doc}>");
                case EqualityRef equality:
                    var item = Type(equality.Item).Doc;
                    return held ? new("\\Closure", $"\\Closure({item}, {item}): bool") : new("callable", $"callable({item}, {item}): bool");
                case CallbackRef callback:
                    // callable(): A|null would be a callable or null, so a union that it returns takes parentheses.
                    var returned = callback.Returns is { } returns ? Type(returns).Doc : "void";
                    if (returned.Contains('|')) returned = $"({returned})";
                    var signature = $"({string.Join(", ", callback.Parameters.Select(parameter => Type(parameter).Doc))}): {returned}";
                    return held ? new("\\Closure", $"\\Closure{signature}") : new("callable", $"callable{signature}");
                case TupleRef tuple: return new("array", $"array{{{string.Join(", ", tuple.Items.Select(item => Type(item).Doc))}}}");
                case AsyncRef async: return new("\\Amp\\Future", $"\\Amp\\Future<{(async.Value is { } value ? Type(value).Doc : "null")}>");
                case CancellationRef: return new("\\Amp\\Cancellation", "\\Amp\\Cancellation");
                case AnyRef: return new("mixed", "mixed");
                case TypeInfoRef: return new("string", "class-string");
                case ErrorRef: return new("\\Throwable", "\\Throwable");
                case OptionalRef optional:
                    var inner = Type(optional.Value, held);
                    if (inner.Doc == "mixed") return inner;
                    var doc = inner.Doc.StartsWith("callable", StringComparison.Ordinal) || inner.Doc.StartsWith("\\Closure", StringComparison.Ordinal) ? $"({inner.Doc})|null" : $"{inner.Doc}|null";
                    return new(inner.Native == "mixed" ? "mixed" : $"?{inner.Native}", doc);
                case DeclaredRef declared:
                    var name = Name(declared);
                    return new(name, Doc(declared));
                default: throw Refused($"{type} has no PHP type");
            }
        }

        private string Doc(DeclaredRef type) => type.Arguments.Count == 0 ? Name(type) : $"{Name(type)}<{string.Join(", ", type.Arguments.Select(argument => Type(argument).Doc))}>";

        /// <summary>The name of a class: its short name, which the file imports from another namespace, or its full name when the short one is taken.</summary>
        private string Name(DeclaredRef type)
        {
            var name = Identifier(type.Name);
            if (type.Component == product.Name)
            {
                if (!types.ContainsKey(type.Name)) throw Refused($"{type.Name} is not one of its types");
                return name;
            }
            var full = $"{Namespace(type.Component)}\\{name}";
            if (types.ContainsKey(type.Name) || uses.TryGetValue(type.Name, out var known) && known != full) return $"\\{full}";
            uses[type.Name] = full;
            return name;
        }

        // ---- What the model says about a type ----

        private ProductType? Declaration(TypeRef type) => type is DeclaredRef declared && declared.Component == product.Name ? types.GetValueOrDefault(declared.Name) : null;

        private DeclaredRef Own(ProductType type) => Lowering.Own(product.Name, type);

        /// <summary>The interfaces of the product that a type names.</summary>
        private IEnumerable<DeclaredRef> Contracts(IEnumerable<TypeRef> named)
        {
            foreach (var contract in named.OfType<DeclaredRef>())
            {
                if (contract.Component != product.Name) throw Refused($"{current.Name} implements {contract}, an interface of {contract.Component}");
                yield return contract;
            }
        }

        /// <summary>The interfaces that a type implements, with those that they inherit, and the arguments that the type gives them.</summary>
        private List<DeclaredRef> AllContracts(ProductType type)
        {
            var found = new List<DeclaredRef>();
            void Add(DeclaredRef contract)
            {
                var definition = types[contract.Name];
                if (found.Any(known => known.ToString() == contract.ToString())) return;
                found.Add(contract);
                foreach (var parent in definition.Implements.OfType<DeclaredRef>()) Add((DeclaredRef)Lowering.Substitute(parent, Arguments(contract, definition)));
            }
            foreach (var contract in type.Implements.OfType<DeclaredRef>()) Add(contract);
            return found;
        }

        /// <summary>The key and the item of the list, sequence or map that a type is, through what it implements or what its interfaces inherit.</summary>
        private (string Key, string Value)? Iterated(ProductType type)
        {
            IEnumerable<TypeRef> inherited = AllContracts(type).SelectMany(contract =>
            {
                var definition = types[contract.Name];
                return definition.Implements.Select(parent => Lowering.Substitute(parent, Arguments(contract, definition)));
            });
            return type.Implements.Concat(inherited).Select(Iterated).FirstOrDefault(item => item != null);
        }

        private (string Key, string Value)? Iterated(TypeRef type) => type switch
        {
            MutableListRef list => ("int", Type(list.Item).Doc),
            SequenceRef sequence => ("int", Type(sequence.Item).Doc),
            ListRef list => ("int", Type(list.Item).Doc),
            MapRef map => (Type(map.Key).Doc, Type(map.Value).Doc),
            _ => null
        };

        /// <summary>The names, in lower case, of the methods that a class has from the classes of the product that it extends.</summary>
        private IEnumerable<string> Inherited(ProductType type)
        {
            for (var parent = Declaration(type.Base ?? new AnyRef()); parent != null; parent = Declaration(parent.Base ?? new AnyRef()))
            {
                foreach (var member in Properties(parent.Properties, declaration: true).Concat(Methods(parent, parent.Methods.Where(method => !method.IsStatic), declaration: true)))
                    yield return member.Name.ToLowerInvariant();
                foreach (var contract in AllContracts(parent))
                    foreach (var member in Properties(types[contract.Name].Properties, declaration: true).Concat(Methods(types[contract.Name], types[contract.Name].Methods, declaration: true)))
                        yield return member.Name.ToLowerInvariant();
                if (parent.Base is MutableListRef or MapRef || Iterated(parent) != null) foreach (var name in new[] { "getiterator", "count" }) yield return name;
            }
        }

        private static Dictionary<string, TypeRef> Arguments(DeclaredRef type, ProductType definition) =>
            definition.TypeParameters.Zip(type.Arguments).ToDictionary(pair => pair.First, pair => pair.Second);

        // ---- Text ----

        private static string Indent(string text) => string.Join("\n", text.Split('\n').Select(line => line.Length == 0 ? line : "    " + line));

        private static string Identifier(string name) => PhpLanguage.Instance.Identifier(name).Text;

        private static void Unique(IEnumerable<string> names, string problem)
        {
            if (names.GroupBy(name => name).FirstOrDefault(same => same.Count() > 1) is { } twice) throw Refused($"{problem} {twice.Key}");
        }

        private static ArgumentException Refused(string reason) => new($"The product cannot be written in PHP: {reason}.");
    }
}
