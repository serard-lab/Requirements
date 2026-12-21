using System.Text.Json;
using RaC.Scaffold.Model;

namespace RaC.Templates.PowerShell;

/// <summary>What declarations.ps1 wrote: the declarations of each script that PowerShell's parser read.</summary>
/// <param name="Reader">The version of the script, which must be <see cref="PowerShellReader.Version"/>.</param>
public sealed record PowerShellDeclarations(string Reader, IReadOnlyList<PowerShellDeclaredFile> Files);

/// <param name="Path">Relative to the workspace, with / between folders.</param>
/// <param name="Error">Where and why PowerShell could not parse it. The file then has no types.</param>
/// <param name="Namespaces">What its using namespace statements name.</param>
public sealed record PowerShellDeclaredFile(string Path, string? Error, IReadOnlyList<string>? Namespaces, IReadOnlyList<PowerShellDeclaredType>? Types, IReadOnlyList<PowerShellNamed>? Functions);

/// <param name="Kind">class or enum.</param>
/// <param name="Bases">The base class and the interfaces, as written.</param>
public sealed record PowerShellDeclaredType(string Kind, string Name, int Line, int Column, IReadOnlyList<string> Bases, IReadOnlyList<PowerShellDeclaredMember> Members);

/// <param name="Kind">property, constructor or method. The cases of an enum are properties.</param>
/// <param name="Type">The type of a property, or the return type of a method, as written; null when none is.</param>
/// <param name="Value">The value of a property or a case, as written.</param>
public sealed record PowerShellDeclaredMember(string Name, int Line, int Column, string Kind, string? Type, bool Hidden, bool Static, string? Value)
{
    public IReadOnlyList<PowerShellDeclaredParameter> Parameters { get; init; } = [];
}

public sealed record PowerShellDeclaredParameter(string Name, int Line, int Column, string? Type, bool Default);

public sealed record PowerShellNamed(string Name, int Line, int Column);

/// <summary>A public declaration that the reader does not express.</summary>
/// <param name="Location">The file, the line and the column, such as Payments.PowerShell/modules/Payments/Payments.psm1(4,1).</param>
public sealed record PowerShellUnread(string Location, string Subject, string Reason);

/// <summary>The public declarations of a module, its C# types included, in the terms of the design.</summary>
/// <param name="Errors">The scripts that PowerShell could not parse. A module with one cannot be compared.</param>
public sealed record PowerShellObservation(ProductModel Model, IReadOnlyDictionary<string, string> Locations, IReadOnlyList<PowerShellUnread> Unread, IReadOnlyList<string> Errors);

/// <summary>
/// The reverse of <see cref="PowerShellTransformer"/>: the public declarations of a module, back in the terms of its design.
/// PowerShell's parser reads the classes and the enumerations of its scripts, in declarations.ps1, which the toolchain of the
/// workspace runs; the module is never imported. The C# types of Types/ are read by RaC's C# reader, and given to
/// <see cref="Read"/> as they were read. PowerShell says less than the design, so the projection that the design expects
/// binds what it loses:
/// <list type="bullet">
/// <item>PowerShell ignores case. A name that the transformer writes for a member of the design is that member.</item>
/// <item>A parameter named like an automatic variable takes Value after its name: $inputValue is input.</item>
/// <item>A value of a class that can be absent is written as the class itself: it is optional when the design says so.</item>
/// <item>A class without a constructor has the one that PowerShell gives it, which takes nothing.</item>
/// </list>
/// A hidden member is not part of the module. What the reader does not express is listed as unread.
/// </summary>
public static class PowerShellReader
{
    /// <summary>The version of what the reader reads, and of the script, which writes it in its output.</summary>
    public const string Version = "1.0.0";

    /// <summary>The file name of the script.</summary>
    public const string ScriptName = "declarations.ps1";

    /// <summary>The component of a type that no product declares.</summary>
    public const string Unknown = "?";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The script: pwsh -File declarations.ps1 &lt;output.json&gt; &lt;folder&gt;...</summary>
    public static string Script { get; } = Load();

    /// <summary>The folder of a product's module in its workspace, which the script reads: modules/Payments for Payments.</summary>
    public static string Folder(string product) => $"modules/{PowerShellTransformer.Module(product)}";

    /// <summary>The folder of the module's C# types: modules/Payments/Types.</summary>
    public static string TypesFolder(string product) => $"{Folder(product)}/Types";

    /// <summary>
    /// Whether a C# file of Types/ is part of the design: RaC's .g.cs files are not, such as the global usings or the JSON
    /// codec of a shared package.
    /// </summary>
    public static bool IsDesigned(string path) => !path.EndsWith(".g.cs", StringComparison.Ordinal);

    /// <exception cref="InvalidDataException">The text is not what the script of this version writes.</exception>
    public static PowerShellDeclarations Parse(string json)
    {
        PowerShellDeclarations? declarations;
        try
        {
            declarations = JsonSerializer.Deserialize<PowerShellDeclarations>(json, Options);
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
    /// <param name="shown">The folder of its workspace, as locations name it, such as Payments.PowerShell.</param>
    /// <param name="csharp">What the C# reader read of Types/: its model, its locations and what it did not read.</param>
    /// <param name="expected">The product that the design gives, which binds what PowerShell does not say. Null when the design has none.</param>
    /// <param name="others">The names of the types of the products that this one may use, by product.</param>
    public static PowerShellObservation Read(string product, string shown, PowerShellDeclarations declarations,
        (ProductModel Model, IReadOnlyDictionary<string, string> Locations, IReadOnlyList<PowerShellUnread> Unread) csharp, ProductModel? expected,
        IReadOnlyDictionary<string, IReadOnlySet<string>> others)
    {
        var errors = declarations.Files.Where(file => file.Error != null).Select(file => $"{shown}/{file.Path}: {file.Error}").ToList();
        var unread = new List<PowerShellUnread>(csharp.Unread);
        var locations = new SortedDictionary<string, string>(csharp.Locations.ToDictionary(), StringComparer.Ordinal);
        var wanted = (expected?.Types ?? []).ToDictionary(type => type.Name, StringComparer.Ordinal);
        string Place(PowerShellDeclaredFile file, int line, int column) => $"{shown}/{file.Path}({line},{column})";
        bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        var declared = new List<(PowerShellDeclaredFile File, PowerShellDeclaredType Type)>();
        foreach (var file in declarations.Files.Where(file => file.Error == null))
        {
            foreach (var type in file.Types ?? []) declared.Add((file, type));
            foreach (var function in file.Functions ?? [])
                unread.Add(new(Place(file, function.Line, function.Column), function.Name, "It is a function of the module. The transformer writes the types of a design as classes, and RaC reads those."));
        }

        string TypeName(string written) => wanted.Values.FirstOrDefault(type => Same(Identifier(type.Name), written))?.Name ?? written;
        var csharpNames = csharp.Model.Types.Select(type => type.Name).ToHashSet(StringComparer.Ordinal);
        var names = declared.Select(each => TypeName(each.Type.Name)).Concat(csharpNames).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var components = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var component in others.Keys) components.TryAdd(SafeNamespace(component) ?? component, component);
        components[PowerShellTransformer.Namespace(product)] = product;

        // ---- Types of members ----

        TypeRef? Type(string? text, TypeRef? expectedType, bool isReturn = false)
        {
            if (text == null) return isReturn ? null : Unknowable("(no type)");
            ParsedType parsed;
            try
            {
                parsed = new TypeParser(text).Parse();
            }
            catch (FormatException)
            {
                return Unknowable(text);
            }
            if (isReturn && parsed is { Name: "void", Arguments.Count: 0, Ranks: 0 }) return null;
            var read = Map(parsed, expectedType);
            // A class that can be absent is written as the class.
            return expectedType is OptionalRef optional && read is not OptionalRef && read.ToString() == optional.Value.ToString() ? optional : read;
        }

        TypeRef Map(ParsedType type, TypeRef? expectedType)
        {
            if (type.Ranks > 0) return new ArrayRef(Map(type with { Ranks = type.Ranks - 1 }, (expectedType as ArrayRef)?.Item));
            var arguments = type.Arguments;
            var name = Short(type.Name);
            switch (name.ToLowerInvariant(), arguments.Count)
            {
                case ("bool" or "boolean", 0): return new BasicRef(BasicType.Bool);
                case ("int" or "int32", 0): return new BasicRef(BasicType.Int32);
                case ("long" or "int64", 0): return new BasicRef(BasicType.Int64);
                case ("double", 0): return new BasicRef(BasicType.Float64);
                case ("string", 0): return new BasicRef(BasicType.Text);
                case ("object", 0): return new AnyRef();
                case ("type", 0): return new TypeInfoRef();
                case ("exception", 0): return new ErrorRef();
                case ("ireadonlylist", 1): return new ListRef(Map(arguments[0], ItemOf(expectedType)));
                case ("list", 1): return new MutableListRef(Map(arguments[0], ItemOf(expectedType)));
                case ("ienumerable", 1): return new SequenceRef(Map(arguments[0], ItemOf(expectedType)));
                case ("ienumerator", 1): return new IteratorRef(Map(arguments[0], (expectedType as IteratorRef)?.Item));
                case ("dictionary", 2):
                    var map = expectedType as MapRef;
                    return new MapRef(Map(arguments[0], map?.Key), Map(arguments[1], map?.Value));
                case ("iequalitycomparer", 1): return new EqualityRef(Map(arguments[0], (expectedType as EqualityRef)?.Item));
                case ("valuetuple", > 1): return new TupleRef([.. arguments.Select((item, index) => Map(item, (expectedType as TupleRef)?.Items.ElementAtOrDefault(index)))]);
                case ("task", 0): return new AsyncRef(null);
                case ("task", 1): return new AsyncRef(Map(arguments[0], (expectedType as AsyncRef)?.Value));
                case ("cancellationtoken", 0): return new CancellationRef();
                case ("action", _):
                    return new CallbackRef([.. arguments.Select((item, index) => Map(item, (expectedType as CallbackRef)?.Parameters.ElementAtOrDefault(index)))], null);
                case ("func", > 0):
                    var callback = expectedType as CallbackRef;
                    return new CallbackRef([.. arguments.SkipLast(1).Select((item, index) => Map(item, callback?.Parameters.ElementAtOrDefault(index)))], Map(arguments[^1], callback?.Returns));
                case ("nullable", 1): return new OptionalRef(Map(arguments[0], expectedType is OptionalRef optional ? optional.Value : expectedType));
            }
            return Declared(type);
        }

        // A type of a product: by its full name, Contracts.PowerShell.RequestPayment, or by the name of a type of the module.
        TypeRef Declared(ParsedType type)
        {
            var cut = type.Name.LastIndexOf('.');
            TypeRef[] arguments = [.. type.Arguments.Select(argument => Map(argument, null))];
            if (cut < 0)
                return names.Contains(TypeName(type.Name)) ? new DeclaredRef(product, Canonical(TypeName(type.Name)), arguments) : Unknowable(type.Text);
            if (!components.TryGetValue(type.Name[..cut], out var component)) return Unknowable(type.Text);
            var simple = type.Name[(cut + 1)..];
            if (component == product)
                return names.Contains(TypeName(simple)) ? new DeclaredRef(product, Canonical(TypeName(simple)), arguments) : Unknowable(type.Text);
            return others[component].FirstOrDefault(each => Same(Identifier(each), simple)) is { } known ? new DeclaredRef(component, known, arguments) : Unknowable(type.Text);
        }

        // The name of a type of the product with the case of its declaration.
        string Canonical(string name) => names.First(each => Same(each, name));

        ProductMethod Method(PowerShellDeclaredMember member, ProductMethod? bound, string name)
        {
            var inputs = bound?.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In).ToList() ?? [];
            var parameters = member.Parameters.Select(parameter =>
            {
                var input = inputs.FirstOrDefault(each => Same(Variable(each.Name), parameter.Name));
                var given = input?.Name ?? (parameter.Name.EndsWith("Value", StringComparison.OrdinalIgnoreCase) && PowerShellTransformer.Automatic.Contains(parameter.Name[..^5]) ? parameter.Name[..^5] : parameter.Name);
                return new Parameter(given, Type(parameter.Type, input?.Type)!) { HasDefault = parameter.Default };
            }).ToList();
            return new(name, parameters, Type(member.Type, bound?.Returns, isReturn: true)) { IsStatic = member.Static };
        }

        // ---- Types ----

        var types = new List<ProductType>(csharp.Model.Types);
        foreach (var same in declared.GroupBy(each => TypeName(each.Type.Name), StringComparer.OrdinalIgnoreCase).OrderBy(same => same.Key, StringComparer.Ordinal))
        {
            var (file, type) = same.First();
            var name = same.Key;
            var design = wanted.GetValueOrDefault(name);
            void Unread(int line, int column, string subject, string reason) => unread.Add(new(Place(file, line, column), subject, reason));
            if (same.Count() > 1 || csharpNames.Contains(name))
            {
                Unread(type.Line, type.Column, name, csharpNames.Contains(name) ? "Types/ has a C# type of this name too, and RaC does not know which one the module gives."
                    : $"{same.Count()} declarations have this name. PowerShell loads one of them, and RaC does not know which.");
                continue;
            }
            locations[name] = Place(file, type.Line, type.Column);
            var visible = type.Members.Where(member => !member.Hidden).ToList();

            if (type.Kind == "enum")
            {
                var cases = new List<string>();
                foreach (var member in visible)
                {
                    var value = design?.Cases.FirstOrDefault(@case => Same(Identifier(@case), member.Name)) ?? member.Name;
                    locations.TryAdd($"{name}.{value}", Place(file, member.Line, member.Column));
                    cases.Add(value);
                    if (member.Value != null) Unread(member.Line, member.Column, $"{name}.{value}", $"It has the value {member.Value}. The values of cases are not part of the design: only their names are read.");
                }
                types.Add(new(name, TypeShape.Enum) { Cases = cases });
                continue;
            }
            if (type.Kind != "class")
            {
                Unread(type.Line, type.Column, name, $"It is a{(type.Kind.StartsWith('i') ? "n" : "")} {type.Kind}. RaC reads the classes and the enumerations of a script.");
                continue;
            }

            foreach (var member in visible.Where(member => member.Kind == "property"))
                Unread(member.Line, member.Column, $"{name}.{member.Name}", "It is a public property. The transformer writes a type with properties in C#, in Types/, as PowerShell has no property with a body.");

            var constructors = new List<IReadOnlyList<Parameter>>();
            foreach (var member in visible.Where(member => member is { Kind: "constructor", Static: false }))
            {
                var bound = design?.Constructors.FirstOrDefault(parameters => parameters.Count == member.Parameters.Count);
                constructors.Add(Method(member, bound == null ? null : new(name, bound, null), name).Parameters);
            }
            // PowerShell gives a class without a constructor one that takes nothing, and the transformer writes none for a
            // design without one too.
            if (constructors.Count == 0 && design?.Constructors.Count != 0) constructors.Add([]);

            var methods = new List<ProductMethod>();
            foreach (var member in visible.Where(member => member.Kind == "method"))
            {
                var bound = design?.Methods.FirstOrDefault(method => Same(Identifier(method.Name), member.Name) && method.IsStatic == member.Static);
                var method = Method(member, bound, bound?.Name ?? member.Name);
                locations.TryAdd($"{name}.{method.Name}", Place(file, member.Line, member.Column));
                methods.Add(method);
            }

            TypeRef? @base = null;
            var implements = new List<TypeRef>();
            foreach (var written in type.Bases)
            {
                var read = Type(written, null)!;
                if (read is ErrorRef) @base = read;
                else if (read is DeclaredRef { Component: not Unknown } contract && (contract.Component != product || csharpNames.Contains(contract.Name) || declared.All(each => !Same(TypeName(each.Type.Name), contract.Name))))
                    implements.Add(contract);
                else if (read is DeclaredRef { Component: not Unknown } parent) @base = parent;
                else Unread(type.Line, type.Column, name, $"It extends {written}, which no product of the system declares.");
            }
            var order = (design?.Implements ?? []).Select(each => each.ToString()).ToList();
            types.Add(new(name, TypeShape.Class)
            {
                Base = @base,
                Implements = [.. implements.Select((each, index) => (each, index)).OrderBy(each => order.IndexOf(each.each.ToString()) is var at and >= 0 ? at : order.Count + each.index).Select(each => each.each)],
                Constructors = constructors,
                Methods = methods
            });
        }

        return new(new(product, [.. types.OrderBy(type => type.Name, StringComparer.Ordinal)]), locations, unread, errors);
    }

    /// <summary>The name of a parameter as the transformer writes it, without its $.</summary>
    private static string Variable(string name)
    {
        var identifier = Identifier(name);
        return PowerShellTransformer.Automatic.Contains(identifier) ? identifier + "Value" : identifier;
    }

    private static string? SafeNamespace(string component)
    {
        try
        {
            return PowerShellTransformer.Namespace(component);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    // The namespaces that the transformer names through using namespace, or that PowerShell resolves by itself.
    private static readonly string[] Known = ["System.Collections.Generic.", "System.Threading.Tasks.", "System.Threading.", "System."];

    private static string Short(string name) => Known.FirstOrDefault(space => name.StartsWith(space, StringComparison.OrdinalIgnoreCase)) is { } space ? name[space.Length..] : name;

    private static TypeRef? ItemOf(TypeRef? type) => type switch
    {
        ListRef list => list.Item,
        MutableListRef list => list.Item,
        SequenceRef sequence => sequence.Item,
        ArrayRef array => array.Item,
        _ => null
    };

    private static DeclaredRef Unknowable(string text) => new(Unknown, text, []);

    private static string Identifier(string name) => PowerShellLanguage.Instance.Identifier(name).Text;

    // ---- Type names ----

    /// <summary>A type name as PowerShell writes it: Name, Name[Arguments] and Name[] for an array.</summary>
    private sealed record ParsedType(string Name, IReadOnlyList<ParsedType> Arguments, int Ranks, string Text);

    private sealed class TypeParser(string text)
    {
        private int at;

        public ParsedType Parse()
        {
            var type = Type();
            return at == text.Length ? type : throw new FormatException($"{text} has more after a type, at {at}.");
        }

        private ParsedType Type()
        {
            Space();
            var start = at;
            while (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] is '_' or '.' or '`' or '+')) at++;
            if (at == start) throw new FormatException($"{text} has no name at {at}.");
            var name = text[start..at];
            var arguments = new List<ParsedType>();
            var ranks = 0;
            while (at < text.Length && text[at] == '[')
            {
                at++;
                Space();
                if (at < text.Length && text[at] == ']')
                {
                    at++;
                    ranks++;
                    continue;
                }
                if (ranks > 0) throw new FormatException($"{text} has arguments after an array, at {at}.");
                while (true)
                {
                    arguments.Add(Type());
                    Space();
                    if (at < text.Length && text[at] == ',') { at++; continue; }
                    if (at < text.Length && text[at] == ']') { at++; break; }
                    throw new FormatException($"{text} has no closing ] at {at}.");
                }
            }
            return new(name, arguments, ranks, text[start..at]);
        }

        private void Space()
        {
            while (at < text.Length && text[at] == ' ') at++;
        }
    }

    private static string Load()
    {
        using var stream = typeof(PowerShellReader).Assembly.GetManifestResourceStream("RaC.Templates.PowerShell." + ScriptName)
            ?? throw new InvalidOperationException($"{ScriptName} is not a resource of {typeof(PowerShellReader).Assembly.GetName().Name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
