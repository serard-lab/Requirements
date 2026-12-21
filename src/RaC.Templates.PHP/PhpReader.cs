using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using RaC.Scaffold.Model;

namespace RaC.Templates.PHP;

/// <summary>What declarations.php wrote: the declarations of each file that it read.</summary>
/// <param name="Reader">The version of the script, which must be <see cref="PhpReader.Version"/>.</param>
public sealed record PhpDeclarations(string Reader, IReadOnlyList<PhpDeclaredFile> Files);

/// <param name="Path">Relative to the workspace, with / between folders.</param>
/// <param name="Error">Why PHP, or the script, could not read it. The file then has no types.</param>
public sealed record PhpDeclaredFile(string Path, string? Error, IReadOnlyList<PhpDeclaredType>? Types);

/// <param name="Kind">class, interface, trait or enum.</param>
/// <param name="Uses">The classes that the file imports where the type is declared, by the name that it gives them.</param>
/// <param name="Backing">The type of the values of a backed enum, or null.</param>
/// <param name="Extends">Full names, after a backslash, as the names of types in members.</param>
public sealed record PhpDeclaredType(string Kind, string Name, string Namespace, IReadOnlyDictionary<string, string> Uses, IReadOnlyList<string> Modifiers, int Line, int Column,
    string? Doc, string? Backing, IReadOnlyList<string> Extends, IReadOnlyList<string> Implements, IReadOnlyList<PhpDeclaredMember> Members);

/// <param name="Kind">method, property, case, constant or trait.</param>
/// <param name="Name">For several properties of one declaration, or several traits, their names with commas between.</param>
public sealed record PhpDeclaredMember(string Kind, string Name, int Line, int Column, IReadOnlyList<string> Modifiers, IReadOnlyList<string> Attributes, string? Doc)
{
    public IReadOnlyList<PhpDeclaredParameter> Parameters { get; init; } = [];

    /// <summary>The return type of a method as written, or null when it declares none.</summary>
    public string? Returns { get; init; }

    /// <summary>The type of a property or of a constant, or null.</summary>
    public string? Type { get; init; }

    /// <summary>The value of a case of a backed enum, as written.</summary>
    public string? Value { get; init; }
}

/// <param name="Modifiers">Those of a promoted property, such as public and readonly. Empty for a plain parameter.</param>
public sealed record PhpDeclaredParameter(string Name, int Line, int Column, string? Type, IReadOnlyList<string> Modifiers, bool Default, bool ByReference, bool Variadic);

/// <summary>A public declaration that the reader does not express, or that it reads two ways.</summary>
/// <param name="Location">The file, the line and the column, such as Payments.PHP/packages/payments/src/PaymentAdapter.php(9,13).</param>
/// <param name="Subject">The declaration, as the design names it, such as PaymentAdapter.Status.</param>
public sealed record PhpUnread(string Location, string Subject, string Reason);

/// <summary>The public declarations of a product as its PHP sources have them, in the terms of the design.</summary>
/// <param name="Locations">Where each declaration is written, by Type or Type.Member, as the design names them.</param>
/// <param name="Ambiguous">Declarations that the transformer writes the same way for two things of the design.</param>
/// <param name="Errors">The files that PHP could not parse. A product with one cannot be compared.</param>
public sealed record PhpObservation(ProductModel Model, IReadOnlyDictionary<string, string> Locations, IReadOnlyList<PhpUnread> Unread, IReadOnlyList<PhpUnread> Ambiguous,
    IReadOnlyList<string> Errors);

/// <summary>
/// The reverse of <see cref="PhpTransformer"/>: the public declarations of a product's PHP sources, back in the terms of
/// its design. PHP's own tokenizer reads them, in declarations.php, which the toolchain of the workspace runs; nothing of
/// the product is loaded or run. PHP says less than the design, so the projection that the design expects is the binding
/// for what PHP loses:
/// <list type="bullet">
/// <item>A name that the transformer would write for a member of the design is that member: processPayment is
/// ProcessPayment, and the case Retried is retried. Another name is a new member, in the case of the design.</item>
/// <item>int is the width that the design has at the same place, and Int32 elsewhere. A list, a map or a generic type is
/// what PHPDoc says, as PHPStan checks it. array without PHPDoc says no item type, and stays unknown.</item>
/// <item>A final readonly class is a record, whose promoted constructor parameters are its fields. A method x() of a
/// class is the property X when the design has that property, with setX() when it can be set.</item>
/// <item>A new public method without parameters that returns a value is ambiguous: a property, or an operation without
/// parameters? The transformer writes both the same way, and RaC never guesses.</item>
/// </list>
/// What the reader does not express is listed as unread, so that nobody takes its absence for agreement. A private or
/// protected member is not part of the product, and is never read.
/// </summary>
public static partial class PhpReader
{
    /// <summary>The version of what the reader reads, and of the script, which writes it in its output.</summary>
    public const string Version = "1.0.0";

    /// <summary>The file name of the script.</summary>
    public const string ScriptName = "declarations.php";

    /// <summary>The component of a type that no product declares.</summary>
    public const string Unknown = "?";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The script, which writes the declarations of the PHP files under folders to a JSON file: php declarations.php &lt;output.json&gt; &lt;folder&gt;...</summary>
    public static string Script { get; } = Load();

    /// <summary>The folder of a product's package in its workspace, which the script reads: packages/payments for Payments.</summary>
    public static string Folder(string product) => $"packages/{PhpTransformer.Package(product)}";

    /// <exception cref="InvalidDataException">The text is not what the script of this version writes.</exception>
    public static PhpDeclarations Parse(string json)
    {
        PhpDeclarations? declarations;
        try
        {
            declarations = JsonSerializer.Deserialize<PhpDeclarations>(json, Options);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"The declarations are not what {ScriptName} writes: {error.Message}", error);
        }
        if (declarations?.Files == null) throw new InvalidDataException($"The declarations are not what {ScriptName} writes: they have no files.");
        return declarations.Reader == Version ? declarations
            : throw new InvalidDataException($"The declarations were written by version {declarations.Reader} of {ScriptName}, and RaC reads those of version {Version}.");
    }

    /// <summary>The class of the JSON codec of a shared package's messages, which the reader skips.</summary>
    public const string WireClass = "Wire";

    /// <param name="product">The name of the product, such as Payments.</param>
    /// <param name="shown">The folder of its workspace, as locations name it, such as Payments.PHP.</param>
    /// <param name="expected">The product that the design gives, which binds what PHP does not say. Null when the design has none.</param>
    /// <param name="others">The names of the types of the products that this one may use, by product.</param>
    public static PhpObservation Read(string product, string shown, PhpDeclarations declarations, ProductModel? expected, IReadOnlyDictionary<string, IReadOnlySet<string>> others)
    {
        var space = PhpTransformer.Namespace(product);
        var errors = declarations.Files.Where(file => file.Error != null).Select(file => $"{shown}/{file.Path}: {file.Error}").ToList();
        var unread = new List<PhpUnread>();
        var ambiguous = new List<PhpUnread>();
        var locations = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var wanted = (expected?.Types ?? []).ToDictionary(type => type.Name, StringComparer.Ordinal);
        string Place(PhpDeclaredFile file, int line, int column) => $"{shown}/{file.Path}({line},{column})";

        // ---- The types of the product's namespace ----

        var own = new List<(PhpDeclaredFile File, PhpDeclaredType Type)>();
        foreach (var file in declarations.Files.Where(file => file.Error == null))
            foreach (var type in file.Types ?? [])
                // The JSON codec of a shared package is not part of the design, unless the design has a type of its name.
                if (type.Namespace == space && type.Name == WireClass && !wanted.ContainsKey(WireClass)) continue;
                else if (type.Namespace == space) own.Add((file, type));
                else unread.Add(new(Place(file, type.Line, type.Column), type.Name, $"It is in the namespace {(type.Namespace.Length == 0 ? "of no name" : type.Namespace)}, and the product declares its types in {space}."));

        // The name of the design for a name of PHP: the one that the transformer writes as it, or the PHP name itself.
        string TypeName(string php) => wanted.Values.FirstOrDefault(type => Identifier(type.Name) == php)?.Name ?? php;
        var names = own.Select(pair => TypeName(pair.Type.Name)).ToHashSet(StringComparer.Ordinal);
        var components = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var component in others.Keys) components.TryAdd(PhpTransformer.Namespace(component), component);
        components[space] = product;

        // ---- Types of members ----

        TypeRef Type(string text, TypeRef? expectedType, PhpDeclaredType context, string self)
        {
            text = text.Trim();
            var unions = Split(text, '|');
            if (unions.Count > 1)
            {
                var values = unions.Where(part => part != "null").ToList();
                return values.Count == 1 && unions.Count == 2 ? new OptionalRef(Type(values[0], Unwrap(expectedType), context, self)) : Unknowable(text);
            }
            if (text.StartsWith('?')) return new OptionalRef(Type(text[1..], Unwrap(expectedType), context, self));
            if (text.StartsWith('(') && text.EndsWith(')')) return Type(text[1..^1], expectedType, context, self);
            if (Generic().Match(text) is { Success: true } generic)
            {
                var arguments = Split(generic.Groups["arguments"].Value, ',');
                switch (generic.Groups["name"].Value.ToLowerInvariant(), arguments.Count)
                {
                    case ("list" or "array" or "non-empty-list", 1):
                        var item = Type(arguments[0], expectedType switch { ListRef list => list.Item, MutableListRef list => list.Item, ArrayRef array => array.Item, _ => null }, context, self);
                        return expectedType switch { MutableListRef => new MutableListRef(item), ArrayRef => new ArrayRef(item), _ => new ListRef(item) };
                    case ("array" or "iterable", 2):
                        var map = expectedType as MapRef;
                        return new MapRef(Type(arguments[0], map?.Key, context, self), Type(arguments[1], map?.Value, context, self));
                    case ("iterable", 1):
                        return new SequenceRef(Type(arguments[0], (expectedType as SequenceRef)?.Item, context, self));
                }
                return Declared(generic.Groups["name"].Value, context) is DeclaredRef { Component: not Unknown } declared
                    ? declared with { Arguments = [.. arguments.Select(argument => Type(argument, null, context, self))] } : Unknowable(text);
            }
            return text.ToLowerInvariant() switch
            {
                "bool" => new BasicRef(BasicType.Bool),
                // PHP has one integer. The design says which one it is.
                "int" => new BasicRef(expectedType is BasicRef { Type: BasicType.Int64 } ? BasicType.Int64 : BasicType.Int32),
                "float" => new BasicRef(BasicType.Float64),
                "string" => new BasicRef(BasicType.Text),
                "mixed" => new AnyRef(),
                "static" or "self" or "\\static" or "\\self" => new DeclaredRef(product, self, []),
                _ => text.Contains('<') || BuiltIn.Contains(text.TrimStart('\\')) ? Unknowable(text) : Declared(text, context)
            };
        }

        // A class by its full name, or by the name that the file gives it, as PHPDoc does.
        TypeRef Declared(string name, PhpDeclaredType context)
        {
            var full = name.StartsWith('\\') ? name[1..] : context.Uses.TryGetValue(name.Split('\\')[0], out var imported) ? imported + name[name.Split('\\')[0].Length..]
                : context.Namespace.Length == 0 ? name : $"{context.Namespace}\\{name}";
            var cut = full.LastIndexOf('\\');
            var (owner, short_) = cut < 0 ? ("", full) : (full[..cut], full[(cut + 1)..]);
            if (!components.TryGetValue(owner, out var component)) return Unknowable("\\" + full);
            if (component == product) return names.Contains(TypeName(short_)) ? new DeclaredRef(product, TypeName(short_), []) : Unknowable("\\" + full);
            return others[component].FirstOrDefault(type => Identifier(type) == short_) is { } known ? new DeclaredRef(component, known, []) : Unknowable("\\" + full);
        }

        // ---- Members ----

        ProductMethod Method(PhpDeclaredType context, string self, PhpDeclaredMember method, ProductMethod? design, string name)
        {
            var (documented, returned, templates) = Tags(method.Doc);
            var inputs = design?.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In).ToList() ?? [];
            var parameters = method.Parameters.Select(parameter =>
            {
                var bound = inputs.FirstOrDefault(input => PhpTransformer.Camel(input.Name) == parameter.Name);
                var text = documented.GetValueOrDefault(parameter.Name) ?? parameter.Type;
                var type = text == null ? Unknowable("(no type)") : Type(text, bound?.Type is { } boundType && bound.HasDefault && boundType is not OptionalRef ? new OptionalRef(boundType) : bound?.Type, context, self);
                // The transformer writes ?T = null for a parameter of the design that has a default.
                if (parameter.Default && bound is { HasDefault: true } && bound.Type is not OptionalRef && type is OptionalRef optional) type = optional.Value;
                return new Parameter(bound?.Name ?? parameter.Name, type) { Direction = parameter.ByReference ? ParameterDirection.Out : ParameterDirection.In, HasDefault = parameter.Default || parameter.Variadic };
            }).ToList();
            var written = returned ?? method.Returns;
            TypeRef? returns = written == null ? Unknowable("(no return type)") : written is "void" or "never" ? null : Type(written, design?.Returns, context, self);
            return new(name, parameters, returns) { IsStatic = method.Modifiers.Contains("static"), TypeParameters = templates };
        }

        // ---- Types ----

        var types = new List<ProductType>();
        foreach (var same in own.GroupBy(pair => TypeName(pair.Type.Name)).OrderBy(same => same.Key, StringComparer.Ordinal))
        {
            var (file, declared) = same.First();
            var name = same.Key;
            var design = wanted.GetValueOrDefault(name);
            locations[name] = Place(file, declared.Line, declared.Column);
            void Unread(int line, int column, string subject, string reason) => unread.Add(new(Place(file, line, column), subject, reason));
            void Locate(string member, PhpDeclaredMember at) => locations.TryAdd($"{name}.{member}", Place(file, at.Line, at.Column));
            var visible = declared.Members.Where(member => !member.Modifiers.Contains("private") && !member.Modifiers.Contains("protected")).ToList();

            if (same.Count() > 1)
            {
                Unread(declared.Line, declared.Column, name, $"{same.Count()} declarations have this name. PHP loads one of them, and RaC does not know which.");
                continue;
            }
            if (Tags(declared.Doc).Templates.Count > 0)
            {
                Unread(declared.Line, declared.Column, name, "It has templates. No design of RaC has a generic type yet.");
                continue;
            }
            foreach (var member in visible.Where(member => member.Kind is "constant" or "trait"))
                Unread(member.Line, member.Column, $"{name}.{member.Name}", member.Kind == "trait" ? "It uses traits, whose members RaC does not read." : "It is a public constant. RaC reads cases, fields, constructors and methods.");

            switch (declared.Kind)
            {
                case "enum":
                    var cases = new List<string>();
                    foreach (var member in visible.Where(member => member.Kind == "case"))
                    {
                        var value = design?.Cases.FirstOrDefault(@case => Identifier(PhpTransformer.Pascal(@case)) == member.Name) ?? member.Name;
                        Locate(value, member);
                        cases.Add(value);
                    }
                    if (declared.Backing != null) Unread(declared.Line, declared.Column, name, $"It is backed by {declared.Backing}. The values of its cases are not part of the design: only their names are read.");
                    foreach (var member in visible.Where(member => member.Kind is "method" or "property"))
                        Unread(member.Line, member.Column, $"{name}.{member.Name}", "An enumeration of the design has cases only.");
                    types.Add(new(name, TypeShape.Enum) { Cases = cases });
                    break;

                case "interface":
                    var methods = new List<ProductMethod>();
                    foreach (var member in visible.Where(member => member.Kind == "method"))
                    {
                        if (member.Modifiers.Contains("static"))
                        {
                            Unread(member.Line, member.Column, $"{name}.{member.Name}", "RaC reads the methods of an interface: not its static ones.");
                            continue;
                        }
                        var bound = design?.Methods.FirstOrDefault(method => PhpTransformer.Camel(method.Name) == member.Name);
                        var method = Method(declared, name, member, bound, bound?.Name ?? PhpTransformer.Pascal(member.Name));
                        Locate(method.Name, member);
                        methods.Add(method);
                    }
                    if (declared.Extends.Count > 0) Unread(declared.Line, declared.Column, name, "It extends another interface. No design of RaC has that yet.");
                    types.Add(new(name, TypeShape.Interface) { Methods = methods });
                    break;

                case "class":
                    types.Add(declared.Modifiers.Contains("readonly") ? Record() : Class());
                    break;

                default:
                    Unread(declared.Line, declared.Column, name, "It is a trait. RaC reads enumerations, records, interfaces and classes.");
                    break;
            }

            PhpDeclaredMember? Constructor() => declared.Members.FirstOrDefault(member => member.Kind == "method" && member.Name.Equals("__construct", StringComparison.OrdinalIgnoreCase));

            // A final readonly class: the transformer's record. Its fields are the properties that its constructor promotes.
            ProductType Record()
            {
                var constructor = Constructor();
                var (documented, _, _) = Tags(constructor?.Doc);
                var fields = new List<Parameter>();
                foreach (var parameter in constructor?.Parameters ?? [])
                {
                    if (parameter.Modifiers.Count == 0)
                    {
                        unread.Add(new(Place(file, parameter.Line, parameter.Column), $"{name}.{parameter.Name}", "It is a parameter of the constructor that is not a field. A record of the design is made from its fields."));
                        continue;
                    }
                    var bound = design?.Fields.FirstOrDefault(field => PhpTransformer.Camel(field.Name) == parameter.Name);
                    var field = bound?.Name ?? PhpTransformer.Pascal(parameter.Name);
                    locations.TryAdd($"{name}.{field}", Place(file, parameter.Line, parameter.Column));
                    var text = documented.GetValueOrDefault(parameter.Name) ?? parameter.Type;
                    fields.Add(new(field, text == null ? Unknowable("(no type)") : Type(text, bound?.Type, declared, name)));
                }
                var methods = new List<ProductMethod>();
                foreach (var member in visible.Where(member => member.Kind == "method" && !member.Name.StartsWith("__", StringComparison.Ordinal)))
                {
                    var method = Method(declared, name, member, null, PhpTransformer.Pascal(member.Name));
                    Locate(method.Name, member);
                    methods.Add(method);
                }
                foreach (var member in visible.Where(member => member.Kind == "property")) Unread(member.Line, member.Column, $"{name}.{member.Name}", "It is a public property besides the fields. A value of the design has fields only.");
                if (declared.Extends.Count > 0) Unread(declared.Line, declared.Column, name, "It extends another class. No record of the design extends one yet.");
                return new(name, TypeShape.Record)
                {
                    Fields = fields, Methods = methods, IsAbstract = declared.Modifiers.Contains("abstract"), IsOpen = !declared.Modifiers.Contains("final"),
                    Implements = [.. declared.Implements.Select(contract => Type(contract, null, declared, name))]
                };
            }

            ProductType Class()
            {
                var constructor = Constructor();
                var constructors = new List<IReadOnlyList<Parameter>>();
                if (constructor == null) { if (!declared.Modifiers.Contains("abstract")) constructors.Add([]); }
                else if (visible.Contains(constructor))
                {
                    var bound = design?.Constructors.FirstOrDefault(parameters => parameters.Count == constructor.Parameters.Count);
                    constructors.Add(Method(declared, name, constructor, bound == null ? null : new("__construct", bound, null), "__construct").Parameters);
                    foreach (var promoted in constructor.Parameters.Where(parameter => parameter.Modifiers.Contains("public")))
                        unread.Add(new(Place(file, promoted.Line, promoted.Column), $"{name}.{promoted.Name}", "It is a public property, which the constructor promotes. The transformer writes a property of the design as methods."));
                }

                var methods = visible.Where(member => member.Kind == "method" && !member.Name.StartsWith("__", StringComparison.Ordinal)).ToList();
                // The properties of the design: x(), with setX() when it can be set, or withX() when it is given once.
                var properties = new List<ProductProperty>();
                foreach (var property in design?.Properties.Where(property => property.Index.Count == 0) ?? [])
                {
                    var getter = methods.FirstOrDefault(member => member.Name == PhpTransformer.Camel(property.Name) && member.Parameters.Count == 0 && !member.Modifiers.Contains("static"));
                    if (getter == null) continue;
                    methods.Remove(getter);
                    var access = PropertyAccess.Read;
                    foreach (var (prefix, given) in new[] { ("set", PropertyAccess.Write), ("with", PropertyAccess.Init) })
                        if (methods.FirstOrDefault(member => member.Name == prefix + PhpTransformer.Pascal(property.Name) && member.Parameters.Count == 1) is { } other)
                        {
                            methods.Remove(other);
                            access = given;
                        }
                    Locate(property.Name, getter);
                    properties.Add(new(property.Name, Method(declared, name, getter, new(property.Name, [], property.Type), property.Name).Returns ?? Unknowable("void"), access));
                }

                var operations = new List<ProductMethod>();
                foreach (var member in methods)
                {
                    var bound = design?.Methods.FirstOrDefault(method => PhpTransformer.Camel(method.Name) == member.Name && method.IsStatic == member.Modifiers.Contains("static"));
                    var method = Method(declared, name, member, bound, bound?.Name ?? PhpTransformer.Pascal(member.Name));
                    if (bound == null && !method.IsStatic && method.Parameters.Count == 0 && method.Returns != null)
                    {
                        ambiguous.Add(new(Place(file, member.Line, member.Column), $"{name}.{method.Name}",
                            $"{member.Name}() takes nothing and returns {Tags(member.Doc).Returns ?? member.Returns}: the transformer writes a property {method.Name} of the design and an operation {member.Name}() without parameters the same way."));
                        continue;
                    }
                    Locate(method.Name, member);
                    operations.Add(method);
                }
                foreach (var member in visible.Where(member => member.Kind == "property" && !member.Modifiers.Contains("static")))
                    Unread(member.Line, member.Column, $"{name}.{member.Name}", "It is a public property. The transformer writes a property of the design as methods: x(), and setX() when it can be set.");
                return new(name, TypeShape.Class)
                {
                    Implements = [.. declared.Extends.Concat(declared.Implements).Select(contract => Type(contract, null, declared, name))],
                    IsAbstract = declared.Modifiers.Contains("abstract"),
                    IsOpen = !declared.Modifiers.Contains("final"),
                    Constructors = constructors,
                    Properties = properties,
                    Methods = operations
                };
            }
        }

        return new(new(product, types), locations, unread, ambiguous, errors);
    }

    // ---- PHPDoc ----

    /// <summary>The types that PHPDoc gives: by parameter, for the return, and the templates.</summary>
    private static (Dictionary<string, string> Parameters, string? Returns, IReadOnlyList<string> Templates) Tags(string? doc)
    {
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        string? returns = null;
        var templates = new List<string>();
        foreach (Match tag in Tag().Matches(doc ?? ""))
        {
            var rest = tag.Groups["rest"].Value;
            var type = TypeAtStart(rest);
            switch (tag.Groups["name"].Value)
            {
                case "param":
                    if (Variable().Match(rest[type.Length..]) is { Success: true } variable) parameters[variable.Groups[1].Value] = type;
                    break;
                case "return":
                    returns = type;
                    break;
                case "template":
                    templates.Add(type);
                    break;
            }
        }
        return (parameters, returns, templates);
    }

    /// <summary>A type of PHPDoc at the start of a text, up to the first space outside its brackets.</summary>
    private static string TypeAtStart(string text)
    {
        var depth = 0;
        for (var index = 0; index < text.Length; index++)
        {
            var c = text[index];
            if (c is '<' or '(' or '{' or '[') depth++;
            else if (c is '>' or ')' or '}' or ']') depth--;
            // A comma or a colon is followed by a space inside a type: array<int, string>, callable(int): bool.
            else if (char.IsWhiteSpace(c) && depth <= 0 && index > 0 && text[index - 1] is not (',' or ':')) return text[..index];
        }
        return text.TrimEnd();
    }

    /// <summary>Splits at a separator outside brackets.</summary>
    private static List<string> Split(string text, char separator)
    {
        var parts = new List<string>();
        var (depth, start) = (0, 0);
        for (var index = 0; index < text.Length; index++)
        {
            var c = text[index];
            if (c is '<' or '(' or '{' or '[') depth++;
            else if (c is '>' or ')' or '}' or ']') depth--;
            else if (c == separator && depth == 0)
            {
                parts.Add(text[start..index].Trim());
                start = index + 1;
            }
        }
        parts.Add(text[start..].Trim());
        return parts;
    }

    private static TypeRef? Unwrap(TypeRef? type) => type is OptionalRef optional ? optional.Value : type;

    private static DeclaredRef Unknowable(string text) => new(Unknown, text, []);

    private static string Identifier(string name) => PhpLanguage.Instance.Identifier(name).Text;

    // The types of PHP that no product declares, which the reader keeps by their text.
    private static readonly HashSet<string> BuiltIn = new(StringComparer.OrdinalIgnoreCase)
    {
        "array", "callable", "false", "iterable", "never", "null", "object", "parent", "true", "void", "Closure", "Iterator", "IteratorAggregate", "Countable",
        "ArrayAccess", "Throwable", "Exception", "Traversable", "Generator", "Amp\\Future", "Amp\\Cancellation"
    };

    private static string Load()
    {
        using var stream = typeof(PhpReader).Assembly.GetManifestResourceStream("RaC.Templates.PHP." + ScriptName)
            ?? throw new InvalidOperationException($"{ScriptName} is not a resource of {typeof(PhpReader).Assembly.GetName().Name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [GeneratedRegex(@"\A(?<name>\\?[A-Za-z_][A-Za-z0-9_\\]*)<(?<arguments>.*)>\z")]
    private static partial Regex Generic();

    [GeneratedRegex(@"@(?:phpstan-|psalm-)?(?<name>param|return|template)\s+(?<rest>[^\r\n]*)")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\A\s*(?:\.\.\.)?&?\$([A-Za-z_][A-Za-z0-9_]*)")]
    private static partial Regex Variable();
}
