using System.Text.Json;
using RaC.Scaffold.Model;

namespace RaC.Templates.TypeScript;

/// <summary>What declarations.mjs wrote: the declarations of each file that TypeScript's parser read.</summary>
/// <param name="Reader">The version of the script, which must be <see cref="TypeScriptReader.Version"/>.</param>
public sealed record TypeScriptDeclarations(string Reader, IReadOnlyList<TypeScriptDeclaredFile> Files);

/// <param name="Path">Relative to the workspace, with / between folders.</param>
/// <param name="Error">Where and why TypeScript could not parse it. The file then has no items.</param>
public sealed record TypeScriptDeclaredFile(string Path, string? Error, IReadOnlyList<TypeScriptItem>? Items);

/// <summary>
/// A statement of a module, or a member of a class or an interface. Kind is import, export, class, interface, type,
/// enum, function, variable, namespace or other; for a member, property, constructor, method, get, set or other. Types
/// are written as TypeScript's printer writes them, on one line.
/// </summary>
public sealed record TypeScriptItem
{
    public string Kind { get; init; } = "method";

    /// <summary>The name; for an import or an export, the module, such as ./order-coordinator.ts or @rac-local/contracts.</summary>
    public string? Name { get; init; }

    /// <summary>The line and the column of the name of a named declaration, or of the statement.</summary>
    public int Line { get; init; }
    public int Column { get; init; }
    public bool Exported { get; init; }

    /// <summary>Such as export, abstract, static, readonly, protected or private.</summary>
    public IReadOnlyList<string> Modifiers { get; init; } = [];
    public string? Doc { get; init; }
    public IReadOnlyList<string> Generics { get; init; } = [];

    /// <summary>What a class or an interface extends, as written.</summary>
    public IReadOnlyList<string> Extends { get; init; } = [];
    public IReadOnlyList<string> Implements { get; init; } = [];
    public IReadOnlyList<TypeScriptItem> Members { get; init; } = [];

    /// <summary>Whether an import or an export is of types only.</summary>
    public bool TypeOnly { get; init; }

    /// <summary>The name of export * as Name, or of import * as Name.</summary>
    public string? Namespace { get; init; }

    /// <summary>What an import or an export names, such as A, A as B or type A; * for export *.</summary>
    public IReadOnlyList<string> Names { get; init; } = [];

    /// <summary>Whether a variable is const, and its value an object as const.</summary>
    public bool Constant { get; init; }
    public bool AsConst { get; init; }

    /// <summary>The type of a property, a variable or an alias.</summary>
    public string? Type { get; init; }

    /// <summary>The value of a property, a variable or a case, as written.</summary>
    public string? Value { get; init; }

    /// <summary>The entries of an object that a variable is.</summary>
    public IReadOnlyList<TypeScriptItem>? Entries { get; init; }
    public bool Optional { get; init; }
    public bool Async { get; init; }
    public IReadOnlyList<TypeScriptParameter> Parameters { get; init; } = [];
    public string? Returns { get; init; }
    public bool Body { get; init; }
}

/// <param name="Modifiers">Those of a parameter property, such as private readonly.</param>
public sealed record TypeScriptParameter(string Name, int Line, int Column, string? Type, bool Optional, bool Rest, string? Default)
{
    public IReadOnlyList<string> Modifiers { get; init; } = [];
}

/// <summary>A public declaration that the reader does not express.</summary>
/// <param name="Location">The file, the line and the column, such as Orders.TypeScript/packages/orders/src/order-coordinator.ts(8,14).</param>
/// <param name="Subject">The declaration, as the design names it, such as OrderCoordinator.PaymentRetry.</param>
public sealed record TypeScriptUnread(string Location, string Subject, string Reason);

/// <summary>The public declarations of a product as its TypeScript sources have them, in the terms of the design.</summary>
/// <param name="Locations">Where each declaration is written, by Type or Type.Member, as the design names them.</param>
/// <param name="Errors">The files that TypeScript could not parse. A product with one cannot be compared.</param>
public sealed record TypeScriptObservation(ProductModel Model, IReadOnlyDictionary<string, string> Locations, IReadOnlyList<TypeScriptUnread> Unread, IReadOnlyList<string> Errors);

/// <summary>
/// The reverse of <see cref="TypeScriptTransformer"/>: the public declarations of a product's package, back in the terms of
/// its design. TypeScript's own parser reads them, in declarations.mjs, which Node runs with the typescript package that its
/// lock file pins; nothing is type-checked, emitted or run. TypeScript says less than the design, so the projection that
/// the design expects binds what it loses:
/// <list type="bullet">
/// <item>A name that the transformer would write for a member of the design is that member. Another name is a new
/// member, in the case of the design.</item>
/// <item>A number is the number that the design has at the same place, and a Real when it has none. A bigint is an
/// Int64. An array is the list that the design has there.</item>
/// <item>A class with read-only fields that its constructor sets is a record when the design says so, or when nothing
/// else says that it is a component.</item>
/// <item>The types that index.ts exports are public, with the modules of functions that it exports as namespaces.</item>
/// </list>
/// What the reader does not express is listed as unread, so that nobody takes its absence for agreement.
/// </summary>
public static class TypeScriptReader
{
    /// <summary>The version of what the reader reads, and of the script, which writes it in its output.</summary>
    public const string Version = "1.0.0";

    /// <summary>The file name of the script.</summary>
    public const string ScriptName = "declarations.mjs";

    /// <summary>The component of a type that no product declares.</summary>
    public const string Unknown = "?";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The file name of the script that rac design patch runs: the renames of TypeScript's language service.</summary>
    public const string PatcherName = "rename.mjs";

    /// <summary>The version of what the patcher reads and writes, which the script writes in its output.</summary>
    public const string PatcherVersion = "1.0.0";

    /// <summary>The files of the reader's npm package, by their path in it: the scripts, its package.json and its lock file.</summary>
    public static IReadOnlyList<(string Path, string Text)> Program { get; } =
        [("package.json", Load("package.json")), ("package-lock.json", Load("package-lock.json")), (ScriptName, Load(ScriptName)), (PatcherName, Load(PatcherName))];

    /// <summary>The version of the typescript package that the lock file pins.</summary>
    public static string Parser { get; } = JsonDocument.Parse(Load("package-lock.json")).RootElement.GetProperty("packages").GetProperty("node_modules/typescript").GetProperty("version").GetString()!;

    /// <summary>The folder of a product's sources in its workspace, which the script reads: packages/orders/src for Orders.</summary>
    public static string Folder(string product) => $"packages/{TypeScriptTransformer.Package(product)}/src";

    /// <exception cref="InvalidDataException">The text is not what the script of this version writes.</exception>
    public static TypeScriptDeclarations Parse(string json)
    {
        TypeScriptDeclarations? declarations;
        try
        {
            declarations = JsonSerializer.Deserialize<TypeScriptDeclarations>(json, Options);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"The declarations are not what {ScriptName} writes: {error.Message}", error);
        }
        if (declarations?.Files == null) throw new InvalidDataException($"The declarations are not what {ScriptName} writes: they have no files.");
        return declarations.Reader == Version ? declarations
            : throw new InvalidDataException($"The declarations were written by version {declarations.Reader} of {ScriptName}, and RaC reads those of version {Version}.");
    }

    /// <param name="product">The name of the product, such as Orders.</param>
    /// <param name="shown">The folder of its workspace, as locations name it, such as Orders.TypeScript.</param>
    /// <param name="expected">The product that the design gives, which binds what TypeScript does not say. Null when the design has none.</param>
    /// <param name="others">The names of the types of the products that this one may use, by product.</param>
    public static TypeScriptObservation Read(string product, string shown, TypeScriptDeclarations declarations, ProductModel? expected, IReadOnlyDictionary<string, IReadOnlySet<string>> others) =>
        new Reading(product, shown, declarations, expected, others).Run();

    private sealed class Reading(string product, string shown, TypeScriptDeclarations declarations, ProductModel? expected, IReadOnlyDictionary<string, IReadOnlySet<string>> others)
    {
        private readonly string root = Folder(product) + "/";
        private readonly Dictionary<string, ProductType> wanted = (expected?.Types ?? []).ToDictionary(type => type.Name, StringComparer.Ordinal);
        private readonly List<TypeScriptUnread> unread = [];
        private readonly SortedDictionary<string, string> locations = new(StringComparer.Ordinal);

        // The package of each product that this one may use, and the types and interfaces of this product, by their names in the design.
        private readonly Dictionary<string, string> packages = new(StringComparer.Ordinal);
        private readonly HashSet<string> names = new(StringComparer.Ordinal);
        private readonly HashSet<string> interfaces = new(StringComparer.Ordinal);

        // The file and the type being read, and what the file imports: a local name, and the module and the name that it is.
        private TypeScriptDeclaredFile file = null!;
        private Dictionary<string, (string Module, string Name)> imports = [];
        private string self = "";

        public TypeScriptObservation Run()
        {
            var errors = declarations.Files.Where(each => each.Error != null).Select(each => $"{shown}/{each.Path}: {each.Error}").ToList();
            foreach (var component in others.Keys)
                if (PackageOf(component) is { } name) packages.TryAdd(name, component);
            packages[$"{TypeScriptTransformer.Scope}/{TypeScriptTransformer.Package(product)}"] = product;
            var files = declarations.Files.Where(each => each.Error == null && each.Path.StartsWith(root, StringComparison.Ordinal)).ToList();

            // ---- What index.ts exports ----

            var index = files.FirstOrDefault(each => each.Path == root + "index.ts");
            var given = new HashSet<(string Module, string Name)>();
            var functionModules = new List<(string Module, string Name, TypeScriptItem Export)>();
            foreach (var export in (index?.Items ?? []).Where(item => item.Kind == "export"))
            {
                if (export.Name is not { } module || Local(module) is not { } local)
                {
                    Unread(index!, export, export.Name ?? "export", "index.ts exports what it declares or what another package declares. RaC reads what it exports from the modules of the package.");
                    continue;
                }
                if (export.Namespace is { } space) functionModules.Add((local, space, export));
                foreach (var written in export.Names)
                {
                    if (written == "*") Unread(index!, export, module, "index.ts exports all that the module exports. RaC reads the names that it exports one by one.");
                    else if (Alias(written) is var (name, alias) && name != alias) Unread(index!, export, alias, $"index.ts exports {name} as {alias}. RaC reads a type by its own name.");
                    else given.Add((local, Alias(written).Name));
                }
            }

            // ---- The public items, by module ----

            var items = new List<(TypeScriptDeclaredFile File, TypeScriptItem Item)>();
            foreach (var each in files)
            {
                var relative = each.Path[root.Length..];
                if (relative.Contains('/') || relative == "index.ts") continue;
                var module = relative[..^3];
                foreach (var item in each.Items ?? [])
                {
                    if (!item.Exported || item.Name is not { } name || !given.Contains((module, name))) continue;
                    if (item.Kind is "class" or "interface" or "type" or "variable") items.Add((each, item));
                    else Unread(each, item, name, $"index.ts exports this {item.Kind}. RaC reads the classes, the interfaces, the unions and the constant objects that it exports, and the modules of functions.");
                }
            }

            string TypeName(string written) => wanted.Values.FirstOrDefault(type => Identifier(type.Name) == written)?.Name ?? written;
            foreach (var (_, item) in items) names.Add(TypeName(item.Name!));
            foreach (var (_, item) in items.Where(each => each.Item.Kind == "interface")) interfaces.Add(TypeName(item.Name!));

            // ---- Types ----

            var types = new List<ProductType>();
            var families = new Dictionary<string, List<TypeRef>>(StringComparer.Ordinal);
            foreach (var same in items.GroupBy(each => TypeName(each.Item.Name!)).OrderBy(same => same.Key, StringComparer.Ordinal))
            {
                var (declaredIn, item) = same.First();
                Enter(declaredIn, item.Name!);
                var name = same.Key;
                // An enumeration is a constant object and a type of the same name.
                var constant = same.FirstOrDefault(each => each.Item.Kind == "variable");
                var alias = same.FirstOrDefault(each => each.Item.Kind == "type");
                if (same.Count() == 2 && constant.Item != null && alias.Item != null && IsEnumeration(constant.Item, alias.Item))
                {
                    file = constant.File;
                    locations[name] = Place(constant.File, constant.Item.Line, constant.Item.Column);
                    types.Add(Enumeration(constant.Item, name));
                    continue;
                }
                if (same.Count() > 1)
                {
                    Unread(declaredIn, item, name, $"{same.Count()} declarations have this name, and RaC does not know which one is the type of the design.");
                    continue;
                }
                if (item.Generics.Count > 0)
                {
                    Unread(declaredIn, item, name, "It has type parameters. No design of RaC has a generic type yet.");
                    continue;
                }
                locations[name] = Place(declaredIn, item.Line, item.Column);
                var read = item.Kind switch
                {
                    "class" => Class(item, name),
                    "interface" => Interface(item, name),
                    "type" => Family(item, name, families),
                    _ => Other(item, name)
                };
                if (read != null) types.Add(read);
            }

            // ---- Modules of functions ----

            foreach (var (module, space, export) in functionModules)
            {
                var inFile = files.FirstOrDefault(each => each.Path == $"{root}{module}.ts");
                if (inFile == null)
                {
                    Unread(index!, export, space, "index.ts exports this module, which is not a file of the package.");
                    continue;
                }
                var design = wanted.Values.FirstOrDefault(type => type.Shape == TypeShape.Module && Identifier(type.Name) == space);
                var name = design?.Name ?? space;
                Enter(inFile, name);
                var functions = (inFile.Items ?? []).Where(item => item is { Kind: "function", Exported: true }).ToList();
                locations.TryAdd(name, Place(index!, export.Line, export.Column));
                var bound = Bindings(design);
                types.Add(new(name, TypeShape.Module) { Methods = [.. functions.Select(function => Function(name, function, bound, isStatic: true)).OfType<ProductMethod>()] });
            }

            // The members of a family implement it.
            types = [.. types.Select(type => families.TryGetValue(type.Name, out var family)
                ? type with { Implements = Ordered(wanted.GetValueOrDefault(type.Name), [.. type.Implements, .. family]) } : type)];
            return new(new(product, [.. types.OrderBy(type => type.Name, StringComparer.Ordinal)]), locations, unread, errors);
        }

        // ---- Types ----

        private static bool IsEnumeration(TypeScriptItem constant, TypeScriptItem alias) =>
            constant is { Constant: true, AsConst: true, Entries: not null } && alias.Type?.Replace(" ", "", StringComparison.Ordinal) == $"(typeof{constant.Name})[keyoftypeof{constant.Name}]";

        private ProductType Enumeration(TypeScriptItem constant, string name)
        {
            var design = wanted.GetValueOrDefault(name);
            var cases = new List<string>();
            foreach (var entry in constant.Entries!)
            {
                var value = design?.Cases.FirstOrDefault(@case => Identifier(@case) == entry.Name) ?? entry.Name!;
                locations.TryAdd($"{name}.{value}", Place(file, entry.Line, entry.Column));
                cases.Add(value);
                if (entry.Value != $"\"{entry.Name}\"")
                    Unread(file, entry, $"{name}.{value}", $"It has the value {entry.Value}. The values of cases are not part of the design: only their names are read.");
            }
            return new(name, TypeShape.Enum) { Cases = cases };
        }

        private ProductType? Other(TypeScriptItem item, string name)
        {
            Unread(file, item, name, item.Kind == "variable" ? "It is a variable. The transformer writes an enumeration as a constant object as const, with a type of the same name."
                : $"It is a{(item.Kind.StartsWith('i') ? "n" : "")} {item.Kind}, which RaC does not read.");
            return null;
        }

        /// <summary>type Name = A | B: a family, whose members are classes of the product.</summary>
        private ProductType? Family(TypeScriptItem item, string name, Dictionary<string, List<TypeRef>> families)
        {
            TsType parsed;
            try
            {
                parsed = new TypeParser(item.Type ?? "").Parse();
            }
            catch (FormatException)
            {
                Unread(file, item, name, $"It is {item.Type}, which RaC does not read.");
                return null;
            }
            var members = new List<string>();
            foreach (var member in parsed.Kind == "union" ? parsed.Arguments : [parsed])
            {
                if (Map(member, null) is not DeclaredRef { } declared || declared.Component != product || interfaces.Contains(declared.Name))
                {
                    Unread(file, item, name, $"It names {member.Text}, which is not a class of the product. RaC reads a type that is the union of the classes of a family.");
                    return null;
                }
                members.Add(declared.Name);
            }
            foreach (var member in members)
            {
                if (!families.TryGetValue(member, out var family)) families[member] = family = [];
                family.Add(new DeclaredRef(product, name, []));
            }
            return new(name, TypeShape.Interface);
        }

        private ProductType Interface(TypeScriptItem item, string name)
        {
            var design = wanted.GetValueOrDefault(name);
            var implements = new List<TypeRef>();
            foreach (var written in item.Extends)
            {
                if (Map(written, null) is DeclaredRef { Component: not Unknown } declared) implements.Add(declared);
                else Unread(file, item, name, $"It extends {written}, which RaC does not read back yet: a list or a map that it is, or a type that no product of the system declares.");
            }
            var properties = new List<ProductProperty>();
            var methods = new List<ProductMethod>();
            var bindings = Bindings(design);
            foreach (var member in item.Members)
            {
                if (member.Kind == "property")
                {
                    var bound = design?.Properties.FirstOrDefault(property => property.Index.Count == 0 && Name(property.Name) == member.Name);
                    var propertyName = bound?.Name ?? Pascal(member.Name!);
                    locations.TryAdd($"{name}.{propertyName}", Place(file, member.Line, member.Column));
                    var type = member.Type == null ? Unknowable("(no type)") : Map(member.Type, bound?.Type);
                    if (member.Optional) type = new OptionalRef(type);
                    // An interface writes a property that is given once as one that is read.
                    var access = !member.Modifiers.Contains("readonly") ? PropertyAccess.Write : bound?.Access == PropertyAccess.Init ? PropertyAccess.Init : PropertyAccess.Read;
                    properties.Add(new(propertyName, type, access));
                }
                else if (member.Kind == "method" && Function(name, member, bindings, isStatic: false) is { } method) methods.Add(method);
                else if (member.Kind != "method") Unread(file, member, $"{name}.{member.Name}", $"It is a{(member.Kind.StartsWith('o') ? "n" : "")} {member.Kind} of an interface, which the transformer does not write.");
            }
            return new(name, TypeShape.Interface) { Implements = Ordered(design, implements), Properties = properties, Methods = methods };
        }

        private ProductType Class(TypeScriptItem item, string name)
        {
            var design = wanted.GetValueOrDefault(name);
            var isAbstract = item.Modifiers.Contains("abstract");
            TypeRef? @base = null;
            var implements = new List<TypeRef>();
            foreach (var written in item.Extends)
            {
                var read = Map(written, null);
                if (read is ErrorRef || read is DeclaredRef { Component: not Unknown } declared && declared.Component == product && !interfaces.Contains(declared.Name)) @base = read;
                else Unread(file, item, name, $"It extends {written}, which RaC does not read back yet: an array or a map that it is, or a class that no product of the system declares.");
            }
            foreach (var written in item.Implements)
            {
                if (Map(written, null) is DeclaredRef { Component: not Unknown } declared) implements.Add(declared);
                else Unread(file, item, name, $"It implements {written}, which RaC does not read back yet: a list that it is, or the work that it awaits.");
            }

            var members = item.Members.Where(member => !member.Modifiers.Contains("private") && member.Name?.StartsWith('#') != true).ToList();
            var fields = new List<Parameter>();
            var fieldNames = new List<string>();
            foreach (var member in members.Where(member => member.Kind == "property").ToList())
            {
                members.Remove(member);
                if (member.Modifiers.Contains("static"))
                {
                    Unread(file, member, $"{name}.{Pascal(member.Name!)}", "It is a static property, which the transformer does not write.");
                    continue;
                }
                var bound = design?.Fields.FirstOrDefault(each => Name(each.Name) == member.Name);
                var fieldName = bound?.Name ?? Pascal(member.Name!);
                locations.TryAdd($"{name}.{fieldName}", Place(file, member.Line, member.Column));
                var type = member.Type == null ? Unknowable("(no type)") : Map(member.Type, bound?.Type);
                fields.Add(new(fieldName, member.Optional ? new OptionalRef(type) : type));
                fieldNames.Add(member.Name!);
            }
            var bindings = Bindings(design);

            // Constructors: the one of the class, unless it sets the fields, then the static functions create and withAAndB,
            // which make an object of the class.
            var constructors = new List<IReadOnlyList<Parameter>>();
            var designed = design?.Constructors ?? [];
            var declaredConstructor = members.FirstOrDefault(member => member.Kind == "constructor");
            var hidden = item.Members.Any(member => member.Kind == "constructor" && member.Modifiers.Contains("private"));
            if (declaredConstructor != null)
            {
                members.Remove(declaredConstructor);
                foreach (var parameter in declaredConstructor.Parameters.Where(parameter => parameter.Modifiers.Count > 0))
                    Unread(file, declaredConstructor, name, $"Its constructor declares the property {parameter.Name}, which the transformer writes as a field.");
                var setsFields = fields.Count > 0 && declaredConstructor.Parameters.Select(parameter => parameter.Name).SequenceEqual(fieldNames, StringComparer.Ordinal);
                if (!setsFields && !declaredConstructor.Modifiers.Contains("protected"))
                {
                    var bound = designed.FirstOrDefault(parameters => parameters.Count(parameter => parameter.Direction == ParameterDirection.In) == declaredConstructor.Parameters.Count);
                    if (Function(name, declaredConstructor, bound == null ? [] : new() { [("constructor", false)] = new(name, bound, null) }, isStatic: false, isConstructor: true) is { } made)
                        constructors.Add(made.Parameters);
                }
            }
            else if (!hidden && fields.Count == 0 && (!isAbstract || designed.Count > 0)) constructors.Add([]);
            foreach (var function in members.Where(member => IsConstructor(member, name)).ToList())
            {
                members.Remove(function);
                var bound = designed.FirstOrDefault(parameters => parameters.Count(parameter => parameter.Direction == ParameterDirection.In) == function.Parameters.Count);
                if (Function(name, function with { Name = "constructor", Modifiers = [] }, bound == null ? [] : new() { [("constructor", false)] = new(name, bound, null) }, isStatic: false, isConstructor: true) is { } made)
                    constructors.Add(made.Parameters);
            }

            var (properties, rest) = Properties(name, design, members);
            var methods = new List<ProductMethod>();
            foreach (var member in rest)
            {
                if (member.Kind != "method")
                {
                    Unread(file, member, $"{name}.{member.Name}", $"It is a{(member.Kind.StartsWith('o') ? "n" : "")} {member.Kind} of the class, which RaC does not read.");
                    continue;
                }
                if (member.Name!.StartsWith('[') || member.Name == "then" || (member.Name is "item" or "setItem" && design?.Properties.Any(property => property.Index.Count > 0) == true))
                {
                    Unread(file, member, $"{name}.{member.Name}", $"It is {member.Name}, which RaC does not read back yet: an indexer, a list or a map that the type is, or the work that it awaits.");
                    continue;
                }
                if (Function(name, member, bindings, isStatic: member.Modifiers.Contains("static")) is { } method) methods.Add(method);
            }

            // A class with read-only fields that its constructor sets, and nothing else, is a value.
            var isRecord = design?.Shape == TypeShape.Record
                || (design == null && fields.Count > 0 && properties.Count == 0 && methods.Count == 0 && @base == null && implements.Count == 0);
            return new(name, isRecord ? TypeShape.Record : TypeShape.Class)
            {
                IsAbstract = isAbstract,
                Fields = fields,
                Base = @base,
                Implements = Ordered(design, implements),
                Constructors = constructors,
                Properties = properties,
                Methods = methods
            };
        }

        /// <summary>The transformer's other constructors: static functions named create or withAAndB, which return the class.</summary>
        private static bool IsConstructor(TypeScriptItem member, string name) =>
            member is { Kind: "method", Returns: { } returns } && member.Modifiers.Contains("static") && (member.Name == "create" || member.Name!.StartsWith("with", StringComparison.Ordinal))
            && (returns == name || returns.StartsWith(name + "<", StringComparison.Ordinal));

        /// <summary>
        /// The properties among members: get x, with set x when it can be set, or with withX(x) that returns the class when
        /// it is given once. The other members come second.
        /// </summary>
        private (List<ProductProperty> Properties, List<TypeScriptItem> Others) Properties(string name, ProductType? design, List<TypeScriptItem> members)
        {
            var rest = new List<TypeScriptItem>(members);
            var properties = new List<ProductProperty>();
            foreach (var getter in members.Where(member => member.Kind == "get"))
            {
                rest.Remove(getter);
                if (getter.Modifiers.Contains("static"))
                {
                    Unread(file, getter, $"{name}.{Pascal(getter.Name!)}", "It is a static property, which the transformer does not write.");
                    continue;
                }
                var bound = design?.Properties.FirstOrDefault(property => property.Index.Count == 0 && Name(property.Name) == getter.Name);
                var propertyName = bound?.Name ?? Pascal(getter.Name!);
                var access = PropertyAccess.Read;
                if (rest.FirstOrDefault(other => other.Kind == "set" && other.Name == getter.Name) is { } setter)
                {
                    rest.Remove(setter);
                    access = PropertyAccess.Write;
                }
                else if (rest.FirstOrDefault(other => other is { Kind: "method", Parameters.Count: 1 } && other.Name == $"with{Pascal(getter.Name!)}" && !other.Modifiers.Contains("static")
                    && other.Returns is { } returns && (returns == name || returns == "this")) is { } with)
                {
                    rest.Remove(with);
                    access = PropertyAccess.Init;
                }
                locations.TryAdd($"{name}.{propertyName}", Place(file, getter.Line, getter.Column));
                properties.Add(new(propertyName, getter.Returns == null ? Unknowable("(no type)") : Map(getter.Returns, bound?.Type), access)
                {
                    Visibility = getter.Modifiers.Contains("protected") ? Visibility.Protected : Visibility.Public,
                    Inheritance = InheritanceOf(getter.Modifiers)
                });
            }
            foreach (var setter in rest.Where(member => member.Kind == "set").ToList())
            {
                rest.Remove(setter);
                Unread(file, setter, $"{name}.{Pascal(setter.Name!)}", "It is a property that can be set and not read, which the transformer does not write.");
            }
            return (properties, rest);
        }

        /// <summary>
        /// The methods of the design by the names that the transformer gives them, and whether they are static: the first of
        /// a name keeps it, and the others add the names of their parameters, as TypeScript has no overloading.
        /// </summary>
        private static Dictionary<(string Name, bool IsStatic), ProductMethod> Bindings(ProductType? design)
        {
            var bound = new Dictionary<(string, bool), ProductMethod>();
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var method in design?.Methods ?? [])
            {
                var name = Name(method.Name);
                var inputs = method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In);
                name = used.Add(name) ? name : $"{name}With{string.Join("And", inputs.Select(parameter => Pascal(parameter.Name)))}";
                if (method.IsStatic && FunctionMembers.Contains(name)) name += "_";
                bound.TryAdd((name, method.IsStatic || design!.Shape == TypeShape.Module), method);
            }
            return bound;
        }

        private static readonly HashSet<string> FunctionMembers = ["arguments", "caller", "length", "name", "prototype"];

        /// <summary>A function as a method of the design, whose bindings give the names that TypeScript loses. Null when it cannot be read.</summary>
        private ProductMethod? Function(string type, TypeScriptItem function, Dictionary<(string Name, bool IsStatic), ProductMethod> bindings, bool isStatic, bool isConstructor = false)
        {
            var bound = bindings.GetValueOrDefault((function.Name!, isStatic));
            var methodName = bound?.Name ?? Pascal(function.Name!.TrimEnd('_'));
            var subject = isConstructor ? type : $"{type}.{methodName}";
            if (function.Generics.Count > 0)
            {
                Unread(file, function, subject, "It has type parameters, which RaC does not read back yet.");
                return null;
            }
            if (!isConstructor) locations.TryAdd(subject, Place(file, function.Line, function.Column));

            var inputs = bound?.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In).ToList() ?? [];
            var parameters = new List<Parameter>();
            foreach (var parameter in function.Parameters)
            {
                if (parameter.Rest)
                {
                    Unread(file, function, subject, $"It takes ...{parameter.Name}, which the transformer does not write.");
                    return null;
                }
                var input = inputs.FirstOrDefault(each => Name(each.Name) == parameter.Name);
                var read = parameter.Type == null ? Unknowable("(no type)") : Map(parameter.Type, input?.Type);
                parameters.Add(new(input?.Name ?? parameter.Name, read) { HasDefault = parameter.Optional || parameter.Default != null });
            }
            var value = bound?.Returns;
            TypeRef? returns = function.Returns is null or "void" ? null : function.Returns == "this" ? new DeclaredRef(product, self, []) : Map(function.Returns, value);
            return new(methodName, parameters, returns)
            {
                // The transformer marks the function of an operation of the system with its ID, as a comment of one word.
                Operation = function.Doc is { Length: > 0 } doc && !doc.Any(char.IsWhiteSpace) && doc.Contains(':') ? doc : null,
                IsStatic = isStatic && !isConstructor,
                Visibility = function.Modifiers.Contains("protected") ? Visibility.Protected : Visibility.Public,
                Inheritance = InheritanceOf(function.Modifiers)
            };
        }

        private static Inheritance InheritanceOf(IReadOnlyList<string> modifiers) =>
            modifiers.Contains("abstract") ? Inheritance.Abstract : modifiers.Contains("override") ? Inheritance.Override : Inheritance.None;

        /// <summary>The types that a type implements, in the order of the design, then in the order of the code.</summary>
        private static List<TypeRef> Ordered(ProductType? design, IEnumerable<TypeRef> found)
        {
            var order = (design?.Implements ?? []).Select(type => type.ToString()).ToList();
            return [.. found.Select((type, index) => (type, index)).OrderBy(each => order.IndexOf(each.type.ToString()) is var at and >= 0 ? at : order.Count + each.index).Select(each => each.type)];
        }

        // ---- Types of members ----

        private TypeRef Map(string text, TypeRef? expectedType)
        {
            TsType parsed;
            try
            {
                parsed = new TypeParser(text).Parse();
            }
            catch (FormatException)
            {
                return Unknowable(text);
            }
            return Map(parsed, expectedType);
        }

        private TypeRef Map(TsType type, TypeRef? expectedType)
        {
            switch (type.Kind)
            {
                case "union":
                    var present = type.Arguments.Where(each => each is not { Kind: "name", Name: "undefined" }).ToList();
                    if (present.Count == 1 && present.Count < type.Arguments.Count)
                        return new OptionalRef(Map(present[0], TypeRef.ValueOf(expectedType)));
                    return Unknowable(type.Text);
                case "array":
                    var item = Map(type.Arguments[0], TypeRef.ItemOf(expectedType));
                    return type.Readonly ? new ListRef(item) : expectedType is ArrayRef ? new ArrayRef(item) : new MutableListRef(item);
                case "tuple":
                    return type.Arguments.Count < 2 ? Unknowable(type.Text)
                        : new TupleRef([.. type.Arguments.Select((each, index) => Map(each, (expectedType as TupleRef)?.Items.ElementAtOrDefault(index)))]);
                case "function":
                    var output = type.Output!;
                    if (type.Arguments is [var left, var right] && left.Text == right.Text && output is { Kind: "name", Name: "boolean" } && expectedType is EqualityRef equality)
                        return new EqualityRef(Map(left, equality.Item));
                    var callback = expectedType as CallbackRef;
                    return new CallbackRef([.. type.Arguments.Select((each, index) => Map(each, callback?.Parameters.ElementAtOrDefault(index)))],
                        output is { Kind: "name", Name: "void" } ? null : Map(output, callback?.Returns));
                case "constructor":
                    return type.Text.Replace(" ", "", StringComparison.Ordinal) == "abstractnew(...args:never[])=>unknown" ? new TypeInfoRef() : Unknowable(type.Text);
                case "name":
                    break;
                default:
                    return Unknowable(type.Text);
            }
            var arguments = type.Arguments;
            switch (type.Name, arguments.Count)
            {
                case ("boolean", 0): return new BasicRef(BasicType.Bool);
                case ("number", 0): return new BasicRef(expectedType is BasicRef { Type: BasicType.Int32 } ? BasicType.Int32 : BasicType.Float64);
                case ("bigint", 0): return new BasicRef(BasicType.Int64);
                case ("string", 0): return new BasicRef(BasicType.Text);
                case ("unknown", 0): return new AnyRef();
                case ("this", 0): return new DeclaredRef(product, self, []);
                case ("ReadonlyArray", 1): return new ListRef(Map(arguments[0], TypeRef.ItemOf(expectedType)));
                case ("Array", 1): return expectedType is ArrayRef ? new ArrayRef(Map(arguments[0], TypeRef.ItemOf(expectedType))) : new MutableListRef(Map(arguments[0], TypeRef.ItemOf(expectedType)));
                case ("Iterable", 1): return new SequenceRef(Map(arguments[0], TypeRef.ItemOf(expectedType)));
                case ("Iterator", 1): return new IteratorRef(Map(arguments[0], (expectedType as IteratorRef)?.Item));
                case ("Map", 2):
                    var map = expectedType as MapRef;
                    return new MapRef(Map(arguments[0], map?.Key), Map(arguments[1], map?.Value));
                case ("Promise", 1): return new AsyncRef(arguments[0] is { Kind: "name", Name: "void" } ? null : Map(arguments[0], (expectedType as AsyncRef)?.Value));
                case ("AbortSignal", 0): return new CancellationRef();
                case ("globalThis.Error", 0): return new ErrorRef();
                case ("Error", 0) when !imports.ContainsKey("Error") && !names.Contains("Error"): return new ErrorRef();
            }
            return Declared(type);
        }

        /// <summary>A type of a product: one that the file imports from a module of the package or from a product, or one of the file.</summary>
        private TypeRef Declared(TsType type)
        {
            TypeRef[] arguments = [.. type.Arguments.Select(argument => Map(argument, null))];
            var (module, simple) = imports.TryGetValue(type.Name, out var imported) ? imported : ("", type.Name);
            if (module.Length == 0 || Local(module) != null)
            {
                var name = wanted.Values.FirstOrDefault(each => Identifier(each.Name) == simple)?.Name ?? simple;
                return names.Contains(name) ? new DeclaredRef(product, name, arguments) : Unknowable(type.Text);
            }
            return packages.TryGetValue(module, out var component) && component != product && others[component].FirstOrDefault(each => Identifier(each) == simple) is { } known
                ? new DeclaredRef(component, known, arguments) : Unknowable(type.Text);
        }


        // ---- The place being read ----

        /// <summary>Starts reading a type of a file: the names that the file imports.</summary>
        private void Enter(TypeScriptDeclaredFile inFile, string type)
        {
            file = inFile;
            self = wanted.Values.FirstOrDefault(each => Identifier(each.Name) == type)?.Name ?? type;
            imports = new(StringComparer.Ordinal);
            foreach (var import in (inFile.Items ?? []).Where(item => item.Kind == "import"))
            {
                foreach (var written in import.Names)
                {
                    var (name, alias) = Alias(written.StartsWith("type ", StringComparison.Ordinal) ? written[5..] : written);
                    imports[alias] = (import.Name!, name);
                }
            }
        }

        private string Place(TypeScriptDeclaredFile inFile, int line, int column) => $"{shown}/{inFile.Path}({line},{column})";

        private void Unread(TypeScriptDeclaredFile inFile, TypeScriptItem item, string subject, string reason) => unread.Add(new(Place(inFile, item.Line, item.Column), subject, reason));

        private static string? PackageOf(string component)
        {
            try
            {
                return $"{TypeScriptTransformer.Scope}/{TypeScriptTransformer.Package(component)}";
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }

    /// <summary>The module of the package that a relative path names, such as order-coordinator for ./order-coordinator.ts, or null.</summary>
    private static string? Local(string module)
    {
        if (!module.StartsWith("./", StringComparison.Ordinal) || module[2..].Contains('/')) return null;
        var name = module[2..];
        return name.EndsWith(".ts", StringComparison.Ordinal) ? name[..^3] : name;
    }

    // ---- TypeScript types ----

    /// <summary>
    /// A type as TypeScript's printer writes it. Kind is name (with its type arguments), array (Readonly for readonly T[]),
    /// union, tuple, function (the types of its parameters, and its Output), constructor or other.
    /// </summary>
    private sealed record TsType(string Kind, string Name, IReadOnlyList<TsType> Arguments, string Text)
    {
        public bool Readonly { get; init; }
        public TsType? Output { get; init; }
    }

    /// <summary>Parses a type, such as readonly (string | undefined)[] or (value: T) => Promise&lt;void&gt;.</summary>
    private sealed class TypeParser(string text)
    {
        private int at;

        public TsType Parse()
        {
            var type = Union();
            Space();
            return at == text.Length ? type : throw new FormatException($"{text} has more after a type, at {at}.");
        }

        private TsType Union()
        {
            Space();
            var start = at;
            Eat("|");
            var members = new List<TsType> { Intersection() };
            while (Eat("|")) members.Add(Intersection());
            return members.Count == 1 ? members[0] : new("union", "", members, Cut(start));
        }

        private TsType Intersection()
        {
            Space();
            var start = at;
            var first = Operator();
            if (!Peek('&')) return first;
            while (Eat("&")) Operator();
            return new("other", "", [], Cut(start));
        }

        private TsType Operator()
        {
            Space();
            var start = at;
            if (Keyword("readonly"))
            {
                var inner = Operator();
                return inner.Kind == "array" ? inner with { Readonly = true, Text = Cut(start) } : new("other", "", [], Cut(start));
            }
            if (Keyword("keyof") || Keyword("typeof") || Keyword("unique"))
            {
                Operator();
                return new("other", "", [], Cut(start));
            }
            if (Keyword("abstract") || Peek("new "))
            {
                Keyword("new");
                Expect("(");
                Parameters();
                Expect("=>");
                Union();
                return new("constructor", "", [], Cut(start));
            }
            var type = Primary();
            while (Peek('['))
            {
                at++;
                if (Eat("]")) type = new("array", "", [type], Cut(start));
                else
                {
                    Union();
                    Expect("]");
                    type = new("other", "", [], Cut(start));
                }
            }
            return type;
        }

        private TsType Primary()
        {
            Space();
            var start = at;
            if (Peek('('))
            {
                // A function type, or a type in parentheses.
                var mark = at;
                at++;
                try
                {
                    var parameters = Parameters();
                    Expect("=>");
                    var output = Union();
                    return new("function", "", parameters, Cut(start)) { Output = output };
                }
                catch (FormatException)
                {
                    at = mark + 1;
                }
                var inner = Union();
                Expect(")");
                return inner;
            }
            if (Eat("["))
            {
                var items = new List<TsType>();
                while (!Eat("]"))
                {
                    items.Add(Union());
                    if (!Eat(",") && !Peek(']')) throw new FormatException($"{text} has no closing ] at {at}.");
                }
                return new("tuple", "", items, Cut(start));
            }
            if (Peek('"') || Peek('\'') || Peek('`') || (at < text.Length && (char.IsDigit(text[at]) || text[at] == '-')) || Peek('{'))
            {
                Skip();
                return new("other", "", [], Cut(start));
            }
            var name = Word();
            while (Peek('.') && !Peek("..."))
            {
                at++;
                name += "." + Word();
            }
            var arguments = new List<TsType>();
            if (Eat("<"))
            {
                while (!Eat(">"))
                {
                    arguments.Add(Union());
                    if (!Eat(",") && !Peek('>')) throw new FormatException($"{text} has no closing > at {at}.");
                }
            }
            return new("name", name, arguments, Cut(start));
        }

        /// <summary>The parameters of a function type, after its (, up to and with its ).</summary>
        private List<TsType> Parameters()
        {
            var types = new List<TsType>();
            Space();
            while (!Eat(")"))
            {
                Eat("...");
                Word();
                Eat("?");
                Expect(":");
                types.Add(Union());
                if (!Eat(",") && !Peek(')')) throw new FormatException($"{text} has no closing ) at {at}.");
            }
            return types;
        }

        // A literal or an object type, which RaC does not read: up to the end of its brackets or its quotes.
        private void Skip()
        {
            var depth = 0;
            var quote = '\0';
            while (at < text.Length)
            {
                var c = text[at];
                if (quote != '\0')
                {
                    if (c == '\\') at++;
                    else if (c == quote) quote = '\0';
                }
                else if (c is '"' or '\'' or '`') quote = c;
                else if (c is '{' or '(' or '[' or '<') depth++;
                else if (c is '}' or ')' or ']' or '>')
                {
                    if (depth == 0) return;
                    depth--;
                }
                else if (depth == 0 && c is '|' or '&' or ',') return;
                at++;
                if (depth == 0 && quote == '\0' && at < text.Length && text[at] == ' ') return;
            }
        }

        private string Word()
        {
            Space();
            var start = at;
            while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] is '_' or '$')) at++;
            return at > start ? text[start..at] : throw new FormatException($"{text} has no name at {at}.");
        }

        private bool Keyword(string word)
        {
            Space();
            if (string.CompareOrdinal(text, at, word + " ", 0, word.Length + 1) != 0) return false;
            at += word.Length + 1;
            return true;
        }

        private bool Peek(char c)
        {
            Space();
            return at < text.Length && text[at] == c;
        }

        private bool Peek(string token)
        {
            Space();
            return string.CompareOrdinal(text, at, token, 0, token.Length) == 0;
        }

        private bool Eat(string token)
        {
            Space();
            if (string.CompareOrdinal(text, at, token, 0, token.Length) != 0) return false;
            at += token.Length;
            return true;
        }

        private void Expect(string token)
        {
            if (!Eat(token)) throw new FormatException($"{text} has no {token} at {at}.");
        }

        private void Space()
        {
            while (at < text.Length && text[at] == ' ') at++;
        }

        private string Cut(int start) => text[start..at].Trim();
    }

    // ---- Names ----

    /// <summary>What an import or an export names, and the name that the file uses: A as B gives (A, B).</summary>
    private static (string Name, string Alias) Alias(string written) =>
        written.IndexOf(" as ", StringComparison.Ordinal) is var cut and >= 0 ? (written[..cut], written[(cut + 4)..]) : (written, written);

    /// <summary>The name of a member or a parameter as the transformer writes it.</summary>
    private static string Name(string name)
    {
        var camel = TypeScriptTransformer.Camel(name);
        return camel is "constructor" or "then" ? camel + "_" : camel;
    }

    /// <summary>paymentRetry gives PaymentRetry.</summary>
    private static string Pascal(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];

    private static DeclaredRef Unknowable(string text) => new(Unknown, text, []);

    private static string Identifier(string name) => TypeScriptLanguage.Instance.Identifier(name).Text;

    private static string Load(string name)
    {
        using var stream = typeof(TypeScriptReader).Assembly.GetManifestResourceStream("RaC.Templates.TypeScript.Reader." + name)
            ?? throw new InvalidOperationException($"{name} of the TypeScript reader is not a resource of {typeof(TypeScriptReader).Assembly.GetName().Name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
