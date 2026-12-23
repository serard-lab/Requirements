using System.Text.RegularExpressions;
using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.TypeScript;

/// <summary>
/// Writes a product's structure as the sources of an npm package, with one module per type. Where TypeScript lacks a
/// concept, or the workspace's settings forbid it:
/// <list type="bullet">
/// <item>An enumeration becomes a constant object and a type of the same name, because erasableSyntaxOnly forbids enum.</item>
/// <item>An interface without members names a closed family, so it becomes the union of its members. Other interfaces
/// stay interfaces.</item>
/// <item>A record becomes a class with read-only fields, which its constructor sets.</item>
/// <item>A class has one constructor. The others become static functions, named as overloads are.</item>
/// <item>TypeScript has no overloading. The first function keeps its name, and the others add the names of their
/// parameters.</item>
/// <item>A static function cannot use its class's type parameters, so it declares those that it needs.</item>
/// <item>An extension function becomes a method of the type that it extends, as <see cref="Lowering"/> says. One that
/// extends an async value becomes a method of a pending type, which can be awaited because it is PromiseLike.</item>
/// <item>A module of functions is a module, which the package exports as a namespace.</item>
/// <item>An indexer becomes item and setItem. Out parameters are returned: alone, or after the result in a tuple, or as
/// undefined when the function says false.</item>
/// <item>Types are erased, so a type parameter that must be constructed, or whose errors are caught, is also passed as a
/// class: the type parameter TMaker gives the parameter makerClass.</item>
/// <item>TypeScript refuses a type parameter that nothing uses, unless its name begins with _, which it then gets.</item>
/// </list>
/// A 64-bit integer is a bigint, because a number holds only 53 bits exactly.
/// </summary>
public sealed partial class TypeScriptTransformer : ITransformer
{
    /// <summary>The npm scope of the products' packages, which the workspace's .npmrc keeps off npmjs.org.</summary>
    public const string Scope = "@rac-local";

    // Static members that every class has already, so a static function of the product cannot take their name.
    private static readonly HashSet<string> FunctionMembers = ["arguments", "caller", "length", "name", "prototype"];

    public IReadOnlyList<PlannedFile> Project(ProductModel product) => new Writer(Lowering.Extensions(product)).Files();

    /// <summary>The package of a component, without its scope: Builder gives builder, and Shop.HTTPServer gives shop-http-server.</summary>
    /// <exception cref="ArgumentException">npm would not accept the name.</exception>
    public static string Package(string component)
    {
        var name = Kebab(component.Replace('.', '-'));
        return PackageName().IsMatch(name) ? name : throw new ArgumentException($"An npm package cannot be named {name}.", nameof(component));
    }

    /// <summary>A name in kebab case: IsOk gives is-ok, and HTTPServer gives http-server.</summary>
    public static string Kebab(string name) => Hump().Replace(name, "-").Replace('_', '-').ToLowerInvariant();

    /// <summary>A name in camel case: IsOk gives isOk, and HTTPServer gives httpServer.</summary>
    public static string Camel(string name) => Capitals().Replace(name, match => match.Value.ToLowerInvariant(), 1);

    /// <summary>
    /// The name of a member or a parameter. A member named constructor would be the class's constructor, and a member
    /// named then would make every object of the class a thenable, which await and Promise.resolve call.
    /// </summary>
    public static string MemberName(string name)
    {
        var camel = Camel(name);
        return camel is "constructor" or "then" ? camel + "_" : camel;
    }

    /// <summary>
    /// A type of a field as the generator writes it, such as readonly number[]: rac design patch writes it the same way.
    /// Null for a type that names a type of a product, which a file must import: the patch does not write imports.
    /// </summary>
    public static string? Written(TypeRef type) => type switch
    {
        BasicRef { Type: BasicType.Bool } => "boolean",
        BasicRef { Type: BasicType.Int32 or BasicType.Float64 } => "number",
        BasicRef { Type: BasicType.Int64 } => "bigint",
        BasicRef { Type: BasicType.Text } => "string",
        ListRef list => Written(list.Item) is { } item ? $"readonly {(list.Item is OptionalRef or ListRef ? $"({item})" : item)}[]" : null,
        OptionalRef optional => Written(optional.Value) is { } value ? $"{value} | undefined" : null,
        _ => null
    };

    /// <summary>The module of a type, without .ts: RequestPayment gives request-payment. A type named Index takes index-type, since index.ts is the package's.</summary>
    public static string ModuleOf(string type)
    {
        var name = Kebab(type);
        return name == "index" ? "index-type" : name;
    }

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex Hump();

    [GeneratedRegex("^[A-Z]+(?=[A-Z][a-z])|^[A-Z]+")]
    private static partial Regex Capitals();

    [GeneratedRegex(@"\A[a-z][a-z0-9]*(-[a-z0-9]+)*\z")]
    private static partial Regex PackageName();

    [GeneratedRegex(@"[A-Za-z_$][A-Za-z0-9_$]*")]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"\A[A-Za-z_$][A-Za-z0-9_$.]*\z")]
    private static partial Regex SimpleType();

    private sealed record Argument(string Name, Code Type, bool IsOptional = false);

    /// <param name="Kind">What comes before the name, such as get, set or export function.</param>
    private sealed record Member(string Name, Code Kind, Code Generic, IReadOnlyList<Argument> Parameters, Code? Returns)
    {
        public bool IsStatic { get; init; }
        public bool IsSetter => Kind.Text.StartsWith("set", StringComparison.Ordinal);

        /// <summary>protected, which comes first.</summary>
        public Code Access { get; init; } = Code.Empty;

        /// <summary>abstract or override, which come after static.</summary>
        public Code Inheritance { get; init; } = Code.Empty;

        public bool IsAsync { get; init; }
        public bool IsAbstract => Inheritance.Text.StartsWith("abstract", StringComparison.Ordinal);

        /// <summary>Whether it is a property of an interface, which has a type and no parameters.</summary>
        public bool IsProperty { get; init; }
        public string? Operation { get; init; }

        /// <summary>Statements that come before the others, such as the call to the constructor of the base class.</summary>
        public IReadOnlyList<Code> Prologue { get; init; } = [];

        /// <summary>The statements of the body, or null when nobody has written them.</summary>
        public IReadOnlyList<Code>? Body { get; init; }
    }

    private sealed class Writer
    {
        private static readonly Code This = Code.Of($"this");
        private static readonly Code Iterator = Code.Of($"[Symbol.iterator]");

        private readonly ProductModel product;
        private readonly Dictionary<string, ProductType> types;

        // The local names of the types of other products whose names are taken, such as OtherResult for Result of Other.
        private readonly Dictionary<(string Component, string Name), string> aliases = [];
        private readonly Code error;

        // The file being written: the imports by module, with whether they are of types only.
        private readonly SortedDictionary<string, SortedSet<string>> packages = new(StringComparer.Ordinal);
        private readonly SortedDictionary<string, (string Name, bool TypeOnly)> modules = new(StringComparer.Ordinal);
        private ProductType current = null!;

        public Writer(ProductModel product)
        {
            this.product = product;
            types = product.Types.ToDictionary(type => type.Name);
            var parameters = product.Types.SelectMany(type => type.TypeParameters.Concat(type.Methods.SelectMany(method => method.TypeParameters))).ToHashSet();
            if (types.Keys.FirstOrDefault(parameters.Contains) is { } shadowed) throw Refused($"a type parameter is named {shadowed}, as a type of the product is");
            var others = product.Types.SelectMany(type => type.Mentions()).SelectMany(type => type.All()).OfType<DeclaredRef>().Where(type => type.Component != product.Name)
                .Select(type => (type.Component, type.Name)).Distinct().ToArray();
            string[] names = [.. types.Keys, .. others.Select(type => type.Name)];
            foreach (var other in others.Where(other => parameters.Contains(other.Name) || names.Count(name => name == other.Name) > 1))
            {
                var alias = other.Component.Replace(".", "") + other.Name;
                aliases[other] = !names.Contains(alias) && !parameters.Contains(alias) && aliases.Values.All(known => known != alias) ? alias
                    : throw Refused($"{other.Name} of {other.Component} has no name left in the product");
            }
            // A type of the product named Error would replace the one that unwritten functions throw.
            error = names.Contains("Error") || parameters.Contains("Error") ? Code.Of($"globalThis.Error") : Code.Of($"Error");
        }

        public IReadOnlyList<PlannedFile> Files()
        {
            var files = product.Types.Select(type => (Name: Module(type), Type: type)).OrderBy(file => file.Name, StringComparer.Ordinal).ToArray();
            Unique(files.Select(file => file.Name), $"{product.Name} has two types in module");
            var about = product.Description.Length > 0 ? product.Description : $"The product {product.Name}.";
            var index = Code.Of($"""
                /**
                 * {TypeScriptLanguage.Instance.Comment(about)}
                 * @packageDocumentation
                 */

                {Lines(files.Select(file => Export(file.Type, file.Name)))}
                """);
            return [File("src/index.ts", index), .. files.Select(file => File($"src/{file.Name}.ts", Source(file.Type)))];
        }

        private static Code Export(ProductType type, string module) => type.Shape == TypeShape.Module
            ? Code.Of($"export * as {Identifier(type.Name)} from {Literal($"./{module}.ts")};")
            : Code.Of($"export {(IsTypeOnly(type) ? Code.Of($"type ") : Code.Empty)}{{ {Identifier(type.Name)} }} from {Literal($"./{module}.ts")};");

        private static PlannedFile File(string path, Code content) => new(path, content.Text.TrimEnd('\n') + "\n");

        private static string Module(ProductType type) => ModuleOf(type.Name);

        private Code Source(ProductType type)
        {
            packages.Clear();
            modules.Clear();
            current = type;
            var declaration = type.Shape switch
            {
                TypeShape.Enum => Enumeration(type),
                TypeShape.Interface => IsFamily(type) ? Family(type) : Interface(type),
                TypeShape.Module => Functions(type),
                _ => Class(type)
            };
            // The packages of other products come first, then the modules of this one.
            var external = packages.SelectMany(package => new[] { Import(package.Value, package.Key, typeOnly: true) });
            var local = modules.Select(module => Import([module.Value.Name], module.Key, module.Value.TypeOnly));
            var groups = new[] { external, local }.Select(group => group.ToArray()).Where(group => group.Length > 0).Select(group => Code.Of($"{Lines(group)}\n\n"));
            return Code.Of($"{Code.Join(Code.Empty, groups)}{declaration}");
        }

        private static Code Import(IEnumerable<string> names, string module, bool typeOnly)
        {
            var head = typeOnly ? Code.Of($"import type") : Code.Of($"import");
            Code[] all = [.. names.Select(name => name.Split(" as ") is [var original, var alias] ? Code.Of($"{Identifier(original)} as {Identifier(alias)}") : Identifier(name))];
            var line = Code.Of($"{head} {{ {List(all)} }} from {Literal(module)};");
            return line.Text.Length <= TypeScriptLanguage.Width ? line
                : Code.Of($"{head} {{\n{Lines(all.Select(name => Code.Of($"  {name},")))}\n}} from {Literal(module)};");
        }

        // ---- Declarations ----

        private static Code Enumeration(ProductType type)
        {
            var name = Identifier(type.Name);
            var values = type.Cases.Count == 0 ? Code.Of($"{{}}")
                : Code.Of($"{{\n{Lines(type.Cases.Select(@case => Code.Of($"  {Identifier(@case)}: {Literal(@case)},")))}\n}}");
            // Prettier puts the type on a line of its own when the alias does not fit on one.
            var alias = Code.Of($"export type {name} = (typeof {name})[keyof typeof {name}];");
            if (alias.Text.Length > TypeScriptLanguage.Width) alias = Code.Of($"export type {name} =\n  (typeof {name})[keyof typeof {name}];");
            return Code.Of($"""
                export const {name} = {values} as const;

                {alias}
                """);
        }

        /// <summary>The union of the types that name the interface.</summary>
        private Code Family(ProductType type)
        {
            Code[] members = [.. Members(type).Select(member => Path(Own(member)))];
            var head = Code.Of($"export type {Identifier(type.Name)} =");
            var line = Code.Of($"{head} {Code.Join(Code.Of($" | "), members)};");
            return line.Text.Length <= TypeScriptLanguage.Width ? line : Code.Of($"{head}\n{Lines(members.Select(member => Code.Of($"  | {member}")))};");
        }

        private Code Interface(ProductType type)
        {
            foreach (var method in type.Methods.Where(method => method.IsStatic))
                throw Refused($"{type.Name}.{method.Name} is static, which an interface cannot declare");
            var parents = Contracts(type, type.Implements).Select(Path).ToList();
            if (Iterated(type) is { } item) parents.Add(Code.Of($"Iterable<{item}>"));
            var members = Properties(type.Properties, inInterface: true).Concat(Methods(type, type.Methods, inInterface: true)).ToArray();
            Unique(members.Select(member => member.Name), $"{type.Name} has two members named");
            Code[] clauses = parents.Count == 0 ? [] : [Code.Of($"extends {List(parents)}")];
            var head = Heading(Code.Of($"export interface {Identifier(type.Name)}"), Declared(type, members, parents), clauses, members.Length == 0 ? "{}" : "{");
            return members.Length == 0 ? head
                : Code.Of($"{head}\n{Lines(members.Select(member => Indent(Signature(member, Code.Of($";"), depth: 1))))}\n}}");
        }

        /// <summary>A module's functions, which the package exports as a namespace.</summary>
        private Code Functions(ProductType type)
        {
            if (type.Methods.FirstOrDefault(method => !method.IsStatic) is { } instance) throw Refused($"{type.Name}.{instance.Name} is a function of a module that is not static");
            var functions = Named(type.Methods).Select(pair => Method(type, pair.Method with { IsStatic = false }, pair.Name, inInterface: false) with { Kind = Code.Of($"export function ") }).ToArray();
            Unique(functions.Select(function => function.Name), $"{type.Name} has two functions named");
            return Code.Join(Code.Of($"\n\n"), functions.Select(function => Implementation(function, depth: 0)));
        }

        /// <summary>A record, a class or an annotation: its fields, its constructors, its properties and its methods.</summary>
        private Code Class(ProductType type)
        {
            var own = Own(type);
            var extended = Extended(type);
            var contracts = Contracts(type, type.Implements).Select(Path).ToList();
            if (type.Awaits is { } awaited) contracts.Add(Code.Of($"PromiseLike<{Type(awaited)}>"));
            // The constructor of a derived class calls the one of its base, which must need nothing.
            Code[] prologue = extended == null ? [] : [Code.Of($"super();")];
            if (type.Base is DeclaredRef @base && Declaration(@base) is { } parent && parent.Constructors.Count > 0 && parent.Constructors.All(parameters => parameters.Count > 0))
                throw Refused($"{type.Name} extends {parent.Name}, whose constructors all need arguments");

            var fields = type.Fields.Select(field => new Argument(Name(field.Name), Type(field.Type))).ToArray();
            Unique(fields.Select(field => field.Name), $"{type.Name} has two fields named");
            var parts = new List<Code>
            {
                fields.Length == 0 ? Code.Of($"// The state goes here.") : Lines(fields.Select(field => Code.Of($"readonly {Identifier(field.Name)}: {field.Type};")))
            };

            // A type parameter that must be constructed is also a class, which each constructor takes.
            var classes = Classes(type.TypeParameters, type.Where, []).ToArray();
            var members = new List<Member>();
            var constructors = type.Constructors.OrderBy(parameters => parameters.Count > 0).ToList();
            if (fields.Length > 0)
                members.Add(new("constructor", Code.Empty, Code.Empty, [.. classes, .. fields], null)
                {
                    Prologue = prologue,
                    Body = [.. prologue, .. classes.Select(value => Code.Of($"void {Identifier(value.Name)};")), .. fields.Select(field => Code.Of($"this.{Identifier(field.Name)} = {Identifier(field.Name)};"))]
                });
            else if (constructors.Count == 0)
            {
                // Only its static functions make one. A class that others extend lets them call it.
                if (!type.IsAbstract)
                    parts.Add(Code.Of($"{(type.IsOpen ? Code.Of($"protected") : Code.Of($"private"))} constructor() {{{(extended == null ? Code.Empty : Code.Of($"\n  super();\n"))}}}"));
            }
            else
            {
                // A class without a constructor has one without parameters.
                if (constructors[0].Count > 0 || classes.Length > 0)
                    members.Add(new("constructor", Code.Empty, Code.Empty, [.. classes, .. Parameters(constructors[0])], null) { Prologue = prologue });
                constructors.RemoveAt(0);
            }
            // The other constructors are static functions: create, or with and the names of their parameters.
            foreach (var parameters in constructors)
                members.Add(Static(type, new(parameters.Count == 0 ? "create" : $"with{string.Join("And", parameters.Select(parameter => Pascal(parameter.Name)))}", parameters, own), classes));

            members.AddRange(Properties(type.Properties, inInterface: false, own));
            members.AddRange(Methods(type, type.Methods, inInterface: false));
            if (type.Awaits is { } value) members.Add(Then(type, value));

            // What an interface asks for and neither the class nor its bases show: C# implements it explicitly.
            var known = fields.Select(field => field.Name).Concat(members.Where(member => !member.IsStatic).Select(member => member.Name)).Concat(Inherited(type)).ToHashSet();
            foreach (var contract in AllContracts(type))
            {
                var definition = types[contract.Name];
                var arguments = Arguments(contract, definition);
                var properties = definition.Properties.Where(property => !known.Contains(PropertyName(property)))
                    .Select(property => property with { Type = Lowering.Substitute(property.Type, arguments), Index = [.. property.Index.Select(parameter => parameter with { Type = Lowering.Substitute(parameter.Type, arguments) })] });
                var methods = definition.Methods.Select(method => method with
                {
                    Parameters = [.. method.Parameters.Select(parameter => parameter with { Type = Lowering.Substitute(parameter.Type, arguments) })],
                    Returns = method.Returns == null ? null : Lowering.Substitute(method.Returns, arguments)
                });
                var missing = Properties(properties, inInterface: false, own).Concat(Methods(definition, methods, inInterface: false).Where(method => !known.Contains(method.Name))).ToArray();
                members.AddRange(missing);
                known.UnionWith(missing.Select(member => member.Name));
            }
            // A list or a map that the class does not extend is iterated through it.
            if (extended == null && Iterated(type) is { } item && !known.Contains(Iterator.Text))
                members.Add(new(Iterator.Text, Code.Empty, Code.Empty, [], Code.Of($"Iterator<{item}>")));

            Unique(fields.Select(field => field.Name).Concat(members.Where(member => !member.IsStatic && !member.IsSetter).Select(member => member.Name)), $"{type.Name} has two members named");
            Unique(members.Where(member => member.IsStatic).Select(member => member.Name), $"{type.Name} has two static functions named");
            var generic = Declared(type, members.Where(member => !member.IsStatic), [.. contracts, .. extended == null ? [] : new[] { extended }, .. fields.Select(field => field.Type)]);
            parts.AddRange(members.Select(member => Implementation(member, depth: 1)));
            var name = Code.Of($"export {(type.IsAbstract ? Code.Of($"abstract ") : Code.Empty)}class {Identifier(type.Name)}");
            Code[] clauses = [.. extended == null ? [] : new[] { Code.Of($"extends {extended}") }, .. contracts.Count == 0 ? [] : new[] { Code.Of($"implements {List(contracts)}") }];
            return Code.Of($"{Heading(name, generic, clauses, "{")}\n{Code.Join(Code.Of($"\n\n"), parts.Select(Indent))}\n}}");
        }

        /// <summary>
        /// The head of a class or an interface and its opening brace, as Prettier writes it. It stays on one line when it fits.
        /// Several clauses go on lines of their own, and the brace too. Otherwise Prettier breaks the first group that does not
        /// fit before the next place where it can break: the type parameters, or the arguments of the clause's type. A type
        /// argument that is a plain name never breaks, and a type parameter list that breaks ends each one with a comma.
        /// </summary>
        private static Code Heading(Code prefix, IReadOnlyList<Code> parameters, IReadOnlyList<Code> clauses, string open)
        {
            var generic = parameters.Count == 0 ? "" : $"<{string.Join(", ", parameters.Select(parameter => parameter.Text))}>";
            var line = $"{prefix.Text}{generic}{string.Concat(clauses.Select(clause => " " + clause.Text))} {open}";
            if (line.Length <= TypeScriptLanguage.Width) return Code.Escaped(line);
            if (clauses.Count > 1) return Code.Escaped($"{prefix.Text}{generic}\n{string.Join("\n", clauses.Select(clause => "  " + clause.Text))}\n{open}");
            var clause = clauses.Count == 1 ? " " + clauses[0].Text : "";
            var (start, end) = (clause.IndexOf('<'), clause.LastIndexOf('>'));
            var argument = start > 0 && end > start ? clause[(start + 1)..end] : null;
            var breakable = argument != null && !SimpleType().IsMatch(argument) && !TopLevelComma(argument);
            var first = $"{prefix.Text}{generic}{(breakable ? clause[..(start + 1)] : $"{clause} {open}")}";
            if (parameters.Count > 0 && first.Length > TypeScriptLanguage.Width)
                return Code.Escaped($"{prefix.Text}<\n{string.Join("\n", parameters.Select(parameter => $"  {parameter.Text},"))}\n>{clause} {open}");
            return breakable ? Code.Escaped($"{prefix.Text}{generic}{clause[..(start + 1)]}\n  {argument}\n{clause[end..]} {open}") : Code.Escaped(line);
        }

        private static bool TopLevelComma(string arguments)
        {
            var depth = 0;
            foreach (var c in arguments)
            {
                if (c is '<' or '(' or '[') depth++;
                else if (c is '>' or ')' or ']') depth--;
                else if (c == ',' && depth == 0) return true;
            }
            return false;
        }

        /// <summary>What a pending type does to be awaited.</summary>
        private Member Then(ProductType type, TypeRef awaited)
        {
            string Free(string name) => type.TypeParameters.Contains(name) ? Free(name + "_") : name;
            // Short names, as the lines of the callbacks are long.
            var (fulfilled, rejected) = (Identifier(Free("F")), Identifier(Free("R")));
            return new("then", Code.Empty, Code.Of($"<{fulfilled}, {rejected}>"),
                [new("onfulfilled", Code.Of($"(value: {Type(awaited)}) => {fulfilled} | PromiseLike<{fulfilled}>"), IsOptional: true),
                    new("onrejected", Code.Of($"(reason: unknown) => {rejected} | PromiseLike<{rejected}>"), IsOptional: true)],
                Code.Of($"PromiseLike<{fulfilled} | {rejected}>"));
        }

        // ---- Members ----

        private IEnumerable<Member> Properties(IEnumerable<ProductProperty> properties, bool inInterface, DeclaredRef? own = null)
        {
            foreach (var property in properties)
            {
                var type = Type(property.Type);
                var modifiers = new Member("", Code.Empty, Code.Empty, [], null) { Access = Access(property.Visibility), Inheritance = inInterface ? Code.Empty : Inheritance(property.Inheritance) };
                if (property.Index.Count > 0)
                {
                    // TypeScript cannot index an object of a class, so the item has functions of its own.
                    var index = Parameters(property.Index);
                    yield return modifiers with { Name = "item", Parameters = index, Returns = type };
                    if (property.Access == PropertyAccess.Write)
                        yield return modifiers with { Name = "setItem", Parameters = [.. index, new("value", type)], Returns = Code.Of($"void") };
                    continue;
                }
                var name = Name(property.Name);
                if (inInterface)
                {
                    yield return new(name, property.Access == PropertyAccess.Write ? Code.Empty : Code.Of($"readonly "), Code.Empty, [], type) { IsProperty = true };
                    continue;
                }
                yield return modifiers with { Name = name, Kind = Code.Of($"get "), Returns = type };
                if (property.Access == PropertyAccess.Init)
                    yield return modifiers with { Name = $"with{Pascal(property.Name)}", Parameters = [new(name, type)], Returns = Path(own!) };
                if (property.Access == PropertyAccess.Write)
                    yield return modifiers with { Name = name, Kind = Code.Of($"set "), Parameters = [new(name, type)] };
            }
        }

        private static string PropertyName(ProductProperty property) => property.Index.Count > 0 ? "item" : Name(property.Name);

        private IEnumerable<Member> Methods(ProductType type, IEnumerable<ProductMethod> methods, bool inInterface)
        {
            foreach (var (method, name) in Named(methods))
            {
                if (method.IsStatic)
                {
                    yield return Static(type, method with { Name = name }, []) with { Operation = method.Operation, Access = Access(method.Visibility) };
                    continue;
                }
                yield return Method(type, method, name, inInterface);
            }
        }

        private Member Method(ProductType type, ProductMethod method, string name, bool inInterface)
        {
            // A method of an object that returns the object's type is made to be chained. A pending value is not: like the
            // promise it waits for, it gives a new one.
            var own = Own(type);
            var chained = type.Shape == TypeShape.Class && type.Awaits == null && method.Returns?.ToString() == own.ToString() && method.Returns is DeclaredRef { Component: var component } && component == product.Name;
            var classes = Classes(method.TypeParameters, method.Where, method.Parameters);
            var inheritance = inInterface ? Code.Empty : Inheritance(method.Inheritance);
            return new(name, Code.Empty, Generic(method.TypeParameters, method.Where), [.. classes, .. Parameters(method.Parameters)], chained ? This : Returns(method))
            {
                Operation = method.Operation,
                Access = Access(method.Visibility),
                Inheritance = inheritance,
                // An async function that someone writes awaits. Nothing can be awaited in a declaration.
                IsAsync = !inInterface && method.Inheritance != RaC.Scaffold.Model.Inheritance.Abstract && method.Returns is AsyncRef && !method.Parameters.Any(parameter => parameter.Direction == ParameterDirection.Out)
            };
        }

        /// <summary>A static function, which declares the type parameters of its class that it uses, before its own.</summary>
        private Member Static(ProductType type, ProductMethod method, IReadOnlyList<Argument> classes)
        {
            var mentioned = method.Parameters.Select(parameter => parameter.Type).Append(method.Returns).OfType<TypeRef>()
                .SelectMany(mentioned => mentioned.All()).OfType<ParameterRef>().Select(parameter => parameter.Name).ToHashSet();
            if (classes.Count > 0) mentioned.UnionWith(type.TypeParameters.Where(parameter => type.Where.Any(constraint => constraint.Parameter == parameter && constraint.IsConstructible)));
            if (method.TypeParameters.FirstOrDefault(type.TypeParameters.Contains) is { } twice) throw Refused($"{type.Name}.{method.Name} declares {twice} again");
            var name = FunctionMembers.Contains(method.Name) ? method.Name + "_" : method.Name;
            string[] parameters = [.. type.TypeParameters.Where(mentioned.Contains), .. method.TypeParameters];
            return new(name, Code.Empty, Generic(parameters, [.. type.Where, .. method.Where]), [.. classes, .. Classes(method.TypeParameters, method.Where, method.Parameters), .. Parameters(method.Parameters)], Returns(method))
            {
                IsStatic = true
            };
        }

        /// <summary>The first item with a name keeps it. The next ones add their parameters: find, then findWithKeyAndOrder.</summary>
        private static IEnumerable<(ProductMethod Method, string Name)> Named(IEnumerable<ProductMethod> methods)
        {
            var used = new HashSet<string>();
            foreach (var method in methods)
            {
                var name = Name(method.Name);
                var inputs = method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In);
                yield return (method, used.Add(name) ? name : $"{name}With{string.Join("And", inputs.Select(parameter => Pascal(parameter.Name)))}");
            }
        }

        /// <summary>The parameters that the caller gives: those that are out are returned.</summary>
        private IReadOnlyList<Argument> Parameters(IEnumerable<Parameter> parameters) =>
            [.. parameters.Where(parameter => parameter.Direction == ParameterDirection.In).Select(parameter => new Argument(Name(parameter.Name), Type(parameter.Type), parameter.HasDefault))];

        /// <summary>
        /// What a function returns. Out parameters come after the result, in a tuple. A function that says whether it found
        /// what it gives out returns it, or undefined.
        /// </summary>
        private Code Returns(ProductMethod method)
        {
            var outs = method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.Out).ToArray();
            if (outs.Length == 0) return method.Returns is { } returns ? Type(returns) : Code.Of($"void");
            if (outs.Length == 1 && method.Returns is BasicRef { Type: BasicType.Bool } && outs[0].Type is not OptionalRef) return Type(new OptionalRef(outs[0].Type));
            if (outs.Length == 1 && method.Returns == null) return Type(outs[0].Type);
            return Code.Of($"[{List([.. method.Returns is { } result ? [Type(result)] : Array.Empty<Code>(), .. outs.Select(parameter => Type(parameter.Type))])}]");
        }

        /// <summary>
        /// The classes of the type parameters that a function constructs, and of the errors that it catches when nothing else
        /// says their type: TMaker gives makerClass.
        /// </summary>
        private IEnumerable<Argument> Classes(IReadOnlyList<string> parameters, IReadOnlyList<Constraint> where, IReadOnlyList<Parameter> given)
        {
            var mentioned = given.SelectMany(parameter => parameter.Type.All()).OfType<ParameterRef>().Select(parameter => parameter.Name).ToHashSet();
            foreach (var parameter in parameters)
            {
                var constraint = where.FirstOrDefault(constraint => constraint.Parameter == parameter);
                var name = Camel((parameter.Length > 1 && parameter[0] == 'T' && char.IsUpper(parameter[1]) ? parameter[1..] : parameter) + "Class");
                if (constraint?.IsConstructible == true) yield return new(name, Code.Of($"new () => {Identifier(parameter)}"));
                else if (constraint?.Bounds.Any(bound => bound is ErrorRef) == true && !mentioned.Contains(parameter))
                    yield return new(name, Code.Of($"abstract new (...args: never[]) => {Identifier(parameter)}"));
            }
        }

        /// <param name="depth">The level of indentation of the function: 1 in a class.</param>
        private Code Implementation(Member member, int depth)
        {
            var operation = member.Operation == null ? Code.Empty : Code.Of($"/** {TypeScriptLanguage.Instance.Comment(member.Operation)} */\n");
            if (member.IsAbstract) return Code.Of($"{operation}{Signature(member, Code.Of($";"), depth)}");
            var message = member.Operation == null ? "Not yet implemented" : $"Not yet implemented: {member.Operation}";
            // Prettier puts the message on a line of its own when it does not fit.
            var thrown = Code.Of($"throw new {error}({Literal(message)});");
            if ((depth + 1) * 2 + thrown.Text.Length > TypeScriptLanguage.Width) thrown = Code.Of($"throw new {error}(\n  {Literal(message)},\n);");
            var body = member.Body ?? [.. member.Prologue, .. member.Parameters.Select(parameter => Code.Of($"void {Identifier(parameter.Name)};")), thrown];
            return Code.Of($$"""
                {{operation}}{{Signature(member, Code.Of($" {{"), depth)}}
                {{Indent(Lines(body))}}
                }
                """);
        }

        /// <summary>A signature on one line when Prettier keeps it there, at one level of indentation, or with one parameter per line.</summary>
        private static Code Signature(Member member, Code end, int depth)
        {
            var name = member.Name == "constructor" ? Code.Of($"constructor") : member.Name.StartsWith('[') ? Code.Escaped(member.Name) : Identifier(member.Name);
            var modifiers = Code.Of($"{member.Access}{(member.IsStatic ? Code.Of($"static ") : Code.Empty)}{member.Inheritance}{(member.IsAsync ? Code.Of($"async ") : Code.Empty)}");
            var kind = member.IsAsync && member.Kind.Text == "export function " ? Code.Of($"function ") : member.Kind;
            var head = member.IsAsync && member.Kind.Text == "export function " ? Code.Of($"export async {kind}{name}{member.Generic}") : Code.Of($"{modifiers}{kind}{name}{member.Generic}");
            Code[] parameters = [.. member.Parameters.Select(parameter => Code.Of($"{Identifier(parameter.Name)}{(parameter.IsOptional ? Code.Of($"?") : Code.Empty)}: {parameter.Type}"))];
            var tail = Code.Of($"{(member.Returns is { } returns ? Code.Of($": {returns}") : Code.Empty)}{end}");
            if (member.IsProperty) return Code.Of($"{head}{tail}");
            var line = Code.Of($"{head}({List(parameters)}){tail}");
            return parameters.Length == 0 || line.Text.Length + depth * 2 <= TypeScriptLanguage.Width ? line
                : Code.Of($"{head}(\n{Lines(parameters.Select(parameter => Code.Of($"  {parameter},")))}\n){tail}");
        }

        private static Code Access(Visibility visibility) => visibility == Visibility.Protected ? Code.Of($"protected ") : Code.Empty;

        private static Code Inheritance(Inheritance inheritance) => inheritance switch
        {
            RaC.Scaffold.Model.Inheritance.Abstract => Code.Of($"abstract "),
            RaC.Scaffold.Model.Inheritance.Override or RaC.Scaffold.Model.Inheritance.Sealed => Code.Of($"override "),
            _ => Code.Empty
        };

        // ---- References to types ----

        private Code Type(TypeRef type) => type switch
        {
            BasicRef { Type: BasicType.Bool } => Code.Of($"boolean"),
            BasicRef { Type: BasicType.Int32 or BasicType.Float64 } => Code.Of($"number"),
            BasicRef { Type: BasicType.Int64 } => Code.Of($"bigint"),
            BasicRef { Type: BasicType.Text } => Code.Of($"string"),
            ParameterRef parameter => Identifier(parameter.Name),
            ListRef list => Code.Of($"readonly {Item(list.Item)}[]"),
            MutableListRef list => Code.Of($"{Item(list.Item)}[]"),
            ArrayRef array => Code.Of($"{Item(array.Item)}[]"),
            SequenceRef sequence => Code.Of($"Iterable<{Type(sequence.Item)}>"),
            IteratorRef iterator => Code.Of($"Iterator<{Type(iterator.Item)}>"),
            MapRef map => Code.Of($"Map<{Type(map.Key)}, {Type(map.Value)}>"),
            EqualityRef equality => Code.Of($"(value1: {Type(equality.Item)}, value2: {Type(equality.Item)}) => boolean"),
            TupleRef tuple => Code.Of($"[{List(tuple.Items.Select(Type))}]"),
            AsyncRef async => Code.Of($"Promise<{(async.Value is { } value ? Type(value) : Code.Of($"void"))}>"),
            CancellationRef => Code.Of($"AbortSignal"),
            AnyRef => Code.Of($"unknown"),
            // A class, which the type of a value names at run time.
            TypeInfoRef => Code.Of($"abstract new (...args: never[]) => unknown"),
            ErrorRef => error,
            OptionalRef optional => IsOperator(optional.Value) ? Code.Of($"({Type(optional.Value)}) | undefined") : Code.Of($"{Type(optional.Value)} | undefined"),
            CallbackRef callback => Callback(callback),
            DeclaredRef declared => Path(declared),
            _ => throw Refused($"{type} has no TypeScript type")
        };

        // An item that is itself an operator type needs parentheses: readonly (string | undefined)[].
        private Code Item(TypeRef item) => IsOperator(item) || item is ListRef ? Code.Of($"({Type(item)})") : Type(item);

        private static bool IsOperator(TypeRef type) => type is OptionalRef or CallbackRef or EqualityRef or TypeInfoRef;

        private Code Callback(CallbackRef callback)
        {
            var parameters = callback.Parameters.Select((parameter, i) => Code.Of($"{Identifier(callback.Parameters.Count == 1 ? "value" : $"value{i + 1}")}: {Type(parameter)}"));
            return Code.Of($"({List(parameters)}) => {(callback.Returns is { } returns ? Type(returns) : Code.Of($"void"))}");
        }

        /// <summary>The name of a type with its arguments. The file imports it from its module, or from the package of its product.</summary>
        private Code Path(DeclaredRef type)
        {
            string name;
            if (type.Component == product.Name)
            {
                var declaration = types.GetValueOrDefault(type.Name) ?? throw Refused($"{type.Name} is not one of its types");
                if (declaration != current) modules[$"./{Module(declaration)}.ts"] = (type.Name, IsTypeOnly(declaration));
                name = type.Name;
            }
            else
            {
                // Nothing says whether a type of another product exists at run time, so only its type is imported.
                var alias = aliases.GetValueOrDefault((type.Component, type.Name));
                var package = $"{Scope}/{Package(type.Component)}";
                if (!packages.TryGetValue(package, out var names)) packages[package] = names = new(StringComparer.Ordinal);
                names.Add(alias == null ? type.Name : $"{type.Name} as {alias}");
                name = alias ?? type.Name;
            }
            return type.Arguments.Count == 0 ? Identifier(name) : Code.Of($"{Identifier(name)}<{List(type.Arguments.Select(Type))}>");
        }

        /// <summary>What the class extends: a class of the product, an error, an array or a map.</summary>
        private Code? Extended(ProductType type) => type.Base switch
        {
            null => null,
            DeclaredRef declared when Declaration(declared) is { Shape: TypeShape.Class } => Path(declared),
            ErrorRef => error,
            MutableListRef list => Code.Of($"Array<{Type(list.Item)}>"),
            MapRef map => Type(map),
            var other => throw Refused($"{type.Name} extends {other}, which a TypeScript class cannot extend")
        };

        private Code Generic(IReadOnlyList<string> parameters, IReadOnlyList<Constraint> where) => parameters.Count == 0 ? Code.Empty
            : Code.Of($"<{List(parameters.Select(parameter => Code.Of($"{Identifier(parameter)}{Bounds(where.FirstOrDefault(constraint => constraint.Parameter == parameter))}")))}>");

        /// <summary>What a type parameter extends. Every type but null and undefined is not null, which TypeScript does not say.</summary>
        private Code Bounds(Constraint? constraint)
        {
            Code[] bounds = [.. (constraint?.Bounds ?? []).Select(bound => bound is ErrorRef ? error : Type(bound))];
            if (bounds.Length == 0 && constraint?.IsObject == true) bounds = [Code.Of($"object")];
            return bounds.Length == 0 ? Code.Empty : Code.Of($" extends {Code.Join(Code.Of($" & "), bounds)}");
        }

        /// <summary>
        /// The type parameters of a declaration. TypeScript refuses one that nothing uses, unless its name begins with _, so
        /// such a one gets it. The names of type parameters are not part of the type that others use.
        /// </summary>
        private IReadOnlyList<Code> Declared(ProductType type, IEnumerable<Member> members, IEnumerable<Code> others)
        {
            var bounds = type.Where.SelectMany(constraint => constraint.Bounds).Select(bound => Type(bound).Text);
            var text = string.Join(" ", members.SelectMany(member => member.Parameters.Select(parameter => parameter.Type).Append(member.Returns ?? Code.Empty).Append(member.Generic))
                .Concat(others).Select(code => code.Text).Concat(bounds));
            var words = WordPattern().Matches(text).Select(match => match.Value).ToHashSet();
            return [.. type.TypeParameters.Select(parameter => Code.Of($"{Identifier(words.Contains(parameter) ? parameter : "_" + parameter)}{Bounds(type.Where.FirstOrDefault(constraint => constraint.Parameter == parameter))}"))];
        }

        // ---- What the model says about a type ----

        private ProductType? Declaration(TypeRef type) => type is DeclaredRef declared && declared.Component == product.Name ? types.GetValueOrDefault(declared.Name) : null;

        private DeclaredRef Own(ProductType type) => Lowering.Own(product.Name, type);

        private ProductType[] Members(ProductType type) => [.. product.Types.Where(member => member.Implements.Any(contract => Declaration(contract) == type))];

        /// <summary>Whether an interface only names its members. The product declares them all, so the list is closed.</summary>
        private bool IsFamily(ProductType type) => type is { Shape: TypeShape.Interface, Properties.Count: 0, Methods.Count: 0, TypeParameters.Count: 0 } &&
            Members(type) is { Length: > 0 } members && members.All(member => member.TypeParameters.Count == 0 && member.Base == null);

        /// <summary>Whether the module exports only a type, which nothing can import as a value.</summary>
        private static bool IsTypeOnly(ProductType type) => type.Shape == TypeShape.Interface;

        /// <summary>The interfaces that a type names itself, without the families, which are unions, and the protocols of lists and maps.</summary>
        private IEnumerable<DeclaredRef> Contracts(ProductType type, IEnumerable<TypeRef> named)
        {
            foreach (var contract in named.OfType<DeclaredRef>())
            {
                if (contract.Component != product.Name) throw Refused($"{type.Name} implements {contract}, an interface of {contract.Component}");
                if (!IsFamily(types[contract.Name])) yield return contract;
            }
        }

        /// <summary>
        /// The item of the list, sequence or map that a type is, through what it implements or what its interfaces inherit:
        /// a map gives its pairs.
        /// </summary>
        private Code? Iterated(ProductType type)
        {
            IEnumerable<TypeRef> inherited = AllContracts(type).SelectMany(contract =>
            {
                var definition = types[contract.Name];
                return definition.Implements.Select(parent => Lowering.Substitute(parent, Arguments(contract, definition)));
            });
            foreach (var contract in type.Implements.Concat(inherited))
            {
                switch (contract)
                {
                    case MutableListRef list: return Type(list.Item);
                    case SequenceRef sequence: return Type(sequence.Item);
                    case ListRef list: return Type(list.Item);
                    case MapRef map: return Code.Of($"[{Type(map.Key)}, {Type(map.Value)}]");
                }
            }
            return null;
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
                foreach (var parent in Contracts(definition, definition.Implements)) Add((DeclaredRef)Lowering.Substitute(parent, Arguments(contract, definition)));
            }
            foreach (var contract in Contracts(type, type.Implements)) Add(contract);
            return found;
        }

        /// <summary>The names of the members that a class has from the classes of the product that it extends.</summary>
        private IEnumerable<string> Inherited(ProductType type)
        {
            for (var parent = Declaration(type.Base ?? new AnyRef()); parent != null; parent = Declaration(parent.Base ?? new AnyRef()))
            {
                foreach (var property in parent.Properties) yield return PropertyName(property);
                foreach (var (method, name) in Named(parent.Methods.Where(method => !method.IsStatic))) yield return name;
                foreach (var contract in AllContracts(parent))
                {
                    foreach (var property in types[contract.Name].Properties) yield return PropertyName(property);
                    foreach (var (method, name) in Named(types[contract.Name].Methods)) yield return name;
                }
                if (Iterated(parent) != null) yield return Iterator.Text;
            }
        }

        private static Dictionary<string, TypeRef> Arguments(DeclaredRef type, ProductType definition) =>
            definition.TypeParameters.Zip(type.Arguments).ToDictionary(pair => pair.First, pair => pair.Second);

        // ---- Text ----

        private static string Name(string name) => MemberName(name);

        private static string Pascal(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];

        private static Code Indent(Code code) => Lines(code.Lines().Select(line => line.Text.Length == 0 ? line : Code.Of($"  {line}")));

        private static Code Lines(IEnumerable<Code> lines) => Code.Join(Code.Of($"\n"), lines);

        private static Code List(IEnumerable<Code> items) => Code.Join(Code.Of($", "), items);

        private static Code Identifier(string name) => TypeScriptLanguage.Instance.Identifier(name);

        private static Code Literal(string text) => TypeScriptLanguage.Instance.Literal(text);

        private static void Unique(IEnumerable<string> names, string problem)
        {
            if (names.GroupBy(name => name).FirstOrDefault(same => same.Count() > 1) is { } twice) throw Refused($"{problem} {twice.Key}");
        }

        private static ArgumentException Refused(string reason) => new($"The product cannot be written in TypeScript: {reason}.");
    }
}
