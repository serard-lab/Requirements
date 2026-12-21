using System.Text;
using System.Text.Json;
using RaC.Scaffold.Model;

namespace RaC.Templates.Rust;

/// <summary>What the reader wrote: the declarations of each file that syn parsed.</summary>
/// <param name="Reader">The version of the reader, which must be <see cref="RustReader.Version"/>.</param>
public sealed record RustDeclarations(string Reader, IReadOnlyList<RustDeclaredFile> Files);

/// <param name="Path">Relative to the workspace, with / between folders.</param>
/// <param name="Error">Where and why syn could not parse it. The file then has no items.</param>
public sealed record RustDeclaredFile(string Path, string? Error, IReadOnlyList<RustItem>? Items);

/// <summary>
/// An item of a file, or a member of a trait or an impl block. Kind is struct, enum, trait, impl, fn, mod, use or other,
/// and fn for a member function. Types are written as the source writes them, with the spacing of rustfmt.
/// </summary>
public sealed record RustItem
{
    public string Kind { get; init; } = "fn";

    /// <summary>The name; for an impl block, the type that it is for, such as Node&lt;T&gt;; for a use, its tree.</summary>
    public string Name { get; init; } = "";
    public int Line { get; init; }
    public int Column { get; init; }

    /// <summary>Whether it is pub. The members of a trait and those of a trait's impl block are not.</summary>
    public bool Public { get; init; }
    public string? Doc { get; init; }
    public IReadOnlyList<string> Attributes { get; init; } = [];

    /// <summary>The parameters of a type or a function as written, such as T: Clone.</summary>
    public IReadOnlyList<string> Generics { get; init; } = [];

    /// <summary>named, tuple or unit, for a struct.</summary>
    public string? Shape { get; init; }
    public IReadOnlyList<RustField> Fields { get; init; } = [];
    public IReadOnlyList<RustVariant> Variants { get; init; } = [];

    /// <summary>The supertraits of a trait.</summary>
    public IReadOnlyList<string> Parents { get; init; } = [];

    /// <summary>The functions and other members of a trait or an impl block.</summary>
    public IReadOnlyList<RustItem> Members { get; init; } = [];

    /// <summary>The trait that an impl block implements, or null for the type's own functions.</summary>
    public string? Trait { get; init; }

    /// <summary>The paths that a use brings in, such as crate::Closed or contracts::RequestPayment as Request.</summary>
    public IReadOnlyList<string> Paths { get; init; } = [];

    /// <summary>A module whose items are written in its declaration.</summary>
    public bool Inline { get; init; }

    /// <summary>What another item is: const, static, type, union, macro or item.</summary>
    public string? What { get; init; }
    public bool Async { get; init; }

    /// <summary>&amp;self, &amp;mut self, self or mut self, or null for a function without one.</summary>
    public string? Receiver { get; init; }
    public IReadOnlyList<RustParameter> Parameters { get; init; } = [];
    public string? Returns { get; init; }

    /// <summary>Whether a function has a body: false for one that a trait requires.</summary>
    public bool Body { get; init; }
}

/// <param name="Name">The name of a named field, or the position of one of a tuple.</param>
public sealed record RustField(string Name, int Line, int Column, bool Public, string Type, string? Doc);

/// <param name="Shape">named, tuple or unit.</param>
/// <param name="Value">The discriminant, as written, or null.</param>
public sealed record RustVariant(string Name, int Line, int Column, string? Doc, string Shape, IReadOnlyList<RustField> Fields, string? Value);

/// <param name="Name">The pattern, as written: a name, mut name or _.</param>
public sealed record RustParameter(string Name, int Line, int Column, string Type);

/// <summary>A public declaration that the reader does not express.</summary>
/// <param name="Location">The file, the line and the column, such as Orders.Rust/crates/orders/src/lib.rs(9,13).</param>
/// <param name="Subject">The declaration, as the design names it, such as OrderCoordinator.PaymentRetry.</param>
public sealed record RustUnread(string Location, string Subject, string Reason);

/// <summary>The public declarations of a product as its Rust sources have them, in the terms of the design.</summary>
/// <param name="Locations">Where each declaration is written, by Type or Type.Member, as the design names them.</param>
/// <param name="Errors">The files that syn could not parse. A product with one cannot be compared.</param>
public sealed record RustObservation(ProductModel Model, IReadOnlyDictionary<string, string> Locations, IReadOnlyList<RustUnread> Unread, IReadOnlyList<string> Errors);

/// <summary>
/// The reverse of <see cref="RustTransformer"/>: the public declarations of a product's crate, back in the terms of its
/// design. syn reads them, in a reader that cargo builds and runs with the toolchain of the workspace; nothing of the
/// product is built or run. Rust says less than the design, so the projection that the design expects is the binding for
/// what Rust loses:
/// <list type="bullet">
/// <item>A name that the transformer would write for a member of the design is that member: handle_payment_rejection is
/// HandlePaymentRejection, and order_id is OrderId. Another name is a new member, in the case of the design.</item>
/// <item>A Vec or a slice is the list that the design has at the same place: a list, a list that the receiver changes, a
/// sequence or an array. A reference is what it refers to, and a Box what it holds.</item>
/// <item>The transformer writes a property of a class or a trait as a function of &amp;self without parameters, and an
/// operation as one of &amp;mut self. A function of &amp;self that starts with to_ is an operation too.</item>
/// <item>A type is public when it is pub and lib.rs gives it with pub use, or when its module is pub.</item>
/// </list>
/// What the reader does not express is listed as unread, so that nobody takes its absence for agreement.
/// </summary>
public static class RustReader
{
    /// <summary>The version of what the reader reads, and of the program, which writes it in its output.</summary>
    public const string Version = "1.0.0";

    /// <summary>The component of a type that no product declares.</summary>
    public const string Unknown = "?";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    // The traits that a struct derives or implements for itself, which are not part of a design.
    private static readonly HashSet<string> Derived =
    [
        "Clone", "Copy", "Debug", "Default", "Eq", "Hash", "Ord", "PartialEq", "PartialOrd",
        "std::clone::Clone", "std::fmt::Debug", "std::default::Default", "std::fmt::Display", "Display"
    ];

    /// <summary>The files of the reader's cargo package, by their path in it.</summary>
    public static IReadOnlyList<(string Path, string Text)> Program { get; } =
        [("Cargo.toml", Load("Cargo.toml")), ("Cargo.lock", Load("Cargo.lock")), ("main.rs", Load("main.rs"))];

    /// <summary>The folder of a product's sources in its workspace, which the reader reads: crates/orders/src for Orders.</summary>
    public static string Folder(string product) => $"crates/{RustTransformer.Crate(product)}/src";

    /// <exception cref="InvalidDataException">The text is not what the reader of this version writes.</exception>
    public static RustDeclarations Parse(string json)
    {
        RustDeclarations? declarations;
        try
        {
            declarations = JsonSerializer.Deserialize<RustDeclarations>(json, Options);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"The declarations are not what the Rust reader writes: {error.Message}", error);
        }
        if (declarations?.Files == null) throw new InvalidDataException("The declarations are not what the Rust reader writes: they have no files.");
        return declarations.Reader == Version ? declarations
            : throw new InvalidDataException($"The declarations were written by version {declarations.Reader} of the Rust reader, and RaC reads those of version {Version}.");
    }

    /// <param name="product">The name of the product, such as Orders.</param>
    /// <param name="shown">The folder of its workspace, as locations name it, such as Orders.Rust.</param>
    /// <param name="expected">The product that the design gives, which binds what Rust does not say. Null when the design has none.</param>
    /// <param name="others">The names of the types of the products that this one may use, by product.</param>
    /// <summary>The module of the JSON codec of a shared package's messages, which the reader skips.</summary>
    public const string WireModule = "wire";

    public static RustObservation Read(string product, string shown, RustDeclarations declarations, ProductModel? expected, IReadOnlyDictionary<string, IReadOnlySet<string>> others) =>
        new Reading(product, shown, declarations, expected, others).Run();

    private sealed class Reading(string product, string shown, RustDeclarations declarations, ProductModel? expected, IReadOnlyDictionary<string, IReadOnlySet<string>> others)
    {
        private readonly string root = Folder(product) + "/";
        private readonly Dictionary<string, ProductType> wanted = (expected?.Types ?? []).ToDictionary(type => type.Name, StringComparer.Ordinal);
        private readonly List<RustUnread> unread = [];
        private readonly SortedDictionary<string, string> locations = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> crates = new(StringComparer.Ordinal);
        private readonly HashSet<string> names = new(StringComparer.Ordinal);

        // The file and the item being read.
        private RustDeclaredFile file = null!;
        private Dictionary<string, string> imports = [];
        private HashSet<string> parameters = [];
        private string self = "";

        // The JSON codec of a shared package, which RaC writes beside the design and does not read: the module wire, unless
        // a type of the design has that module.
        private bool IsCodec(string module) => module == WireModule && !wanted.Keys.Any(name => Module(name) == WireModule);

        public RustObservation Run()
        {
            var errors = declarations.Files.Where(each => each.Error != null).Select(each => $"{shown}/{each.Path}: {each.Error}").ToList();
            foreach (var component in others.Keys)
                if (Crate(component) is { } name) crates.TryAdd(name, component);
            crates[RustTransformer.Crate(product)] = product;
            var files = declarations.Files.Where(each => each.Error == null && each.Path.StartsWith(root, StringComparison.Ordinal)).ToList();

            // ---- What lib.rs makes public ----

            var lib = files.FirstOrDefault(each => each.Path == root + "lib.rs");
            var modules = new Dictionary<string, bool>(StringComparer.Ordinal);
            var exported = new HashSet<(string Module, string Name)>();
            foreach (var item in lib?.Items ?? [])
            {
                if (item.Kind == "mod")
                {
                    if (item.Inline) Unread(lib!, item, item.Name, "It is a module written inside lib.rs. RaC reads the modules that have a file of their own.");
                    else if (!IsCodec(item.Name)) modules[item.Name] = item.Public;
                }
                if (item is not { Kind: "use", Public: true }) continue;
                foreach (var path in item.Paths)
                {
                    var parts = (path.StartsWith("self::", StringComparison.Ordinal) ? path[6..] : path.StartsWith("crate::", StringComparison.Ordinal) ? path[7..] : path).Split("::");
                    if (parts.Length == 2 && modules.ContainsKey(parts[0]) && !parts[1].Contains(' ')) exported.Add((parts[0], parts[1]));
                    else if (parts.Length == 2 && modules.ContainsKey(parts[0])) Unread(lib!, item, parts[1].Split(' ')[0], $"lib.rs gives it as {parts[1].Split(' ')[^1]}. RaC reads a type by its own name.");
                }
            }

            // ---- The public items, by module ----

            var items = new List<(RustDeclaredFile File, RustItem Item, string Module)>();
            var impls = new List<(RustDeclaredFile File, RustItem Item)>();
            foreach (var each in files)
            {
                var relative = each.Path[root.Length..];
                var module = relative == "lib.rs" ? "" : !relative.Contains('/') && relative.EndsWith(".rs", StringComparison.Ordinal) ? relative[..^3] : null;
                if (module != null && IsCodec(module)) continue;
                foreach (var item in each.Items ?? [])
                {
                    if (item.Kind == "impl")
                    {
                        if (module != null && (module == "" || modules.ContainsKey(module))) impls.Add((each, item));
                        continue;
                    }
                    if (!item.Public || item.Kind is "use" or "mod") continue;
                    if (module == null || (module != "" && !modules.ContainsKey(module)))
                    {
                        Unread(each, item, item.Name, "lib.rs does not declare its module. RaC reads the modules that lib.rs declares.");
                        continue;
                    }
                    var isPublic = module == "" || modules[module] || exported.Contains((module, item.Name));
                    if (isPublic) items.Add((each, item, module));
                }
            }

            string TypeName(string rust) => wanted.Values.FirstOrDefault(type => Identifier(type.Name) == rust)?.Name ?? rust;
            foreach (var (_, item, _) in items.Where(each => each.Item.Kind is "struct" or "enum" or "trait")) names.Add(TypeName(item.Name));

            // ---- Types ----

            var types = new List<ProductType>();
            var families = new Dictionary<string, List<TypeRef>>(StringComparer.Ordinal);
            foreach (var same in items.Where(each => each.Item.Kind is "struct" or "enum" or "trait").GroupBy(each => TypeName(each.Item.Name)).OrderBy(same => same.Key, StringComparer.Ordinal))
            {
                var (declaredIn, item, _) = same.First();
                Enter(declaredIn, item.Name, item.Generics);
                var name = same.Key;
                if (same.Count() > 1)
                {
                    Unread(declaredIn, item, name, $"{same.Count()} declarations have this name, and RaC does not know which one lib.rs gives.");
                    continue;
                }
                if (item.Generics.Count > 0)
                {
                    Unread(declaredIn, item, name, "It has type parameters. No design of RaC has a generic type yet.");
                    continue;
                }
                locations[name] = Place(declaredIn, item.Line, item.Column);
                var own = impls.Where(each => BaseName(each.Item.Name) == item.Name).ToList();
                var read = item.Kind switch
                {
                    "enum" => Enumeration(item, name, own, families),
                    "trait" => Trait(item, name),
                    _ => Structure(item, name, own)
                };
                if (read != null) types.Add(read);
            }

            // ---- Modules of functions, and the other public items ----

            foreach (var group in items.Where(each => each.Item.Kind == "fn").GroupBy(each => each.Module))
            {
                var (declaredIn, _, module) = group.First();
                if (module == "" || !modules[module])
                {
                    foreach (var (_, function, _) in group) Unread(declaredIn, function, function.Name, "It is a free function outside a pub module. The transformer writes the functions of a module of the design in a pub module.");
                    continue;
                }
                var design = wanted.Values.FirstOrDefault(type => type.Shape == TypeShape.Module && Module(type.Name) == module);
                var name = design?.Name ?? Pascal(module);
                Enter(declaredIn, name, []);
                locations.TryAdd(name, Place(declaredIn, group.First().Item.Line, group.First().Item.Column));
                types.Add(new(name, TypeShape.Module) { Methods = [.. group.Select(each => Function(name, each.Item, design, true))] });
            }
            foreach (var (declaredIn, item, _) in items.Where(each => each.Item.Kind == "other"))
                Unread(declaredIn, item, item.Name, $"It is a public {item.What}. RaC reads structs, enums, traits and the functions of a pub module.");

            // The members of a family implement it.
            types = [.. types.Select(type => families.TryGetValue(type.Name, out var family) ? type with { Implements = [.. type.Implements, .. family] } : type)];
            return new(new(product, [.. types.OrderBy(type => type.Name, StringComparer.Ordinal)]), locations, unread, errors);
        }

        // ---- Types ----

        /// <summary>An enum of names is an enumeration. One whose variants each hold a type of the product, which converts into it, is a family.</summary>
        private ProductType? Enumeration(RustItem item, string name, List<(RustDeclaredFile File, RustItem Item)> own, Dictionary<string, List<TypeRef>> families)
        {
            var design = wanted.GetValueOrDefault(name);
            if (item.Variants.All(variant => variant.Shape == "unit"))
            {
                var cases = new List<string>();
                foreach (var variant in item.Variants)
                {
                    var value = design?.Cases.FirstOrDefault(@case => Identifier(@case) == variant.Name) ?? variant.Name;
                    locations.TryAdd($"{name}.{value}", Place(file, variant.Line, variant.Column));
                    cases.Add(value);
                    if (variant.Value != null) Unread(file, variant.Line, variant.Column, $"{name}.{value}", $"It has the value {variant.Value}. The values of cases are not part of the design: only their names are read.");
                }
                foreach (var (inFile, impl) in own) ImplOfValue(inFile, impl, name, "An enumeration of the design has cases only.");
                return new(name, TypeShape.Enum) { Cases = cases };
            }

            var converted = own.Where(each => each.Item.Trait is { } contract && contract.StartsWith("From<", StringComparison.Ordinal)).Select(each => each.Item.Trait!).ToHashSet(StringComparer.Ordinal);
            var members = new List<string>();
            foreach (var variant in item.Variants)
            {
                if (variant is not { Shape: "tuple", Fields: [var held] } || Map(held.Type, null) is not DeclaredRef { } member || member.Component != product || !converted.Contains($"From<{held.Type}>"))
                {
                    Unread(file, item, name, $"Its variant {variant.Name} does not hold one type of the product that converts into it. RaC reads an enum of names, or the family of the types that it holds.");
                    return null;
                }
                members.Add(member.Name);
            }
            foreach (var member in members)
            {
                if (!families.TryGetValue(member, out var family)) families[member] = family = [];
                family.Add(new DeclaredRef(product, name, []));
            }
            foreach (var (inFile, impl) in own.Where(each => each.Item.Trait is not { } contract || !contract.StartsWith("From<", StringComparison.Ordinal)))
                ImplOfValue(inFile, impl, name, "A family of the design names its members only.");
            return new(name, TypeShape.Interface);
        }

        private void ImplOfValue(RustDeclaredFile inFile, RustItem impl, string name, string reason)
        {
            if (impl.Trait is { } contract && Derived.Contains(Generic(contract))) return;
            foreach (var function in impl.Members.Where(member => member.Public || impl.Trait != null))
                Unread(inFile, function, $"{name}.{Pascal(function.Name)}", reason);
        }

        /// <summary>A trait: an interface, whose properties are functions of &amp;self and whose operations are functions of &amp;mut self.</summary>
        private ProductType? Trait(RustItem item, string name)
        {
            var design = wanted.GetValueOrDefault(name);
            if (item.Members.Any(member => member.Kind == "fn" && member.Body))
            {
                Unread(file, item, name, "It provides functions. The transformer writes an abstract class so, which RaC does not read back yet.");
                return null;
            }
            foreach (var member in item.Members.Where(member => member.Kind != "fn"))
                Unread(file, member, $"{name}.{member.Name}", $"It is an associated {member.What}. RaC reads the functions of a trait.");
            var functions = item.Members.Where(member => member.Kind == "fn").ToList();
            var (properties, rest) = Properties(name, design, functions);
            var methods = new List<ProductMethod>();
            foreach (var function in rest)
            {
                if (function.Receiver == null)
                {
                    Unread(file, function, $"{name}.{Pascal(function.Name)}", "It is an associated function, which a trait object cannot call. The transformer writes no such function in a trait.");
                    continue;
                }
                methods.Add(Function(name, function, design, false));
            }
            return new(name, TypeShape.Interface)
            {
                Properties = properties,
                Methods = methods,
                Implements = Ordered(design, item.Parents.Select(parent => Map(parent, null)))
            };
        }

        /// <summary>A struct: a record, whose public fields are its fields, or a class, whose functions are its members.</summary>
        private ProductType? Structure(RustItem item, string name, List<(RustDeclaredFile File, RustItem Item)> own)
        {
            var design = wanted.GetValueOrDefault(name);
            if (item.Shape == "tuple")
            {
                Unread(file, item, name, "It is a tuple struct. The transformer writes the fields of a design with names.");
                return null;
            }
            var fields = new List<Parameter>();
            foreach (var field in item.Fields.Where(field => field.Public))
            {
                var bound = design?.Fields.FirstOrDefault(each => RustTransformer.Snake(each.Name) == field.Name);
                var fieldName = bound?.Name ?? Pascal(field.Name);
                locations.TryAdd($"{name}.{fieldName}", Place(file, field.Line, field.Column));
                fields.Add(new(fieldName, Map(field.Type, bound?.Type)));
            }

            // The functions of its impl blocks, and the traits that it implements.
            var functions = new List<RustItem>();
            var implements = new List<TypeRef>();
            TypeRef? @base = null;
            foreach (var (inFile, impl) in own)
            {
                var previous = file;
                file = inFile;
                if (impl.Trait == null) functions.AddRange(impl.Members.Where(member => member.Public && member.Kind == "fn"));
                else
                {
                    var contract = Generic(impl.Trait);
                    if (Derived.Contains(contract)) { }
                    else if (contract is "std::error::Error" or "Error") @base = new ErrorRef();
                    else if (contract is "std::ops::Deref" or "std::ops::DerefMut" or "std::ops::Index" or "std::ops::IndexMut" or "IntoFuture" or "From")
                        Unread(inFile, impl, name, $"It implements {impl.Trait}, which RaC does not read back yet: a list or a map that it extends, an indexer, or the work that it awaits.");
                    else if (Map(impl.Trait, null) is DeclaredRef { Component: not Unknown } declared) implements.Add(declared);
                    else Unread(inFile, impl, name, $"It implements {impl.Trait}, which no product of the system declares.");
                }
                foreach (var member in impl.Members.Where(member => member.Kind != "fn" && (impl.Trait != null || member.Public)))
                    Unread(inFile, member, $"{name}.{member.Name}", $"It is an associated {member.What}. RaC reads the functions of a type.");
                file = previous;
            }
            var located = own.SelectMany(each => each.Item.Members.Select(member => (each.File, member))).ToList();
            RustDeclaredFile FileOf(RustItem member) => located.FirstOrDefault(each => ReferenceEquals(each.member, member)).File ?? file;

            var isRecord = design?.Shape == TypeShape.Record || (design == null && fields.Count > 0 && !functions.Any(IsConstructor));
            if (isRecord)
                return new(name, TypeShape.Record)
                {
                    Fields = fields,
                    Base = @base,
                    Implements = Ordered(design, implements),
                    Methods = [.. functions.Select(function => In(FileOf(function), () => Function(name, function, null, false)))]
                };

            var constructors = new List<IReadOnlyList<Parameter>>();
            foreach (var function in functions.Where(IsConstructor))
            {
                var bound = design?.Constructors.FirstOrDefault(parameters => parameters.Count == function.Parameters.Count);
                constructors.Add(In(FileOf(function), () => Function(name, function, bound == null ? null : new ProductType(name, TypeShape.Class) { Methods = [new(Pascal(function.Name), bound, null)] }, false).Parameters));
            }
            var (properties, rest) = Properties(name, design, [.. functions.Where(function => !IsConstructor(function))], FileOf);
            return new(name, TypeShape.Class)
            {
                Fields = fields,
                Base = @base,
                Constructors = constructors,
                Properties = properties,
                Implements = Ordered(design, implements),
                Methods = [.. rest.Select(function => In(FileOf(function), () => Function(name, function, design, false)))]
            };
        }

        /// <summary>The transformer's constructors: new, and with_a_and_b when there are several. Each makes a Self.</summary>
        private static bool IsConstructor(RustItem function) =>
            function.Receiver == null && function.Returns == "Self" && (function.Name == "new" || function.Name.StartsWith("with_", StringComparison.Ordinal));

        /// <summary>
        /// The properties among functions: x(&amp;self) without parameters, with set_x(&amp;mut self, x) when it can be set,
        /// or with_x(self, x) when it is given once. The other functions come second.
        /// </summary>
        private (List<ProductProperty> Properties, List<RustItem> Others) Properties(string name, ProductType? design, List<RustItem> functions, Func<RustItem, RustDeclaredFile>? fileOf = null)
        {
            var rest = new List<RustItem>(functions);
            var properties = new List<ProductProperty>();
            foreach (var getter in functions.Where(function => function is { Receiver: "&self", Parameters.Count: 0, Returns: not null } && !function.Name.StartsWith("to_", StringComparison.Ordinal)
                && !function.Name.StartsWith("set_", StringComparison.Ordinal)))
            {
                rest.Remove(getter);
                var bound = design?.Properties.FirstOrDefault(property => property.Index.Count == 0 && RustTransformer.Snake(property.Name) == getter.Name);
                var propertyName = bound?.Name ?? Pascal(getter.Name);
                var access = PropertyAccess.Read;
                foreach (var (prefix, given) in new[] { ("set_", PropertyAccess.Write), ("with_", PropertyAccess.Init) })
                    if (rest.FirstOrDefault(other => other.Name == prefix + getter.Name && other.Parameters.Count == 1 && other.Receiver != null) is { } other)
                    {
                        rest.Remove(other);
                        access = given;
                    }
                var inFile = fileOf?.Invoke(getter) ?? file;
                locations.TryAdd($"{name}.{propertyName}", Place(inFile, getter.Line, getter.Column));
                properties.Add(new(propertyName, In(inFile, () => Map(getter.Returns!, bound?.Type)), access));
            }
            return (properties, rest);
        }

        /// <summary>A function as a method of the design. A type of the design that holds it gives the names that Rust loses.</summary>
        private ProductMethod Function(string type, RustItem function, ProductType? design, bool isStatic)
        {
            var bound = design?.Methods.FirstOrDefault(method => RustTransformer.Snake(method.Name) == function.Name && (method.IsStatic || isStatic) == (function.Receiver == null || isStatic));
            var methodName = bound?.Name ?? Pascal(function.Name);
            locations.TryAdd($"{type}.{methodName}", Place(file, function.Line, function.Column));
            var outer = parameters;
            parameters = [.. outer, .. function.Generics.Select(GenericName)];
            try
            {
                var inputs = bound?.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In).ToList() ?? [];
                var read = function.Parameters.Select(parameter =>
                {
                    var given = parameter.Name.StartsWith("mut ", StringComparison.Ordinal) ? parameter.Name[4..] : parameter.Name;
                    var input = inputs.FirstOrDefault(each => RustTransformer.Snake(each.Name) == given);
                    var expectedType = input is { HasDefault: true, Type: not OptionalRef } ? new OptionalRef(input.Type) : input?.Type;
                    var type = Map(parameter.Type, expectedType);
                    // The transformer writes Option<T> for a parameter of the design that has a default.
                    var hasDefault = input is { HasDefault: true, Type: not OptionalRef } && type is OptionalRef;
                    return new Parameter(input?.Name ?? Camel(given), hasDefault ? ((OptionalRef)type).Value : type) { HasDefault = hasDefault };
                }).ToList();
                var value = bound?.Returns is AsyncRef async ? async.Value : bound?.Returns;
                TypeRef? returns = function.Returns == null ? null : Map(function.Returns, value);
                if (function.Async) returns = new AsyncRef(returns);
                return new(methodName, read, returns)
                {
                    // The transformer marks the function of an operation of the system with its ID, as a comment of one word.
                    Operation = function.Doc is { } doc && doc.Length > 0 && !doc.Any(char.IsWhiteSpace) && doc.Contains(':') ? doc : null,
                    IsStatic = isStatic || function.Receiver == null,
                    TypeParameters = [.. function.Generics.Select(GenericName)]
                };
            }
            finally
            {
                parameters = outer;
            }
        }

        /// <summary>The types that a type implements, in the order of the design, then in the order of the code.</summary>
        private static List<TypeRef> Ordered(ProductType? design, IEnumerable<TypeRef> found)
        {
            var order = (design?.Implements ?? []).Select(type => type.ToString()).ToList();
            return [.. found.Select((type, index) => (type, index)).OrderBy(each => order.IndexOf(each.type.ToString()) is var at and >= 0 ? at : order.Count + each.index).Select(each => each.type)];
        }

        // ---- Types of members ----

        private TypeRef Map(string text, TypeRef? expectedType)
        {
            RustType parsed;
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

        private TypeRef Map(RustType type, TypeRef? expectedType)
        {
            switch (type)
            {
                case { Kind: "ref" or "refmut" }:
                    var inner = type.Arguments[0];
                    if (inner is { Kind: "path", Name: "str" })
                        return type.Lifetime == "'static" && expectedType is TypeInfoRef ? new TypeInfoRef() : new BasicRef(BasicType.Text);
                    if (inner.Kind == "slice")
                    {
                        var item = Map(inner.Arguments[0], ItemOf(expectedType));
                        return type.Kind == "refmut" ? new ArrayRef(item) : List(item, expectedType);
                    }
                    return Map(inner, expectedType);

                case { Kind: "dyn" or "impl" }:
                    var bounds = type.Arguments.Where(bound => bound.Kind == "path").ToList();
                    if (bounds.Count != 1) return Unknowable(type.Text);
                    var bound = bounds[0];
                    switch (bound.Name)
                    {
                        case "Fn" when bound.Inputs is [var left, var right] && bound.Output is { Kind: "path", Name: "bool" } && left.Text == right.Text && left.Kind == "ref":
                            return new EqualityRef(Map(left.Arguments[0], (expectedType as EqualityRef)?.Item));
                        case "Fn" or "FnMut" or "FnOnce" when bound.Inputs != null:
                            var callback = expectedType as CallbackRef;
                            return new CallbackRef([.. bound.Inputs.Select((input, index) => Map(input, callback?.Parameters.ElementAtOrDefault(index)))],
                                bound.Output == null || bound.Output is { Kind: "tuple", Arguments.Count: 0 } ? null : Map(bound.Output, callback?.Returns));
                        case "AsyncFnMut" or "AsyncFn" or "AsyncFnOnce" when bound.Inputs != null:
                            var awaited = expectedType as CallbackRef;
                            return new CallbackRef([.. bound.Inputs.Select((input, index) => Map(input, awaited?.Parameters.ElementAtOrDefault(index)))],
                                new AsyncRef(bound.Output == null || bound.Output is { Kind: "tuple", Arguments.Count: 0 } ? null : Map(bound.Output, (awaited?.Returns as AsyncRef)?.Value)));
                        case "Future" or "std::future::Future":
                            var output = bound.Bindings.GetValueOrDefault("Output");
                            return new AsyncRef(output == null || output is { Kind: "tuple", Arguments.Count: 0 } ? null : Map(output, (expectedType as AsyncRef)?.Value));
                        case "IntoIterator" when bound.Bindings.TryGetValue("Item", out var item):
                            return new SequenceRef(Map(item, ItemOf(expectedType)));
                        case "std::any::Any" or "Any":
                            return new AnyRef();
                        case "std::error::Error" or "Error":
                            return new ErrorRef();
                    }
                    return Map(bound, expectedType);

                case { Kind: "tuple" }:
                    return type.Arguments.Count < 2 ? Unknowable(type.Text)
                        : new TupleRef([.. type.Arguments.Select((item, index) => Map(item, (expectedType as TupleRef)?.Items.ElementAtOrDefault(index)))]);

                case { Kind: "slice" }:
                    return List(Map(type.Arguments[0], ItemOf(expectedType)), expectedType);

                case { Kind: "path" }:
                    var arguments = type.Arguments;
                    switch (type.Name, arguments.Count)
                    {
                        case ("String" or "std::string::String", 0): return new BasicRef(BasicType.Text);
                        case ("bool", 0): return new BasicRef(BasicType.Bool);
                        case ("i32", 0): return new BasicRef(BasicType.Int32);
                        case ("i64", 0): return new BasicRef(BasicType.Int64);
                        case ("f64", 0): return new BasicRef(BasicType.Float64);
                        case ("Vec" or "std::vec::Vec", 1): return List(Map(arguments[0], ItemOf(expectedType)), expectedType);
                        case ("Option" or "std::option::Option", 1): return new OptionalRef(Map(arguments[0], expectedType is OptionalRef optional ? optional.Value : expectedType));
                        // A Box holds a trait object, or a value that holds one of its own type.
                        case ("Box" or "std::boxed::Box", 1): return Map(arguments[0], expectedType);
                        case ("std::pin::Pin" or "Pin", 1): return Map(arguments[0], expectedType);
                        case ("HashMap" or "std::collections::HashMap", 2):
                            var map = expectedType as MapRef;
                            return new MapRef(Map(arguments[0], map?.Key), Map(arguments[1], map?.Value));
                        case ("std::vec::IntoIter" or "IntoIter", 1): return new IteratorRef(Map(arguments[0], (expectedType as IteratorRef)?.Item));
                        case ("tokio_util::sync::CancellationToken" or "CancellationToken", 0): return new CancellationRef();
                        case ("Self", 0): return new DeclaredRef(product, self, []);
                    }
                    return Declared(type);

                default:
                    return Unknowable(type.Text);
            }
        }

        /// <summary>A type of a product, by its name in the file, or its path from a crate.</summary>
        private TypeRef Declared(RustType type)
        {
            var path = type.Name;
            var segments = path.Split("::");
            if (segments.Length == 1)
            {
                if (parameters.Contains(path) && type.Arguments.Count == 0) return new ParameterRef(path);
                path = imports.GetValueOrDefault(path) ?? $"crate::{path}";
                segments = path.Split("::");
            }
            if (segments.Length != 2) return Unknowable(type.Text);
            var component = segments[0] == "crate" ? product : crates.GetValueOrDefault(segments[0]);
            TypeRef[] arguments = [.. type.Arguments.Select(argument => Map(argument, null))];
            if (component == product)
            {
                var name = wanted.Values.FirstOrDefault(each => Identifier(each.Name) == segments[1])?.Name ?? segments[1];
                return names.Contains(name) ? new DeclaredRef(product, name, arguments) : Unknowable(type.Text);
            }
            return component != null && others[component].FirstOrDefault(each => Identifier(each) == segments[1]) is { } known ? new DeclaredRef(component, known, arguments) : Unknowable(type.Text);
        }

        private static TypeRef List(TypeRef item, TypeRef? expectedType) => expectedType switch
        {
            MutableListRef => new MutableListRef(item),
            SequenceRef => new SequenceRef(item),
            ArrayRef => new ArrayRef(item),
            _ => new ListRef(item)
        };

        private static TypeRef? ItemOf(TypeRef? type) => type switch
        {
            ListRef list => list.Item,
            MutableListRef list => list.Item,
            SequenceRef sequence => sequence.Item,
            ArrayRef array => array.Item,
            _ => null
        };

        // ---- The place being read ----

        /// <summary>Starts reading a type of a file: the names that the file imports, and the type's own parameters.</summary>
        private void Enter(RustDeclaredFile inFile, string type, IReadOnlyList<string> generics)
        {
            file = inFile;
            self = wanted.Values.FirstOrDefault(each => Identifier(each.Name) == type)?.Name ?? type;
            parameters = [.. generics.Select(GenericName)];
            imports = new(StringComparer.Ordinal);
            foreach (var path in inFile.Items!.Where(item => item.Kind == "use").SelectMany(item => item.Paths))
            {
                var (full, alias) = path.Contains(" as ", StringComparison.Ordinal) ? (path[..path.IndexOf(" as ", StringComparison.Ordinal)], path[(path.IndexOf(" as ", StringComparison.Ordinal) + 4)..]) : (path, path.Split("::")[^1]);
                imports[alias] = full;
            }
        }

        /// <summary>Reads a member that another file declares, with the imports of that file.</summary>
        private T In<T>(RustDeclaredFile inFile, Func<T> read)
        {
            if (ReferenceEquals(inFile, file)) return read();
            var (previousFile, previousImports) = (file, imports);
            Enter(inFile, self, []);
            var previousSelf = self;
            try
            {
                return read();
            }
            finally
            {
                (file, imports, self) = (previousFile, previousImports, previousSelf);
            }
        }

        private string Place(RustDeclaredFile inFile, int line, int column) => $"{shown}/{inFile.Path}({line},{column})";

        private void Unread(RustDeclaredFile inFile, RustItem item, string subject, string reason) => Unread(inFile, item.Line, item.Column, subject, reason);

        private void Unread(RustDeclaredFile inFile, int line, int column, string subject, string reason) => unread.Add(new(Place(inFile, line, column), subject, reason));

        private static string? Crate(string component)
        {
            try
            {
                return RustTransformer.Crate(component);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }

    // ---- Rust types ----

    /// <summary>
    /// A type as Rust writes it. Kind is path, ref, refmut, dyn, impl, tuple, slice, array, never or lifetime. The
    /// arguments of a path are those of its last segment, and Fn(A) -> B has Inputs and an Output.
    /// </summary>
    private sealed record RustType(string Kind, string Name, IReadOnlyList<RustType> Arguments, string Text)
    {
        public IReadOnlyList<RustType>? Inputs { get; init; }
        public RustType? Output { get; init; }
        public IReadOnlyDictionary<string, RustType> Bindings { get; init; } = new Dictionary<string, RustType>();
        public string? Lifetime { get; init; }
    }

    /// <summary>Parses the text of a type that the reader wrote, such as &amp;mut dyn FnMut(&amp;str) -> Option&lt;Vec&lt;i32&gt;&gt;.</summary>
    private sealed class TypeParser(string text)
    {
        private int at;

        public RustType Parse()
        {
            var type = Type();
            Space();
            return at == text.Length ? type : throw new FormatException($"{text} has more after a type, at {at}.");
        }

        private RustType Type()
        {
            Space();
            var start = at;
            if (Eat("&"))
            {
                Space();
                var lifetime = Peek('\'') ? Word() : null;
                Space();
                var isMutable = Keyword("mut");
                var inner = Type();
                return new(isMutable ? "refmut" : "ref", "", [inner], Cut(start)) { Lifetime = lifetime };
            }
            if (Eat("("))
            {
                var items = List(')');
                return new("tuple", "", items, Cut(start));
            }
            if (Eat("["))
            {
                var item = Type();
                Space();
                var kind = "slice";
                if (Eat(";"))
                {
                    kind = "array";
                    while (at < text.Length && text[at] != ']') at++;
                }
                Expect("]");
                return new(kind, "", [item], Cut(start));
            }
            if (Eat("!")) return new("never", "!", [], Cut(start));
            if (Peek('\'')) return new("lifetime", Word(), [], Cut(start));
            foreach (var keyword in new[] { "dyn", "impl" })
                if (Keyword(keyword))
                {
                    var bounds = new List<RustType>();
                    do
                    {
                        Space();
                        bounds.Add(Peek('\'') ? new("lifetime", Word(), [], "") : Path());
                        Space();
                    } while (Eat("+"));
                    return new(keyword, "", bounds, Cut(start));
                }
            return Path();
        }

        private RustType Path()
        {
            Space();
            var start = at;
            var segments = new List<string>();
            IReadOnlyList<RustType> arguments = [];
            IReadOnlyList<RustType>? inputs = null;
            RustType? output = null;
            var bindings = new Dictionary<string, RustType>(StringComparer.Ordinal);
            while (true)
            {
                segments.Add(Word());
                arguments = [];
                if (Eat("<"))
                {
                    var list = new List<RustType>();
                    while (!Eat(">"))
                    {
                        Space();
                        var mark = at;
                        if (!Peek('\'') && at < text.Length && IsWord(text[at]))
                        {
                            var name = Word();
                            Space();
                            if (Eat("=") && !Peek('='))
                            {
                                bindings[name] = Type();
                                Space();
                                Eat(",");
                                continue;
                            }
                            at = mark;
                        }
                        var argument = Type();
                        if (argument.Kind != "lifetime") list.Add(argument);
                        Space();
                        if (!Eat(",") && !Peek('>')) throw new FormatException($"{text} has no closing > at {at}.");
                    }
                    arguments = list;
                }
                else if (Peek('('))
                {
                    at++;
                    inputs = List(')');
                    Space();
                    if (Eat("->")) output = Type();
                }
                if (!Eat("::")) break;
            }
            return new("path", string.Join("::", segments), arguments, Cut(start)) { Inputs = inputs, Output = output, Bindings = bindings };
        }

        private List<RustType> List(char close)
        {
            var items = new List<RustType>();
            Space();
            while (!Eat(close.ToString()))
            {
                items.Add(Type());
                Space();
                if (!Eat(",") && !Peek(close)) throw new FormatException($"{text} has no closing {close} at {at}.");
                Space();
            }
            return items;
        }

        private string Word()
        {
            var start = at;
            if (Peek('\'')) at++;
            while (at < text.Length && IsWord(text[at])) at++;
            return at > start ? text[start..at] : throw new FormatException($"{text} has no name at {at}.");
        }

        private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';

        private bool Keyword(string word)
        {
            if (string.CompareOrdinal(text, at, word, 0, word.Length) != 0 || at + word.Length >= text.Length || IsWord(text[at + word.Length])) return false;
            at += word.Length;
            Space();
            return true;
        }

        private bool Peek(char c) => at < text.Length && text[at] == c;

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

    /// <summary>The trait of an impl block without its arguments: From&lt;Closed&gt; gives From.</summary>
    private static string Generic(string text) => text.IndexOf('<') is var cut and >= 0 ? text[..cut] : text;

    /// <summary>The type of an impl block without its arguments or its path: crate::Node&lt;T&gt; gives Node.</summary>
    private static string BaseName(string text) => Generic(text).Split("::")[^1];

    /// <summary>The name of a parameter of a type or a function: T: Clone gives T.</summary>
    private static string GenericName(string text) => text.Split(':')[0].Trim();

    /// <summary>handle_payment_rejection gives HandlePaymentRejection.</summary>
    private static string Pascal(string snake)
    {
        var builder = new StringBuilder();
        foreach (var part in snake.Split('_', StringSplitOptions.RemoveEmptyEntries)) builder.Append(char.ToUpperInvariant(part[0])).Append(part[1..]);
        return builder.ToString();
    }

    /// <summary>payment_retry gives paymentRetry.</summary>
    private static string Camel(string snake) => Pascal(snake) is { Length: > 0 } pascal ? char.ToLowerInvariant(pascal[0]) + pascal[1..] : snake;

    /// <summary>The module of a type of the design, as the transformer names its file.</summary>
    private static string Module(string type) => RustTransformer.Snake(type) is var name && name is "lib" or "main" or "mod" or "crate" or "self" or "super" ? name + "_type" : name;

    private static DeclaredRef Unknowable(string text) => new(Unknown, text, []);

    private static string Identifier(string name) => RustLanguage.Instance.Identifier(name).Text;

    private static string Load(string name)
    {
        using var stream = typeof(RustReader).Assembly.GetManifestResourceStream("RaC.Templates.Rust.Reader." + name)
            ?? throw new InvalidOperationException($"{name} of the Rust reader is not a resource of {typeof(RustReader).Assembly.GetName().Name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
