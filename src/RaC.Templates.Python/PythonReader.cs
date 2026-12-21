using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using RaC.Scaffold.Model;

namespace RaC.Templates.Python;

/// <summary>What declarations.py wrote: the declarations of each file that Python's ast module parsed.</summary>
/// <param name="Reader">The version of the script, which must be <see cref="PythonReader.Version"/>.</param>
public sealed record PythonDeclarations(string Reader, IReadOnlyList<PythonDeclaredFile> Files);

/// <param name="Path">Relative to the workspace, with / between folders.</param>
/// <param name="Error">Where and why ast could not parse it. The file then has no items.</param>
/// <param name="Doc">The docstring of the module.</param>
public sealed record PythonDeclaredFile(string Path, string? Error, string? Doc, IReadOnlyList<PythonItem>? Items);

/// <summary>
/// A statement of a module or of a class that declares something. Kind is class, function, field (a name with an
/// annotation), assign (names given a value), alias (a type statement) or import. Annotations and values are written as
/// ast.unparse writes them.
/// </summary>
public sealed record PythonItem
{
    public string Kind { get; init; } = "function";

    /// <summary>The name; for an import, the module, with a dot for each level of a relative one, such as .payment_adapter.</summary>
    public string Name { get; init; } = "";
    public int Line { get; init; }
    public int Column { get; init; }
    public bool Async { get; init; }
    public IReadOnlyList<string> Decorators { get; init; } = [];

    /// <summary>The type parameters of a class or a function, such as T: Comparable.</summary>
    public IReadOnlyList<string> Generics { get; init; } = [];
    public IReadOnlyList<PythonParameter> Parameters { get; init; } = [];
    public string? Returns { get; init; }
    public string? Doc { get; init; }

    /// <summary>What a class extends, as written.</summary>
    public IReadOnlyList<string> Bases { get; init; } = [];

    /// <summary>The keywords of a class, such as metaclass=ABCMeta.</summary>
    public IReadOnlyList<string> Keywords { get; init; } = [];
    public IReadOnlyList<PythonItem> Members { get; init; } = [];

    /// <summary>The annotation of a field.</summary>
    public string? Type { get; init; }

    /// <summary>The value of a field, an assignment or a type alias.</summary>
    public string? Value { get; init; }

    /// <summary>What an import brings in, such as RequestPayment or RequestPayment as Request.</summary>
    public IReadOnlyList<string> Names { get; init; } = [];
}

/// <param name="Kind">positional, regular, star, keyword or double star.</param>
/// <param name="Default">The default value, as written, or null.</param>
public sealed record PythonParameter(string Name, int Line, int Column, string? Type, string Kind, string? Default);

/// <summary>A public declaration that the reader does not express.</summary>
/// <param name="Location">The file, the line and the column, such as Payments.Python/packages/payments/src/payments/payment_adapter.py(7,1).</param>
/// <param name="Subject">The declaration, as the design names it, such as PaymentAdapter.ProcessPayment.</param>
public sealed record PythonUnread(string Location, string Subject, string Reason);

/// <summary>The public declarations of a product as its Python sources have them, in the terms of the design.</summary>
/// <param name="Locations">Where each declaration is written, by Type or Type.Member, as the design names them.</param>
/// <param name="Errors">The files that ast could not parse. A product with one cannot be compared.</param>
public sealed record PythonObservation(ProductModel Model, IReadOnlyDictionary<string, string> Locations, IReadOnlyList<PythonUnread> Unread, IReadOnlyList<string> Errors);

/// <summary>
/// The reverse of <see cref="PythonTransformer"/>: the public declarations of a product's package, back in the terms of
/// its design. Python's ast module reads them, in declarations.py, which the Python of the workspace runs; nothing of the
/// product is imported. Python says less than the design, so the projection that the design expects binds what it loses:
/// <list type="bullet">
/// <item>A name that the transformer would write for a member of the design is that member: process_payment is
/// ProcessPayment, and order_id is OrderId. Another name is a new member, in the case of the design.</item>
/// <item>int is the integer that the design has at the same place, and Int32 when it has none. A tuple of any length,
/// a list and a Sequence are the list that the design has there.</item>
/// <item>A parameter of type T | None whose default is None is a parameter of type T with a default, unless the design
/// has T | None there.</item>
/// <item>The types that __init__.py gives are public, with the modules of functions that it imports.</item>
/// </list>
/// What the reader does not express is listed as unread, so that nobody takes its absence for agreement.
/// </summary>
public static partial class PythonReader
{
    /// <summary>The version of what the reader reads, and of the script, which writes it in its output.</summary>
    public const string Version = "1.0.0";

    /// <summary>The file name of the script.</summary>
    public const string ScriptName = "declarations.py";

    /// <summary>The component of a type that no product declares.</summary>
    public const string Unknown = "?";

    /// <summary>
    /// The oldest Python whose ast reads what the transformer writes: Python 3.15 has lazy imports, which close the cycles
    /// between modules. An older Python on the computer does not run the script.
    /// </summary>
    public static Version Python { get; } = new(3, 15);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The script: python declarations.py &lt;output.json&gt; &lt;folder&gt;...</summary>
    public static string Script { get; } = Load();

    /// <summary>The file name of the script that rac design patch runs with node: the renames of pyright's language server.</summary>
    public const string PatcherName = "rename.mjs";

    /// <summary>The version of what the patcher reads and writes, which the script writes in its output.</summary>
    public const string PatcherVersion = "1.0.0";

    /// <summary>The files of the patcher's npm package, by their path in it: the script, its package.json and its lock file.</summary>
    public static IReadOnlyList<(string Path, string Text)> Patcher { get; } =
        [("package.json", Load("Patcher.package.json")), ("package-lock.json", Load("Patcher.package-lock.json")), (PatcherName, Load("Patcher." + PatcherName))];

    /// <summary>The version of pyright that the patcher's lock file pins.</summary>
    public static string Renamer { get; } = JsonDocument.Parse(Load("Patcher.package-lock.json")).RootElement.GetProperty("packages").GetProperty("node_modules/pyright").GetProperty("version").GetString()!;

    /// <summary>The folder of a product's module in its workspace, which the script reads: packages/payments/src/payments for Payments.</summary>
    public static string Folder(string product)
    {
        var distribution = PythonTransformer.Distribution(product);
        return $"packages/{distribution}/src/{PythonTransformer.Module(distribution)}";
    }

    /// <summary>Whether what python --version prints names a Python that reads what the transformer writes.</summary>
    public static bool Reads(string printed) =>
        PythonVersion().Match(printed) is { Success: true } match && new Version(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value)) >= Python;

    [GeneratedRegex(@"Python (\d+)\.(\d+)")]
    private static partial Regex PythonVersion();

    /// <exception cref="InvalidDataException">The text is not what the script of this version writes.</exception>
    public static PythonDeclarations Parse(string json)
    {
        PythonDeclarations? declarations;
        try
        {
            declarations = JsonSerializer.Deserialize<PythonDeclarations>(json, Options);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"The declarations are not what {ScriptName} writes: {error.Message}", error);
        }
        if (declarations?.Files == null) throw new InvalidDataException($"The declarations are not what {ScriptName} writes: they have no files.");
        return declarations.Reader == Version ? declarations
            : throw new InvalidDataException($"The declarations were written by version {declarations.Reader} of {ScriptName}, and RaC reads those of version {Version}.");
    }

    /// <param name="product">The name of the product, such as Payments.</param>
    /// <param name="shown">The folder of its workspace, as locations name it, such as Payments.Python.</param>
    /// <param name="expected">The product that the design gives, which binds what Python does not say. Null when the design has none.</param>
    /// <param name="others">The names of the types of the products that this one may use, by product.</param>
    public static PythonObservation Read(string product, string shown, PythonDeclarations declarations, ProductModel? expected, IReadOnlyDictionary<string, IReadOnlySet<string>> others) =>
        new Reading(product, shown, declarations, expected, others).Run();

    private sealed class Reading(string product, string shown, PythonDeclarations declarations, ProductModel? expected, IReadOnlyDictionary<string, IReadOnlySet<string>> others)
    {
        private readonly string root = Folder(product) + "/";
        private readonly Dictionary<string, ProductType> wanted = (expected?.Types ?? []).ToDictionary(type => type.Name, StringComparer.Ordinal);
        private readonly List<PythonUnread> unread = [];
        private readonly SortedDictionary<string, string> locations = new(StringComparer.Ordinal);

        // The module of each product that this one may use, and the types of this product, by their names in the design.
        private readonly Dictionary<string, string> modules = new(StringComparer.Ordinal);
        private readonly HashSet<string> names = new(StringComparer.Ordinal);
        private readonly HashSet<string> protocols = new(StringComparer.Ordinal);

        // The file and the type being read, and what the file imports: a name, and the module and the name that it is.
        private PythonDeclaredFile file = null!;
        private Dictionary<string, (string Module, string Name)> imports = [];
        private Dictionary<string, string> aliases = [];
        private string self = "";

        public PythonObservation Run()
        {
            var errors = declarations.Files.Where(each => each.Error != null).Select(each => $"{shown}/{each.Path}: {each.Error}").ToList();
            foreach (var component in others.Keys)
                if (ModuleOf(component) is { } name) modules.TryAdd(name, component);
            modules[Own] = product;
            var files = declarations.Files.Where(each => each.Error == null && each.Path.StartsWith(root, StringComparison.Ordinal)).ToList();

            // ---- What __init__.py gives ----

            var init = files.FirstOrDefault(each => each.Path == root + "__init__.py");
            var given = new Dictionary<(string Module, string Name), PythonItem>();
            var functionModules = new Dictionary<string, PythonItem>(StringComparer.Ordinal);
            var all = init?.Items?.FirstOrDefault(item => item is { Kind: "assign", Name: "__all__" }) is { Value: { } list } ? Strings(list) : null;
            foreach (var import in (init?.Items ?? []).Where(item => item.Kind == "import"))
            {
                foreach (var written in import.Names)
                {
                    var (name, alias) = Alias(written);
                    if (all != null && !all.Contains(alias)) continue;
                    if (import.Name == ".") functionModules[name] = import;
                    else if (import.Name.StartsWith('.') && !import.Name[1..].Contains('.') && import.Name.Length > 1)
                    {
                        if (name != alias) Unread(init!, import, alias, $"__init__.py gives {name} as {alias}. RaC reads a type by its own name.");
                        else given[(import.Name[1..], name)] = import;
                    }
                }
            }

            // ---- The public items, by module ----

            var items = new List<(PythonDeclaredFile File, PythonItem Item)>();
            foreach (var each in files)
            {
                var relative = each.Path[root.Length..];
                if (relative.Contains('/') || relative == "__init__.py") continue;
                var module = relative[..^3];
                foreach (var item in each.Items ?? [])
                {
                    if (!given.ContainsKey((module, item.Name)) || item.Kind == "import") continue;
                    if (item.Kind is "class" or "alias") items.Add((each, item));
                    else Unread(each, item, item.Name, $"__init__.py gives this {(item.Kind == "function" ? "function" : "variable")}. RaC reads the classes and the type aliases that it gives, and the modules of functions.");
                }
            }

            string TypeName(string python) => wanted.Values.FirstOrDefault(type => Identifier(type.Name) == python)?.Name ?? python;
            foreach (var (_, item) in items) names.Add(TypeName(item.Name));
            foreach (var (inFile, item) in items.Where(each => each.Item.Kind == "class"))
            {
                Enter(inFile, item.Name);
                if (item.Bases.Any(@base => Resolve(@base) is ("typing", "Protocol"))) protocols.Add(TypeName(item.Name));
            }

            // ---- Types ----

            var types = new List<ProductType>();
            var families = new Dictionary<string, List<TypeRef>>(StringComparer.Ordinal);
            foreach (var same in items.GroupBy(each => TypeName(each.Item.Name)).OrderBy(same => same.Key, StringComparer.Ordinal))
            {
                var (declaredIn, item) = same.First();
                Enter(declaredIn, item.Name);
                var name = same.Key;
                if (same.Count() > 1)
                {
                    Unread(declaredIn, item, name, $"{same.Count()} declarations have this name, and RaC does not know which one __init__.py gives.");
                    continue;
                }
                if (item.Generics.Count > 0 || item.Bases.Any(@base => Resolve(@base) is ("typing", "Generic")))
                {
                    Unread(declaredIn, item, name, "It has type parameters. No design of RaC has a generic type yet.");
                    continue;
                }
                locations[name] = Place(declaredIn, item.Line, item.Column);
                var read = item.Kind == "alias" ? Family(item, name, families) : Class(item, name);
                if (read != null) types.Add(read);
            }

            // ---- Modules of functions ----

            foreach (var (module, import) in functionModules.OrderBy(each => each.Key, StringComparer.Ordinal))
            {
                var inFile = files.FirstOrDefault(each => each.Path == $"{root}{module}.py");
                if (inFile == null)
                {
                    Unread(init!, import, module, "__init__.py gives this module, which is not a file of the package. RaC reads the modules that have a file of their own.");
                    continue;
                }
                var design = wanted.Values.FirstOrDefault(type => type.Shape == TypeShape.Module && Identifier(PythonTransformer.Snake(type.Name)) == module);
                var name = design?.Name ?? Pascal(module);
                Enter(inFile, name);
                var functions = (inFile.Items ?? []).Where(item => item.Kind == "function" && !item.Name.StartsWith('_')).ToList();
                locations.TryAdd(name, Place(inFile, functions.FirstOrDefault()?.Line ?? 1, functions.FirstOrDefault()?.Column ?? 1));
                var bound = Bindings(design);
                types.Add(new(name, TypeShape.Module) { Methods = [.. functions.Select(function => Function(name, function, bound, isStatic: true)).OfType<ProductMethod>()] });
            }

            // The members of a family implement it.
            types = [.. types.Select(type => families.TryGetValue(type.Name, out var family)
                ? type with { Implements = Ordered(wanted.GetValueOrDefault(type.Name), [.. type.Implements, .. family]) } : type)];
            return new(new(product, [.. types.OrderBy(type => type.Name, StringComparer.Ordinal)]), locations, unread, errors);
        }

        private string Own => PythonTransformer.Module(PythonTransformer.Distribution(product));

        // ---- Types ----

        /// <summary>type Name = A | B: a family, whose members are types of the product.</summary>
        private ProductType? Family(PythonItem item, string name, Dictionary<string, List<TypeRef>> families)
        {
            PyType parsed;
            try
            {
                parsed = new TypeParser(item.Value ?? "").Parse();
            }
            catch (FormatException)
            {
                Unread(file, item, name, $"It names {item.Value}, which RaC does not read.");
                return null;
            }
            var members = new List<string>();
            foreach (var member in parsed.Kind == "union" ? parsed.Arguments : [parsed])
            {
                if (Map(member, null) is not DeclaredRef { } declared || declared.Component != product || protocols.Contains(declared.Name))
                {
                    Unread(file, item, name, $"It names {member.Text}, which is not a class of the product. RaC reads a type alias that names the classes of a family.");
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

        private ProductType? Class(PythonItem item, string name)
        {
            var design = wanted.GetValueOrDefault(name);
            var shape = TypeShape.Class;
            var isAbstract = false;
            TypeRef? @base = null;
            var implements = new List<TypeRef>();
            foreach (var written in item.Bases)
            {
                switch (Resolve(written))
                {
                    case ("enum", "Enum"):
                        shape = TypeShape.Enum;
                        continue;
                    case ("typing", "Protocol"):
                        shape = TypeShape.Interface;
                        continue;
                    case ("abc", "ABC"):
                        isAbstract = true;
                        continue;
                    case ("builtins", "Exception"):
                        @base = new ErrorRef();
                        continue;
                }
                var read = Map(written, null);
                if (read is DeclaredRef { Component: not Unknown } declared && (declared.Component != product || protocols.Contains(declared.Name))) implements.Add(declared);
                else if (read is DeclaredRef { Component: not Unknown } parent) @base = parent;
                else Unread(file, item, name, $"It extends {written}, which RaC does not read back yet: a list, a map or a value that it awaits, or a type that no product of the system declares.");
            }
            foreach (var keyword in item.Keywords)
                Unread(file, item, name, $"Its class has {keyword}, which the transformer does not write.");

            if (shape == TypeShape.Enum) return Enumeration(item, name, design);

            var decorators = item.Decorators.Select(decorator => (Text: decorator, Resolved: Resolve(Call(decorator)))).ToList();
            var dataclass = decorators.FirstOrDefault(decorator => decorator.Resolved is ("dataclasses", "dataclass"));
            if (dataclass.Text != null && shape == TypeShape.Class && dataclass.Text.Replace(" ", "", StringComparison.Ordinal).Contains("frozen=True", StringComparison.Ordinal))
                shape = TypeShape.Record;
            foreach (var other in decorators.Where(decorator => decorator.Resolved is not ("dataclasses", "dataclass")))
                Unread(file, item, name, $"It is decorated with @{other.Text}, which RaC does not read.");

            var fields = new List<Parameter>();
            foreach (var field in item.Members.Where(member => member.Kind == "field" && !member.Name.StartsWith('_')))
            {
                if (dataclass.Text == null || shape == TypeShape.Interface)
                {
                    Unread(file, field, $"{name}.{Pascal(field.Name)}", "It is an attribute of a class that is not a dataclass. The transformer writes the fields of a design in a dataclass.");
                    continue;
                }
                var bound = design?.Fields.FirstOrDefault(each => PythonTransformer.Snake(each.Name) == field.Name);
                var fieldName = bound?.Name ?? Pascal(field.Name);
                locations.TryAdd($"{name}.{fieldName}", Place(file, field.Line, field.Column));
                fields.Add(new(fieldName, Map(field.Type ?? "", bound?.Type, held: shape == TypeShape.Record)));
            }
            foreach (var assign in item.Members.Where(member => member.Kind == "assign" && !member.Name.StartsWith('_')))
                Unread(file, assign, $"{name}.{Pascal(assign.Name)}", "It is an attribute of the class without a type. RaC reads the fields that a dataclass annotates.");

            var functions = item.Members.Where(member => member.Kind == "function").ToList();
            var bindings = Bindings(design);

            // Constructors: __init__, then the class methods create and with_a_and_b, which make a Self.
            var constructors = new List<IReadOnlyList<Parameter>>();
            if (shape != TypeShape.Interface)
            {
                var made = functions.Where(function => function.Name == "__init__" || IsConstructor(function)).ToList();
                var designed = design?.Constructors ?? [];
                foreach (var function in made)
                {
                    functions.Remove(function);
                    var given = function.Parameters.Skip(1).ToList();
                    var bound = designed.FirstOrDefault(parameters => parameters.Count(parameter => parameter.Direction == ParameterDirection.In) == given.Count);
                    var method = Function(name, function with { Name = "__init__" }, bound == null ? [] : new() { ["__init__"] = new(name, bound, null) }, isStatic: false, isConstructor: true);
                    if (method != null) constructors.Add(method.Parameters);
                }
                // A class without fields and without __init__ is made without arguments. One with fields is made by the
                // dataclass, which is not a constructor of the design.
                if (!made.Any(function => function.Name == "__init__") && fields.Count == 0 && shape == TypeShape.Class && design?.Constructors.Count != 0) constructors.Insert(0, []);
            }

            var (properties, rest) = Properties(name, design, functions);
            var methods = new List<ProductMethod>();
            foreach (var function in rest)
            {
                if (function.Name.StartsWith("__", StringComparison.Ordinal) && function.Name.EndsWith("__", StringComparison.Ordinal))
                {
                    Unread(file, function, $"{name}.{function.Name}", $"It is the special method {function.Name}, which RaC does not read back yet: an indexer, a list or a map that the type is, or the work that it awaits.");
                    continue;
                }
                if (function.Name.StartsWith('_') && !bindings.ContainsKey(function.Name)) continue;
                if (Function(name, function, bindings, isStatic: false) is { } method) methods.Add(method);
            }
            return new(name, shape)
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

        /// <summary>A class that extends Enum: its cases, which auto() numbers.</summary>
        private ProductType Enumeration(PythonItem item, string name, ProductType? design)
        {
            var cases = new List<string>();
            foreach (var member in item.Members)
            {
                if (member.Kind != "assign")
                {
                    Unread(file, member, $"{name}.{member.Name}", "An enumeration of the design has cases only.");
                    continue;
                }
                var value = design?.Cases.FirstOrDefault(@case => Identifier(PythonTransformer.Snake(@case).ToUpperInvariant()) == member.Name) ?? Pascal(member.Name.ToLowerInvariant());
                locations.TryAdd($"{name}.{value}", Place(file, member.Line, member.Column));
                cases.Add(value);
                if (member.Value is not ("auto()" or "enum.auto()"))
                    Unread(file, member, $"{name}.{value}", $"It has the value {member.Value}. The values of cases are not part of the design: only their names are read.");
            }
            return new(name, TypeShape.Enum) { Cases = cases };
        }

        /// <summary>The transformer's other constructors: class methods named create or with_a_and_b, which return Self.</summary>
        private bool IsConstructor(PythonItem function) =>
            function.Decorators.Any(decorator => decorator == "classmethod") && function.Returns is { } returns && Resolve(returns) is ("typing", "Self")
            && (function.Name == "create" || function.Name.StartsWith("with_", StringComparison.Ordinal));

        /// <summary>
        /// The properties among functions: x with @property, with its @x.setter when it can be set, or with with_x(self, x)
        /// that returns Self when it is given once. The other functions come second.
        /// </summary>
        private (List<ProductProperty> Properties, List<PythonItem> Others) Properties(string name, ProductType? design, List<PythonItem> functions)
        {
            var rest = new List<PythonItem>(functions);
            var properties = new List<ProductProperty>();
            foreach (var getter in functions.Where(function => function.Decorators.Contains("property")))
            {
                rest.Remove(getter);
                var bound = design?.Properties.FirstOrDefault(property => property.Index.Count == 0 && Private(PythonTransformer.Snake(property.Name), property.Visibility) == getter.Name);
                if (bound == null && getter.Name.StartsWith('_')) continue;
                var propertyName = bound?.Name ?? Pascal(getter.Name);
                var access = PropertyAccess.Read;
                if (rest.FirstOrDefault(other => other.Decorators.Contains($"{getter.Name}.setter")) is { } setter)
                {
                    rest.Remove(setter);
                    access = PropertyAccess.Write;
                }
                else if (rest.FirstOrDefault(other => other.Name == $"with_{getter.Name}" && other.Parameters.Count == 2 && other.Returns is { } returns && Resolve(returns) is ("typing", "Self")) is { } with)
                {
                    rest.Remove(with);
                    access = PropertyAccess.Init;
                }
                locations.TryAdd($"{name}.{propertyName}", Place(file, getter.Line, getter.Column));
                var type = getter.Returns == null ? Unknowable("(no type)") : Map(getter.Returns, bound?.Type);
                properties.Add(new(propertyName, type, access)
                {
                    Visibility = getter.Name.StartsWith('_') ? Visibility.Protected : Visibility.Public,
                    Inheritance = InheritanceOf(getter.Decorators)
                });
            }
            return (properties, rest);
        }

        /// <summary>
        /// The methods of the design by the names that the transformer gives them: the first of a name keeps it, and the
        /// others add the names of their parameters, as Python has no overloading.
        /// </summary>
        private static Dictionary<string, ProductMethod> Bindings(ProductType? design)
        {
            var bound = new Dictionary<string, ProductMethod>(StringComparer.Ordinal);
            foreach (var method in design?.Methods ?? [])
            {
                var snake = Private(PythonTransformer.Snake(method.Name), method.Visibility);
                var name = !bound.ContainsKey(snake) ? snake
                    : $"{snake}_with_{string.Join("_and_", method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In).Select(parameter => PythonTransformer.Snake(parameter.Name)))}";
                bound.TryAdd(name, method);
            }
            return bound;
        }

        /// <summary>A function as a method of the design, whose bindings give the names that Python loses. Null when it cannot be read.</summary>
        private ProductMethod? Function(string type, PythonItem function, Dictionary<string, ProductMethod> bindings, bool isStatic, bool isConstructor = false)
        {
            var bound = bindings.GetValueOrDefault(function.Name);
            var methodName = bound?.Name ?? Pascal(function.Name.TrimStart('_'));
            var subject = isConstructor ? type : $"{type}.{methodName}";
            if (function.Generics.Count > 0)
            {
                Unread(file, function, subject, "It has type parameters, which RaC does not read back yet.");
                return null;
            }
            var decorators = function.Decorators.Where(decorator => decorator is not ("staticmethod" or "classmethod" or "abstractmethod" or "abc.abstractmethod"
                or "override" or "typing.override" or "final" or "typing.final")).ToList();
            foreach (var decorator in decorators) Unread(file, function, subject, $"It is decorated with @{decorator}, which RaC does not read.");
            var isStaticMethod = isStatic || function.Decorators.Contains("staticmethod");
            var receiver = isStaticMethod ? 0 : 1;
            if (!isStaticMethod && !isConstructor && function.Decorators.Contains("classmethod"))
            {
                Unread(file, function, subject, "It is a class method. The transformer writes the constructors of a design so, and RaC reads those named create and with_.");
                return null;
            }
            if (!isConstructor) locations.TryAdd(subject, Place(file, function.Line, function.Column));

            var inputs = bound?.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In).ToList() ?? [];
            var parameters = new List<Parameter>();
            foreach (var parameter in function.Parameters.Skip(receiver))
            {
                if (parameter.Kind is "star" or "double star")
                {
                    Unread(file, function, subject, $"It takes {(parameter.Kind == "star" ? "*" : "**")}{parameter.Name}, which the transformer does not write.");
                    return null;
                }
                var input = inputs.FirstOrDefault(each => PythonTransformer.Snake(each.Name) == parameter.Name);
                // The transformer writes T | None = None for a parameter of the design that has a default.
                var expectedType = input is { HasDefault: true, Type: not OptionalRef } ? new OptionalRef(input.Type) : input?.Type;
                var read = parameter.Type == null ? Unknowable("(no type)") : Map(parameter.Type, expectedType);
                var hasDefault = parameter.Default != null;
                if (parameter.Default == "None" && read is OptionalRef optional && input is not { HasDefault: true, Type: OptionalRef }) read = optional.Value;
                parameters.Add(new(input?.Name ?? Camel(parameter.Name), read) { HasDefault = hasDefault });
            }
            var value = bound?.Returns is AsyncRef async && function.Async ? async.Value : bound?.Returns;
            TypeRef? returns = function.Returns is null or "None" ? null : Map(function.Returns, value);
            if (function.Async) returns = new AsyncRef(returns);
            return new(methodName, parameters, returns)
            {
                // The transformer marks the function of an operation of the system with its ID, as a docstring of one word.
                Operation = function.Doc is { Length: > 0 } doc && !doc.Any(char.IsWhiteSpace) && doc.Contains(':') ? doc : null,
                IsStatic = isStaticMethod && !isConstructor,
                Visibility = function.Name.StartsWith('_') && !isConstructor ? Visibility.Protected : Visibility.Public,
                Inheritance = InheritanceOf(function.Decorators)
            };
        }

        private static Inheritance InheritanceOf(IReadOnlyList<string> decorators) =>
            decorators.Any(decorator => decorator is "abstractmethod" or "abc.abstractmethod") ? Inheritance.Abstract
            : decorators.Any(decorator => decorator is "final" or "typing.final") ? Inheritance.Sealed
            : decorators.Any(decorator => decorator is "override" or "typing.override") ? Inheritance.Override
            : Inheritance.None;

        /// <summary>The types that a type implements, in the order of the design, then in the order of the code.</summary>
        private static List<TypeRef> Ordered(ProductType? design, IEnumerable<TypeRef> found)
        {
            var order = (design?.Implements ?? []).Select(type => type.ToString()).ToList();
            return [.. found.Select((type, index) => (type, index)).OrderBy(each => order.IndexOf(each.type.ToString()) is var at and >= 0 ? at : order.Count + each.index).Select(each => each.type)];
        }

        // ---- Types of members ----

        private TypeRef Map(string text, TypeRef? expectedType, bool held = false)
        {
            PyType parsed;
            try
            {
                parsed = new TypeParser(text).Parse();
            }
            catch (FormatException)
            {
                return Unknowable(text);
            }
            return Map(parsed, expectedType, held);
        }

        private TypeRef Map(PyType type, TypeRef? expectedType, bool held = false)
        {
            switch (type.Kind)
            {
                case "union":
                    var present = type.Arguments.Where(each => each.Kind != "none").ToList();
                    if (present.Count == 1 && present.Count < type.Arguments.Count)
                        return new OptionalRef(Map(present[0], TypeRef.ValueOf(expectedType), held));
                    return Unknowable(type.Text);
                case "name":
                    break;
                default:
                    return Unknowable(type.Text);
            }
            var arguments = type.Arguments;
            TypeRef Item(int index, TypeRef? expectedItem) => Map(arguments[index], expectedItem, held);
            switch (Resolve(type.Name), arguments.Count)
            {
                case (("builtins", "bool"), 0): return new BasicRef(BasicType.Bool);
                case (("builtins", "int"), 0): return new BasicRef(expectedType is BasicRef { Type: BasicType.Int64 } ? BasicType.Int64 : BasicType.Int32);
                case (("builtins", "float"), 0): return new BasicRef(BasicType.Float64);
                case (("builtins", "str"), 0): return new BasicRef(BasicType.Text);
                case (("builtins", "object"), 0): return new AnyRef();
                case (("typing", "Any"), 0): return new AnyRef();
                case (("builtins", "Exception"), 0): return new ErrorRef();
                case (("builtins", "type"), 1) when arguments[0] is { Kind: "name", Name: "object" }: return new TypeInfoRef();
                case (("builtins", "list"), 1): return expectedType is ArrayRef ? new ArrayRef(Item(0, TypeRef.ItemOf(expectedType))) : new MutableListRef(Item(0, TypeRef.ItemOf(expectedType)));
                case (("collections.abc", "Sequence"), 1): return List(Item(0, TypeRef.ItemOf(expectedType)), expectedType);
                case (("collections.abc", "Iterable"), 1): return expectedType is ListRef ? new ListRef(Item(0, TypeRef.ItemOf(expectedType))) : new SequenceRef(Item(0, TypeRef.ItemOf(expectedType)));
                case (("collections.abc", "Iterator"), 1): return new IteratorRef(Item(0, (expectedType as IteratorRef)?.Item));
                case (("builtins", "tuple"), 2) when arguments[1].Kind == "ellipsis": return List(Item(0, TypeRef.ItemOf(expectedType)), expectedType);
                case (("builtins", "tuple"), > 1): return new TupleRef([.. arguments.Select((item, index) => Map(item, (expectedType as TupleRef)?.Items.ElementAtOrDefault(index), held))]);
                case (("builtins", "dict"), 2):
                    var map = expectedType as MapRef;
                    return new MapRef(Item(0, map?.Key), Item(1, map?.Value));
                case (("collections.abc", "Awaitable"), 1): return new AsyncRef(arguments[0].Kind == "none" ? null : Item(0, (expectedType as AsyncRef)?.Value));
                case (("asyncio", "Event"), 0): return new CancellationRef();
                case (("typing", "Self"), 0): return new DeclaredRef(product, self, []);
                case (("collections.abc", "Callable"), 2) when arguments[0].Kind == "list":
                    var inputs = arguments[0].Arguments;
                    if (inputs is [var left, var right] && left.Text == right.Text && arguments[1] is { Kind: "name", Name: "bool" } && expectedType is EqualityRef equality)
                        return new EqualityRef(Map(left, equality.Item, held));
                    var callback = expectedType as CallbackRef;
                    return new CallbackRef([.. inputs.Select((input, index) => Map(input, callback?.Parameters.ElementAtOrDefault(index), held))],
                        arguments[1].Kind == "none" ? null : Item(1, callback?.Returns));
            }
            return Declared(type);
        }

        /// <summary>A type of a product: a class of the file or of the package, or one that the file imports from a product.</summary>
        private TypeRef Declared(PyType type)
        {
            var (module, simple) = Resolve(type.Name);
            TypeRef[] arguments = [.. type.Arguments.Select(argument => Map(argument, null))];
            if (module.Length == 0 || module.StartsWith('.') || module == Own || module.StartsWith(Own + ".", StringComparison.Ordinal))
            {
                var name = wanted.Values.FirstOrDefault(each => Identifier(each.Name) == simple)?.Name ?? simple;
                return names.Contains(name) ? new DeclaredRef(product, name, arguments) : Unknowable(type.Text);
            }
            return modules.TryGetValue(module.Split('.')[0], out var component) && component != product && others[component].FirstOrDefault(each => Identifier(each) == simple) is { } known
                ? new DeclaredRef(component, known, arguments) : Unknowable(type.Text);
        }

        /// <summary>
        /// The module and the name that a name of the file is: one that it imports, a builtin, or a name of the file itself,
        /// whose module is empty. A dotted name is a module and a name in it.
        /// </summary>
        private (string Module, string Name) Resolve(string written)
        {
            var text = written.Trim();
            if (text.Length > 1 && text[0] is '\'' or '"' && text[^1] == text[0]) text = text[1..^1];
            var cut = text.IndexOf('[');
            if (cut >= 0) text = text[..cut];
            var dot = text.LastIndexOf('.');
            if (dot > 0)
            {
                var head = text[..dot];
                // typing names some of collections.abc too.
                if (head == "typing" && text[(dot + 1)..] is "Sequence" or "Iterable" or "Iterator" or "Callable" or "Awaitable") return ("collections.abc", text[(dot + 1)..]);
                head = aliases.GetValueOrDefault(head) ?? (imports.TryGetValue(head, out var module) ? Join(module.Module, module.Name) : head);
                return (head, text[(dot + 1)..]);
            }
            if (imports.TryGetValue(text, out var imported))
                return imported.Module == "typing" && imported.Name is "Sequence" or "Iterable" or "Iterator" or "Callable" or "Awaitable" ? ("collections.abc", imported.Name) : imported;
            if (Builtins.Contains(text)) return ("builtins", text);
            return ("", text);
        }

        private static string Join(string module, string name) => module.EndsWith('.') ? module + name : $"{module}.{name}";

        private static readonly HashSet<string> Builtins = ["bool", "int", "float", "str", "object", "type", "list", "tuple", "dict", "Exception"];

        private static string Call(string decorator) => decorator.IndexOf('(') is var cut and >= 0 ? decorator[..cut] : decorator;

        private static TypeRef List(TypeRef item, TypeRef? expectedType) => expectedType switch
        {
            MutableListRef => new MutableListRef(item),
            SequenceRef => new SequenceRef(item),
            ArrayRef => new ArrayRef(item),
            _ => new ListRef(item)
        };


        // ---- The place being read ----

        /// <summary>Starts reading a type of a file: the names that the file imports.</summary>
        private void Enter(PythonDeclaredFile inFile, string type)
        {
            file = inFile;
            self = wanted.Values.FirstOrDefault(each => Identifier(each.Name) == type)?.Name ?? type;
            imports = new(StringComparer.Ordinal);
            aliases = new(StringComparer.Ordinal);
            foreach (var import in (inFile.Items ?? []).Where(item => item.Kind == "import"))
            {
                foreach (var written in import.Names)
                {
                    var (name, alias) = Alias(written);
                    // import a.b names a.b by its dots, which Resolve reads; import a.b as c names it c.
                    if (import.Name.Length == 0)
                    {
                        if (name != alias) aliases[alias] = name;
                    }
                    else imports[alias] = (import.Name, name);
                }
            }
        }

        private string Place(PythonDeclaredFile inFile, int line, int column) => $"{shown}/{inFile.Path}({line},{column})";

        private void Unread(PythonDeclaredFile inFile, PythonItem item, string subject, string reason) => unread.Add(new(Place(inFile, item.Line, item.Column), subject, reason));

        private static string? ModuleOf(string component)
        {
            try
            {
                return PythonTransformer.Module(PythonTransformer.Distribution(component));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }

    // ---- Python types ----

    /// <summary>
    /// An annotation as ast.unparse writes it. Kind is name (a dotted name, with its subscript as arguments), union, list
    /// (the parameters of a Callable), none or ellipsis.
    /// </summary>
    private sealed record PyType(string Kind, string Name, IReadOnlyList<PyType> Arguments, string Text);

    /// <summary>Parses an annotation, such as Callable[[str], Awaitable[None]] | None.</summary>
    private sealed class TypeParser(string text)
    {
        private int at;

        public PyType Parse()
        {
            var type = Union();
            Space();
            return at == text.Length ? type : throw new FormatException($"{text} has more after a type, at {at}.");
        }

        private PyType Union()
        {
            Space();
            var start = at;
            var members = new List<PyType> { Primary() };
            while (Eat("|")) members.Add(Primary());
            return members.Count == 1 ? members[0] : new("union", "", members, text[start..at].Trim());
        }

        private PyType Primary()
        {
            Space();
            var start = at;
            if (Eat("["))
            {
                var items = new List<PyType>();
                while (!Eat("]"))
                {
                    items.Add(Union());
                    if (!Eat(",") && !Peek(']')) throw new FormatException($"{text} has no closing ] at {at}.");
                }
                return new("list", "", items, text[start..at]);
            }
            if (Eat("...")) return new("ellipsis", "...", [], "...");
            if (Peek('\'') || Peek('"'))
            {
                // A name in quotes, which the module declares later.
                var quote = text[at++];
                var end = text.IndexOf(quote, at);
                if (end < 0) throw new FormatException($"{text} has no closing quote.");
                var inner = new TypeParser(text[at..end]).Parse();
                at = end + 1;
                return inner;
            }
            var name = Word();
            while (Eat(".")) name += "." + Word();
            if (name == "None") return new("none", "None", [], "None");
            var arguments = new List<PyType>();
            if (Eat("["))
            {
                while (!Eat("]"))
                {
                    arguments.Add(Union());
                    if (!Eat(",") && !Peek(']')) throw new FormatException($"{text} has no closing ] at {at}.");
                }
            }
            return new("name", name, arguments, text[start..at].Trim());
        }

        private string Word()
        {
            Space();
            var start = at;
            while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] == '_')) at++;
            return at > start ? text[start..at] : throw new FormatException($"{text} has no name at {at}.");
        }

        private bool Peek(char c)
        {
            Space();
            return at < text.Length && text[at] == c;
        }

        private bool Eat(string token)
        {
            Space();
            if (string.CompareOrdinal(text, at, token, 0, token.Length) != 0) return false;
            at += token.Length;
            return true;
        }

        private void Space()
        {
            while (at < text.Length && text[at] == ' ') at++;
        }
    }

    // ---- Names ----

    /// <summary>The names of a list of strings, as ast.unparse writes it: ['A', 'B'].</summary>
    private static HashSet<string> Strings(string list) => [.. StringLiteral().Matches(list).Select(match => match.Groups[2].Value)];

    [GeneratedRegex("""(['"])(.*?)\1""")]
    private static partial Regex StringLiteral();

    /// <summary>What an import names, and the name that the file uses: A as B gives (A, B).</summary>
    private static (string Name, string Alias) Alias(string written) =>
        written.IndexOf(" as ", StringComparison.Ordinal) is var cut and >= 0 ? (written[..cut], written[(cut + 4)..]) : (written, written);

    /// <summary>A protected member begins with _, as the transformer writes it.</summary>
    private static string Private(string name, Visibility visibility) => visibility == Visibility.Protected ? "_" + name : name;

    /// <summary>process_payment gives ProcessPayment.</summary>
    private static string Pascal(string snake)
    {
        var builder = new StringBuilder();
        foreach (var part in snake.Split('_', StringSplitOptions.RemoveEmptyEntries)) builder.Append(char.ToUpperInvariant(part[0])).Append(part[1..]);
        return builder.ToString();
    }

    /// <summary>order_id gives orderId.</summary>
    private static string Camel(string snake) => Pascal(snake) is { Length: > 0 } pascal ? char.ToLowerInvariant(pascal[0]) + pascal[1..] : snake;

    private static DeclaredRef Unknowable(string text) => new(Unknown, text, []);

    private static string Identifier(string name) => PythonLanguage.Instance.Identifier(name).Text;

    private static string Load(string name = ScriptName)
    {
        using var stream = typeof(PythonReader).Assembly.GetManifestResourceStream("RaC.Templates.Python." + name)
            ?? throw new InvalidOperationException($"{name} is not a resource of {typeof(PythonReader).Assembly.GetName().Name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
