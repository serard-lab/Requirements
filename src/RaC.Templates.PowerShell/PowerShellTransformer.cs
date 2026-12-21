using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Templates.CSharp;

namespace RaC.Templates.PowerShell;

/// <summary>
/// Writes a product's structure as the sources of a PowerShell module. PowerShell declares classes and enumerations, but
/// no interface, record, generic type, property with a body or abstract member. It compiles C# with Add-Type, though, so
/// the module holds the types that PowerShell cannot declare as C#, in Types/, which the module compiles when it is
/// imported. <see cref="CSharpTypes"/> says which types those are. The others are PowerShell classes and enumerations, in
/// &lt;Name&gt;.psm1, whose methods throw. Where PowerShell lacks a concept:
/// <list type="bullet">
/// <item>PowerShell does not bind extension methods, so an extension becomes a method of the type that it extends, as
/// <see cref="Lowering"/> says. The pending type of an async value gets Await, which waits for the value.</item>
/// <item>The C# keeps the C# names, under the namespace Name.PowerShell, as the C# product's are under Name.CSharp, so that a
/// process can load both. PowerShell tells Result, Result[T] and Result[T, E] apart by their type arguments.</item>
/// <item>A type that a C# type uses is C# too: the C# compiles first, and cannot see the PowerShell classes.</item>
/// <item>A value that can be absent is Nullable when it is a number, a flag, a tuple or an enumeration.</item>
/// <item>A parameter named like one of PowerShell's automatic variables, such as input, takes Value after its name.</item>
/// </list>
/// </summary>
public sealed partial class PowerShellTransformer : ITransformer
{
    /// <summary>The end of the namespace of a module's C# types, such as Saga.PowerShell.</summary>
    public const string Suffix = ".PowerShell";

    /// <summary>The C# file of global usings, which Add-Type does not imply as the .NET SDK does.</summary>
    public const string GlobalUsings = "Types/GlobalUsings.g.cs";

    // PowerShell sets these itself, so a parameter cannot take their names.
    internal static readonly HashSet<string> Automatic = new(StringComparer.OrdinalIgnoreCase)
    {
        "_", "args", "ConsoleFileName", "EnabledExperimentalFeatures", "Error", "Event", "EventArgs", "EventSubscriber",
        "ExecutionContext", "false", "foreach", "HOME", "Host", "input", "IsCoreCLR", "IsLinux", "IsMacOS", "IsWindows",
        "LASTEXITCODE", "Matches", "MyInvocation", "NestedPromptLevel", "null", "PID", "PROFILE", "PSBoundParameters",
        "PSCmdlet", "PSCommandPath", "PSCulture", "PSDebugContext", "PSEdition", "PSHOME", "PSItem", "PSScriptRoot",
        "PSSenderInfo", "PSUICulture", "PSVersionTable", "PWD", "Sender", "ShellId", "StackTrace", "switch", "this", "true"
    };

    /// <summary>The C# types in Types/, one file each, and the PowerShell ones in &lt;Name&gt;.psm1.</summary>
    public IReadOnlyList<PlannedFile> Project(ProductModel product)
    {
        var lowered = Lowering.Extensions(product);
        var csharp = CSharpTypes(lowered);
        var types = lowered.Types.Where(type => csharp.Contains(type.Name))
            .Select(type => type.Awaits is { } awaited ? type with { Methods = [.. type.Methods, Await(awaited)] } : type);
        var sources = new CSharpTransformer(Suffix).Project(lowered with { Types = [.. types] }).Select(file => file with { Path = $"Types/{file.Path}" });
        return [.. sources, new($"{Module(product.Name)}.psm1", new Writer(lowered, csharp).Script())];
    }

    /// <summary>The module of a component, such as Shop.Orders, which names its folder and its manifest.</summary>
    /// <exception cref="ArgumentException">The name is not made of identifiers separated by dots.</exception>
    public static string Module(string component) => ModuleName().IsMatch(component) ? component
        : throw new ArgumentException($"A PowerShell module cannot be named {component}.", nameof(component));

    /// <summary>The namespace, and the assembly, of a component's C# types, such as Saga.PowerShell.</summary>
    public static string Namespace(string component) => Module(component) + Suffix;

    /// <summary>
    /// The GUID of a module's manifest, which the name gives, so that every scaffold of a product gives the same one. It is
    /// a UUID of version 8, made of the first bytes of a SHA-256 hash.
    /// </summary>
    public static Guid ModuleGuid(string component)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"rac:powershell-module:{Module(component)}"))[..16];
        bytes[6] = (byte)(bytes[6] & 0x0F | 0x80);
        bytes[8] = (byte)(bytes[8] & 0x3F | 0x80);
        return new Guid(bytes, bigEndian: true);
    }

    /// <summary>
    /// The names of the types that the module writes in C#: those that PowerShell cannot declare, as <see cref="Undeclarable"/>
    /// says, and every type of the product that one of them mentions.
    /// </summary>
    public static IReadOnlySet<string> CSharpTypes(ProductModel product)
    {
        var types = product.Types.ToDictionary(type => type.Name);
        var csharp = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<ProductType>(product.Types.Where(type => Undeclarable(type) != null));
        while (pending.TryPop(out var type))
        {
            if (!csharp.Add(type.Name)) continue;
            foreach (var used in type.Mentions().SelectMany(mention => mention.All()).OfType<DeclaredRef>())
                if (used.Component == product.Name && types.TryGetValue(used.Name, out var other) && !csharp.Contains(other.Name)) pending.Push(other);
        }
        return csharp;
    }

    /// <summary>Why PowerShell cannot declare a type of a lowered model, or null when a class or an enumeration of PowerShell can be it.</summary>
    public static string? Undeclarable(ProductType type)
    {
        if (type.Simulates != null) return "it stands for a .NET type, which C# uses";
        switch (type.Shape)
        {
            case TypeShape.Enum: return null;
            case TypeShape.Interface: return "PowerShell declares no interface";
            case TypeShape.Record: return "PowerShell has no record, whose values are equal by their content";
            case TypeShape.Module: return "PowerShell has no static class, which nothing creates";
            case TypeShape.Annotation: return "PowerShell declares no attribute";
        }
        var methods = type.Methods;
        IEnumerable<Parameter> parameters = [.. type.Constructors.SelectMany(constructor => constructor), .. methods.SelectMany(method => method.Parameters)];
        return type switch
        {
            { TypeParameters.Count: > 0 } => "PowerShell has no generic type",
            { IsAbstract: true } => "PowerShell has no abstract class",
            { Awaits: not null } => "it waits for a task",
            { Base: MutableListRef or MapRef } => "it extends a list or a map",
            _ when type.Implements.Any(contract => contract is SequenceRef or ListRef or MutableListRef or MapRef) => "it is a sequence, whose two enumerators PowerShell cannot declare",
            { Properties.Count: > 0 } => "PowerShell has no property with a body",
            _ when methods.Any(method => method.TypeParameters.Count > 0) => "PowerShell has no generic method",
            _ when methods.Any(method => method.Visibility == Visibility.Protected) => "PowerShell has no protected member",
            _ when methods.Any(method => method.Inheritance is Inheritance.Virtual or Inheritance.Abstract) => "PowerShell has no virtual member",
            _ when methods.Any(method => method.Through != null) => "PowerShell has no explicit implementation of an interface",
            _ when parameters.Any(parameter => parameter.Direction == ParameterDirection.Out) => "PowerShell has no out parameter",
            _ when parameters.Any(parameter => parameter.HasDefault) => "a method of PowerShell has no default value for a parameter",
            _ => null
        };
    }

    /// <summary>What waits for the value of a pending type, as C#'s await does.</summary>
    private static ProductMethod Await(TypeRef awaited) => new("Await", [new("token", new CancellationRef()) { HasDefault = true }], awaited);

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*\z")]
    private static partial Regex ModuleName();

    /// <summary>The PowerShell part of a lowered model: its enumerations, then its classes, by their names.</summary>
    private sealed class Writer(ProductModel product, IReadOnlySet<string> csharp)
    {
        private readonly Dictionary<string, ProductType> types = product.Types.ToDictionary(type => type.Name);

        // The namespaces whose types the script names without them, through using namespace.
        private readonly SortedSet<string> namespaces = new(StringComparer.Ordinal);

        public string Script()
        {
            var declared = product.Types.Where(type => !csharp.Contains(type.Name))
                .OrderBy(type => type.Shape != TypeShape.Enum).ThenBy(type => type.Name, StringComparer.Ordinal).ToArray();
            var module = Module(product.Name);
            if (declared.Length == 0)
                return $"# Every type of {module} is C#, in Types/, which {module}.Types.psm1 compiles and loads. The PowerShell of the module goes here.\n";
            var blocks = declared.Select(type => type.Shape == TypeShape.Enum ? Enumeration(type) : Class(type)).ToArray();
            var head = new StringBuilder($"# The PowerShell types of {module}. Its other types are C#, in Types/, which {module}.Types.psm1 loads first.\n");
            foreach (var name in namespaces) head.Append($"using namespace {name}\n");
            return $"{head}\n{string.Join("\n\n", blocks)}\n";
        }

        private static string Enumeration(ProductType type) =>
            $"enum {Identifier(type.Name)} {{\n{string.Concat(type.Cases.Select(@case => $"    {Identifier(@case)}\n"))}}}";

        private string Class(ProductType type)
        {
            List<string> bases = [];
            switch (type.Base)
            {
                case null: break;
                case ErrorRef: bases.Add("Exception"); break;
                case DeclaredRef declared: bases.Add(Type(declared)); break;
                default: throw Refused($"{type.Name} extends {type.Base}");
            }
            bases.AddRange(type.Implements.Select(contract => contract is DeclaredRef declared ? Type(declared) : throw Refused($"{type.Name} implements {contract}")));
            var name = Identifier(type.Name);
            List<string> members =
            [
                .. type.Constructors.Select(parameters => $"{name}({Parameters(parameters)}) {{\n{Throw(null)}\n}}"),
                .. type.Methods.Select(method =>
                    $"{(method.IsStatic ? "static " : "")}[{(method.Returns is { } returns ? Type(returns) : "void")}] {Identifier(method.Name)}({Parameters(method.Parameters)}) {{\n{Throw(method.Operation)}\n}}")
            ];
            var head = $"class {name}{(bases.Count == 0 ? "" : $" : {string.Join(", ", bases)}")}";
            return members.Count == 0 ? $"{head} {{\n}}" : $"{head} {{\n{string.Join("\n\n", members.Select(Indent))}\n}}";
        }

        private string Parameters(IEnumerable<Parameter> parameters) =>
            string.Join(", ", parameters.Select(parameter => $"[{Type(parameter.Type)}] ${Variable(parameter.Name)}"));

        private static string Variable(string name)
        {
            var identifier = Identifier(name);
            return Automatic.Contains(identifier) ? identifier + "Value" : identifier;
        }

        private static string Throw(string? operation) =>
            $"    throw [System.NotImplementedException]::new({(operation == null ? "" : Literal($"Not implemented: {operation}"))})";

        // ---- References to types ----

        private string Type(TypeRef type) => type switch
        {
            BasicRef { Type: BasicType.Bool } => "bool",
            BasicRef { Type: BasicType.Int32 } => "int",
            BasicRef { Type: BasicType.Int64 } => "long",
            BasicRef { Type: BasicType.Float64 } => "double",
            BasicRef => "string",
            DeclaredRef declared => Declared(declared),
            ListRef list => Generic("System.Collections.Generic", "IReadOnlyList", list.Item),
            MutableListRef list => Generic("System.Collections.Generic", "List", list.Item),
            ArrayRef array => $"{Type(array.Item)}[]",
            SequenceRef sequence => Generic("System.Collections.Generic", "IEnumerable", sequence.Item),
            IteratorRef iterator => Generic("System.Collections.Generic", "IEnumerator", iterator.Item),
            MapRef map => Generic("System.Collections.Generic", "Dictionary", map.Key, map.Value),
            EqualityRef equality => Generic("System.Collections.Generic", "IEqualityComparer", equality.Item),
            TupleRef tuple => $"ValueTuple[{string.Join(", ", tuple.Items.Select(Type))}]",
            AsyncRef { Value: null } => Used("System.Threading.Tasks", "Task"),
            AsyncRef { Value: { } value } => Generic("System.Threading.Tasks", "Task", value),
            CancellationRef => Used("System.Threading", "CancellationToken"),
            AnyRef => "object",
            TypeInfoRef => "type",
            ErrorRef => "Exception",
            CallbackRef { Returns: { } returns } callback => $"Func[{string.Join(", ", callback.Parameters.Append(returns).Select(Type))}]",
            CallbackRef { Parameters.Count: 0 } => "Action",
            CallbackRef callback => $"Action[{string.Join(", ", callback.Parameters.Select(Type))}]",
            OptionalRef { Value: var value } when IsValue(value) => $"Nullable[{Type(value)}]",
            OptionalRef optional => Type(optional.Value),
            _ => throw Refused($"{type} has no PowerShell type outside C#")
        };

        private string Used(string space, string name)
        {
            namespaces.Add(space);
            return name;
        }

        private string Generic(string space, string name, params TypeRef[] arguments) => $"{Used(space, name)}[{string.Join(", ", arguments.Select(Type))}]";

        /// <summary>
        /// A type of a product. The C# ones of this product are named through using namespace, those of another product by
        /// their full name, and a type that simulates a .NET type by the name of that type.
        /// </summary>
        private string Declared(DeclaredRef type)
        {
            string name;
            if (type.CSharpName is { } full && full.StartsWith("global::", StringComparison.Ordinal)) name = full["global::".Length..];
            else if (type.Component != product.Name) name = $"{Namespace(type.Component)}.{Identifier(type.CSharpName ?? type.Name)}";
            else if (!types.ContainsKey(type.Name)) throw Refused($"{type.Name} is not one of its types");
            else if (csharp.Contains(type.Name)) name = Used(Namespace(product.Name), Identifier(type.CSharpName ?? type.Name));
            else name = Identifier(type.Name);
            return type.Arguments.Count == 0 ? name : $"{name}[{string.Join(", ", type.Arguments.Select(Type))}]";
        }

        /// <summary>Whether a type is a .NET value type, which is absent only as a Nullable.</summary>
        private bool IsValue(TypeRef type) => type switch
        {
            BasicRef { Type: not BasicType.Text } or TupleRef or CancellationRef => true,
            DeclaredRef declared => declared.Component == product.Name && types.GetValueOrDefault(declared.Name)?.Shape == TypeShape.Enum,
            _ => false
        };

        private static string Indent(string text) => string.Join("\n", text.Split('\n').Select(line => line.Length == 0 ? line : "    " + line));

        private static string Identifier(string name) => PowerShellLanguage.Instance.Identifier(name).Text;

        private static string Literal(string text) => PowerShellLanguage.Instance.Literal(text).Text;

        private ArgumentException Refused(string reason) => new($"{product.Name} cannot be written in PowerShell: {reason}.");
    }
}
