using System.Text.RegularExpressions;
using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python;

/// <summary>
/// Writes a product's structure as the sources of a Python package, with one module per type. Where Python lacks a
/// concept, or has its own way:
/// <list type="bullet">
/// <item>An interface without members names a closed family, so it becomes a type alias: the union of its members.
/// Other interfaces become protocols, which the classes that implement them name.</item>
/// <item>A record becomes a frozen dataclass, which compares by value. A list that it holds is a tuple, so that it
/// cannot change either.</item>
/// <item>Python has no overloading. The first function keeps its name, and the others add the names of their
/// parameters. A class has one __init__, and its other constructors are class methods.</item>
/// <item>An extension function becomes a method of the type that it extends, as <see cref="Lowering"/> says. One that
/// extends an async value becomes a method of a pending type, which is Awaitable.</item>
/// <item>An abstract class is an ABC. A protected member begins with _. A module of functions is a module.</item>
/// <item>An indexer is __getitem__ and __setitem__. Out parameters are returned: alone, or after the result in a tuple,
/// or as None when the function says false. A parameter with a default value takes None.</item>
/// <item>A cancellation is an asyncio Event, which is set to cancel.</item>
/// <item>Types are erased, so a type parameter that must be constructed, or whose errors are caught, is also passed as a
/// class: the type parameter TMaker gives the parameter maker_class. The bound of a type parameter cannot use another
/// one, which Any replaces there.</item>
/// </list>
/// Python runs no type check, so the workspace's linters do: mypy in strict mode and Ruff.
/// </summary>
public sealed partial class PythonTransformer : ITransformer
{
    // The modules of Python 3.15's standard library. A product of the same name would not be found: the library comes first.
    private static readonly HashSet<string> Library =
    [
        "abc", "annotationlib", "antigravity", "argparse", "array", "ast", "asyncio", "atexit", "base64", "bdb", "binascii", "bisect",
        "builtins", "bz2", "cProfile", "calendar", "cmath", "cmd", "code", "codecs", "codeop", "collections", "colorsys", "compileall",
        "compression", "concurrent", "configparser", "contextlib", "contextvars", "copy", "copyreg", "csv", "ctypes", "curses",
        "dataclasses", "datetime", "dbm", "decimal", "difflib", "dis", "doctest", "email", "encodings", "ensurepip", "enum", "errno",
        "faulthandler", "fcntl", "filecmp", "fileinput", "fnmatch", "fractions", "ftplib", "functools", "gc", "genericpath", "getopt",
        "getpass", "gettext", "glob", "graphlib", "grp", "gzip", "hashlib", "heapq", "hmac", "html", "http", "idlelib", "imaplib",
        "importlib", "inspect", "io", "ipaddress", "itertools", "json", "keyword", "linecache", "locale", "logging", "lzma", "mailbox",
        "marshal", "math", "mimetypes", "mmap", "modulefinder", "msvcrt", "multiprocessing", "netrc", "nt", "ntpath", "nturl2path",
        "numbers", "opcode", "operator", "optparse", "os", "pathlib", "pdb", "pickle", "pickletools", "pkgutil", "platform", "plistlib",
        "poplib", "posix", "posixpath", "pprint", "profile", "profiling", "pstats", "pty", "pwd", "py_compile", "pyclbr", "pydoc",
        "pydoc_data", "pyexpat", "queue", "quopri", "random", "re", "readline", "reprlib", "resource", "rlcompleter", "runpy", "sched",
        "secrets", "select", "selectors", "shelve", "shlex", "shutil", "signal", "site", "smtplib", "socket", "socketserver", "sqlite3",
        "ssl", "stat", "statistics", "string", "stringprep", "struct", "subprocess", "symtable", "sys", "sysconfig", "syslog",
        "tabnanny", "tarfile", "tempfile", "termios", "textwrap", "this", "threading", "time", "timeit", "tkinter", "token", "tokenize",
        "tomllib", "trace", "traceback", "tracemalloc", "tty", "turtle", "turtledemo", "types", "typing", "unicodedata", "unittest",
        "urllib", "uuid", "venv", "warnings", "wave", "weakref", "webbrowser", "winreg", "winsound", "wsgiref", "xml", "xmlrpc",
        "zipapp", "zipfile", "zipimport", "zlib", "zoneinfo",
        // What the tests of every workspace import.
        "conftest", "pytest"
    ];

    // The names that the generated files take from the standard library, and the module of each.
    private static readonly Dictionary<string, string> Standard = new()
    {
        ["Callable"] = "collections.abc", ["Sequence"] = "collections.abc", ["Protocol"] = "typing", ["Self"] = "typing",
        ["Enum"] = "enum", ["auto"] = "enum", ["dataclass"] = "dataclasses",
        ["Awaitable"] = "collections.abc", ["Generator"] = "collections.abc", ["Iterable"] = "collections.abc", ["Iterator"] = "collections.abc",
        ["ABC"] = "abc", ["abstractmethod"] = "abc", ["Any"] = "typing", ["final"] = "typing", ["override"] = "typing", ["Event"] = "asyncio"
    };

    public IReadOnlyList<PlannedFile> Project(ProductModel product) => new Writer(Lowering.Extensions(product)).Files();

    /// <summary>The distribution of a component: Builder gives builder, and Shop.HTTPServer gives shop-http-server.</summary>
    /// <exception cref="ArgumentException">Its module would not be found, or uv would not accept the name.</exception>
    public static string Distribution(string component)
    {
        var name = Snake(component.Replace('.', '_')).Replace('_', '-');
        if (!DistributionName().IsMatch(name)) throw new ArgumentException($"A Python distribution cannot be named {name}.", nameof(component));
        return !Library.Contains(Module(name)) ? name
            : throw new ArgumentException($"A Python package cannot be named {Module(name)}: the module of the standard library or of the tests would hide it.", nameof(component));
    }

    /// <summary>The module that a distribution installs: order-saga gives order_saga.</summary>
    public static string Module(string distribution) => distribution.Replace('-', '_');

    /// <summary>
    /// The annotation of a field of a record, as the files write it, for a type that needs no import: int, str,
    /// tuple[str, ...], int | None. Null for a type that a product or the standard library declares.
    /// </summary>
    public static string? Written(TypeRef type) => type switch
    {
        BasicRef { Type: BasicType.Bool } => "bool",
        BasicRef { Type: BasicType.Int32 or BasicType.Int64 } => "int",
        BasicRef { Type: BasicType.Float64 } => "float",
        BasicRef { Type: BasicType.Text } => "str",
        ListRef list => Written(list.Item) is { } item ? $"tuple[{item}, ...]" : null,
        OptionalRef optional => Written(optional.Value) is { } value ? $"{value} | None" : null,
        _ => null
    };

    /// <summary>A name in snake case: IsOk gives is_ok, and HTTPServer gives http_server.</summary>
    public static string Snake(string name) => Hump().Replace(name, "_").ToLowerInvariant();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex Hump();

    [GeneratedRegex(@"\A[a-z][a-z0-9]*(-[a-z0-9]+)*\z")]
    private static partial Regex DistributionName();

    /// <param name="Decorators">Such as @property, each on its line.</param>
    /// <param name="Receiver">self or cls, or null for a static method.</param>
    private sealed record Member(string Name, IReadOnlyList<Code> Decorators, Code Generic, Code? Receiver, IReadOnlyList<(string Name, Code Type)> Parameters, Code Returns)
    {
        public string? Operation { get; init; }

        public bool IsAsync { get; init; }

        /// <summary>Whether only its signature is written: an abstract method.</summary>
        public bool IsAbstract { get; init; }

        /// <summary>Whether it is a setter, which shares the name of its getter.</summary>
        public bool IsSetter { get; init; }
    }

    private sealed class Writer
    {
        private const int Width = PythonLanguage.Width;

        private readonly ProductModel product;
        private readonly Dictionary<string, ProductType> types;

        // Names that a file cannot use for something else: the types and type parameters, and those that two types share.
        private readonly HashSet<string> taken;
        private readonly HashSet<string> ambiguous;

        // The file being written: what it imports.
        private readonly SortedSet<string> modules = new(StringComparer.Ordinal);
        private readonly SortedDictionary<string, SortedSet<string>> standard = new(StringComparer.Ordinal);
        private readonly SortedDictionary<string, SortedSet<string>> others = new(StringComparer.Ordinal);
        private readonly SortedDictionary<string, string> locals = new(StringComparer.Ordinal);
        private ProductType current = null!;

        // The imports that close a cycle, as (module, imported module): Cycles finds them before the files are written.
        private readonly HashSet<(string Module, string Target)> lazy = [];

        public Writer(ProductModel product)
        {
            this.product = product;
            types = product.Types.ToDictionary(type => type.Name);
            string[] names = [.. types.Keys, .. product.Types.SelectMany(type => type.Mentions()).SelectMany(type => type.All()).OfType<DeclaredRef>().Where(type => type.Component != product.Name)
                .Select(type => (type.Component, type.Name)).Distinct().Select(type => type.Name)];
            var parameters = product.Types.SelectMany(type => type.TypeParameters.Concat(type.Methods.SelectMany(method => method.TypeParameters))).ToHashSet();
            ambiguous = [.. names.Where(name => names.Count(other => other == name) > 1 || parameters.Contains(name))];
            taken = [.. names, .. parameters];
            if (types.Keys.FirstOrDefault(parameters.Contains) is { } shadowed) throw Refused($"a type parameter is named {shadowed}, as a type of the product is");
        }

        public IReadOnlyList<PlannedFile> Files()
        {
            var files = product.Types.Select(type => (Name: FileName(type), Type: type)).OrderBy(file => file.Name, StringComparer.Ordinal).ToArray();
            Unique(files.Select(file => file.Name), $"{product.Name} has two types in module");
            var about = product.Description.Length > 0 ? product.Description : $"The product {product.Name}.";
            // Ruff sorts __all__ as isort does: the classes, then the modules, in lower case.
            Code[] exported = [.. files.OrderBy(file => file.Type.Shape == TypeShape.Module).Select(file => Literal(file.Type.Shape == TypeShape.Module ? file.Name : file.Type.Name))];
            var all = Code.Of($"__all__ = [{List(exported)}]");
            if (all.Text.Length > Width) all = Code.Of($"__all__ = [\n{Lines(exported.Select(name => Code.Of($"    {name},")))}\n]");
            Cycles(files.Select(file => file.Type));
            var init = Code.Of($"""
                {Docstring(about)}

                {Lines(files.OrderBy(file => file.Type.Shape != TypeShape.Module).Select(file => file.Type.Shape == TypeShape.Module
                    ? Code.Of($"from . import {Identifier(file.Name)}") : Code.Of($"from .{Identifier(file.Name)} import {Identifier(file.Type.Name)}")))}

                {all}
                """);
            return
            [
                File("__init__.py", init),
                File("py.typed", Code.Empty),
                .. files.Select(file => File($"{file.Name}.py", Source(file.Type)))
            ];
        }

        private static PlannedFile File(string path, Code content) => new(path, content.Text.TrimEnd('\n') + "\n");

        /// <summary>
        /// Finds the imports between modules of the product that close a cycle, such as a result and its pending
        /// result, which return each other. Python would find the other module half-made, so those imports are lazy:
        /// the module loads when the name is first used, which annotations never do.
        /// </summary>
        private void Cycles(IEnumerable<ProductType> all)
        {
            lazy.Clear();
            var imports = all.ToDictionary(FileName, type =>
            {
                Source(type);
                return locals.Keys.ToArray();
            });
            foreach (var (module, targets) in imports)
            {
                foreach (var target in targets.Where(target => Reaches(imports, target, module))) lazy.Add((module, target));
            }
        }

        /// <summary>Whether a module imports another, directly or through others.</summary>
        private static bool Reaches(Dictionary<string, string[]> imports, string from, string to)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<string>([from]);
            while (pending.TryPop(out var module))
            {
                if (module == to) return true;
                if (seen.Add(module) && imports.TryGetValue(module, out var targets)) foreach (var target in targets) pending.Push(target);
            }
            return false;
        }

        /// <summary>The module of a type, which its import names: a keyword such as match takes a final _.</summary>
        private static string FileName(ProductType type) => Identifier(Snake(type.Name)).Text;

        private Code Source(ProductType type)
        {
            modules.Clear();
            standard.Clear();
            others.Clear();
            locals.Clear();
            current = type;
            var declaration = type.Shape switch
            {
                TypeShape.Enum => Enumeration(type),
                TypeShape.Interface => IsFamily(type) ? Family(type) : Protocol(type),
                TypeShape.Module => Functions(type),
                _ => Class(type)
            };
            // As isort orders them: the standard library, the other products, then this one. Each group has its plain imports first.
            var groups = new[]
            {
                Imports(modules.Where(module => Standard.ContainsValue(module)), standard),
                Imports(modules.Where(module => !Standard.ContainsValue(module)), others),
                // Ruff sorts the lazy imports after the others.
                [.. locals.OrderBy(local => lazy.Contains((FileName(type), local.Key)))
                    .Select(local => Import($".{local.Key}", [local.Value], lazy.Contains((FileName(type), local.Key))))]
            }.Where(group => group.Length > 0).Select(Lines).ToArray();
            // isort leaves two blank lines before a class, and one before other statements, such as a type alias.
            var gap = declaration.Text.StartsWith("type ", StringComparison.Ordinal) ? Code.Of($"\n\n") : Code.Of($"\n\n\n");
            return groups.Length == 0 ? declaration : Code.Of($"{Code.Join(Code.Of($"\n\n"), groups)}{gap}{declaration}");
        }

        private static Code[] Imports(IEnumerable<string> plain, SortedDictionary<string, SortedSet<string>> from) =>
            [.. plain.Select(module => Code.Of($"import {Dotted(module)}")), .. from.Select(module => Import(module.Key, module.Value))];

        /// <summary>from module import a, b: classes before functions, as isort orders them.</summary>
        private static Code Import(string module, IEnumerable<string> names, bool isLazy = false)
        {
            Code[] all = [.. names.OrderBy(name => char.IsLower(name[0])).ThenBy(name => name, StringComparer.Ordinal).Select(Identifier)];
            var head = module.StartsWith('.') ? Code.Of($".{Dotted(module[1..])}") : Dotted(module);
            var from = isLazy ? Code.Of($"lazy from") : Code.Of($"from");
            var line = Code.Of($"{from} {head} import {List(all)}");
            return line.Text.Length <= Width ? line : Code.Of($"{from} {head} import (\n{Lines(all.Select(name => Code.Of($"    {name},")))}\n)");
        }

        private static Code Dotted(string module) => Code.Join(Code.Of($"."), module.Split('.').Select(Identifier));

        // ---- Declarations ----

        private Code Enumeration(ProductType type)
        {
            var cases = type.Cases.Select(@case => Code.Of($"    {Identifier(Snake(@case).ToUpperInvariant())} = {Std("auto")}()")).ToArray();
            Unique(type.Cases.Select(@case => Snake(@case).ToUpperInvariant()), $"{type.Name} has two cases named");
            return Code.Of($"class {Identifier(type.Name)}({Std("Enum")}):\n{(cases.Length == 0 ? Code.Of($"    pass") : Lines(cases))}");
        }

        /// <summary>A type alias: the union of the types that name the interface.</summary>
        private Code Family(ProductType type)
        {
            Code[] members = [.. Members(type).Select(member => Path(Own(member)))];
            var head = Code.Of($"type {Identifier(type.Name)} =");
            var union = Code.Join(Code.Of($" | "), members);
            var line = Code.Of($"{head} {union}");
            if (line.Text.Length <= Width) return line;
            return 4 + union.Text.Length <= Width ? Code.Of($"{head} (\n    {union}\n)")
                : Code.Of($"{head} (\n    {Code.Join(Code.Of($"\n    | "), members)}\n)");
        }

        private Code Protocol(ProductType type)
        {
            var members = Properties(type.Properties, null).Concat(Methods(type, type.Methods, inProtocol: true)).ToArray();
            Code[] parents = [.. Contracts(type, type.Implements).Select(Path), .. Iterated(type) is { } item ? [Code.Of($"{Std("Iterable")}[{item}]")] : Array.Empty<Code>(), Std("Protocol")];
            Unique(members.Where(member => !member.IsSetter).Select(member => member.Name), $"{type.Name} has two members named");
            var head = Heading(Code.Of($"class {Identifier(type.Name)}{Generic(type.TypeParameters, type.Where)}"), parents);
            return members.Length == 0 ? Code.Of($"{head}\n    pass")
                : Code.Of($"{head}\n{Code.Join(Code.Of($"\n\n"), members.Select(member => Indent(Definition(member, null))))}");
        }

        /// <summary>A module's functions.</summary>
        private Code Functions(ProductType type)
        {
            if (type.Methods.FirstOrDefault(method => !method.IsStatic) is { } instance) throw Refused($"{type.Name}.{instance.Name} is a function of a module that is not static");
            var functions = Methods(type, type.Methods.Select(method => method with { IsStatic = false }), inProtocol: false).Select(function => function with { Receiver = null }).ToArray();
            Unique(functions.Select(function => function.Name), $"{type.Name} has two functions named");
            return Code.Join(Code.Of($"\n\n\n"), functions.Select(function => Definition(function, Raise(function), depth: 0)));
        }

        /// <summary>A record or a class: its fields, its constructors, its properties and its methods.</summary>
        private Code Class(ProductType type)
        {
            var extended = Extended(type);
            var abstractBase = type.Base is DeclaredRef @base && Declaration(@base) is { IsAbstract: true };
            Code[] parents = [.. extended == null ? [] : new[] { extended }, .. Contracts(type, type.Implements).Select(Path),
                .. type.Awaits is { } awaited ? [Code.Of($"{Std("Awaitable")}[{Type(awaited)}]")] : Array.Empty<Code>(),
                .. type.IsAbstract && !abstractBase ? [Std("ABC")] : Array.Empty<Code>()];
            var head = Heading(Code.Of($"class {Identifier(type.Name)}{Generic(type.TypeParameters, type.Where)}"), parents);
            var fields = type.Fields.Select(field => (Name: Snake(field.Name), Type: Type(field.Type, held: type.Shape == TypeShape.Record))).ToArray();
            Unique(fields.Select(field => field.Name), $"{type.Name} has two fields named");
            // A record is a value that does not change. A class with fields is a dataclass too, whose fields can change.
            if (type.Shape == TypeShape.Record) head = Code.Of($"@{Std("dataclass")}(frozen=True, slots=True)\n{head}");
            else if (fields.Length > 0) head = Code.Of($"@{Std("dataclass")}(slots=True)\n{head}");
            var parts = new List<Code>
            {
                fields.Length == 0 ? Code.Of($"# The state goes here.") : Lines(fields.Select(field => Code.Of($"{Identifier(field.Name)}: {field.Type}")))
            };

            var members = new List<Member>();
            var self = Code.Of($"self");
            var cls = Code.Of($"cls");
            // A type parameter that must be constructed is also a class, which each constructor takes.
            var classes = Classes(type.TypeParameters, type.Where, []).ToArray();
            var constructors = type.Constructors.OrderBy(parameters => parameters.Count > 0).ToList();
            // A record's fields make its __init__, and a class without one has one without parameters.
            if (fields.Length == 0 && constructors.Count > 0)
            {
                if (constructors[0].Count > 0 || classes.Length > 0) members.Add(new("__init__", [], Code.Empty, self, [.. classes, .. Parameters(constructors[0])], Code.Of($"None")));
                constructors.RemoveAt(0);
            }
            // The other constructors are class methods: create, or with_ and the names of their parameters.
            foreach (var parameters in constructors)
                members.Add(new(parameters.Count == 0 ? "create" : $"with_{string.Join("_and_", parameters.Select(parameter => Snake(parameter.Name)))}",
                    [Code.Of($"@classmethod")], Code.Empty, cls, [.. classes, .. Parameters(parameters)], Std("Self")));

            members.AddRange(Properties(type.Properties, type));
            members.AddRange(Methods(type, type.Methods, inProtocol: false));
            // An awaitable gives its value through __await__.
            if (type.Awaits is { } value)
                members.Add(new("__await__", [], Code.Empty, self, [], Code.Of($"{Std("Generator")}[object, None, {Type(value)}]")));

            // What a protocol asks for and the class does not show: C# implements it explicitly.
            var known = fields.Select(field => field.Name).Concat(members.Select(member => member.Name)).Concat(Inherited(type)).ToHashSet();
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
                var missing = Properties(properties, type).Concat(Methods(definition, methods, inProtocol: false).Where(method => !known.Contains(method.Name))).ToArray();
                members.AddRange(missing);
                known.UnionWith(missing.Select(member => member.Name));
            }
            // A list or a map that the class does not extend is iterated through it.
            if (extended == null && Iterated(type) is { } item && !known.Contains("__iter__"))
                members.Add(new("__iter__", [], Code.Empty, self, [], Code.Of($"{Std("Iterator")}[{item}]")));

            Unique(fields.Select(field => field.Name).Concat(members.Where(member => !member.IsSetter).Select(member => member.Name)), $"{type.Name} has two members named");
            if (fields.Length == 0 && members.Count == 0) parts[0] = Code.Of($"{parts[0]}\npass");
            parts.AddRange(members.Select(member => Definition(member, member.IsAbstract ? null : Raise(member))));
            return Code.Of($"{head}\n{Code.Join(Code.Of($"\n\n"), parts.Select(Indent))}");
        }

        /// <summary>
        /// The head of a class as Ruff writes it: on one line when it fits, then with its bases on a line of their own, then
        /// with one base per line.
        /// </summary>
        private static Code Heading(Code name, IReadOnlyList<Code> parents)
        {
            if (parents.Count == 0) return Code.Of($"{name}:");
            var line = Code.Of($"{name}({List(parents)}):");
            if (line.Text.Length <= Width) return line;
            return 4 + List(parents).Text.Length <= Width ? Code.Of($"{name}(\n    {List(parents)}\n):")
                : Code.Of($"{name}(\n{Lines(parents.Select(parent => Code.Of($"    {parent},")))}\n):");
        }

        private Code Raise(Member member) =>
            member.Operation == null ? Code.Of($"raise NotImplementedError") : Code.Of($"raise NotImplementedError({Literal(member.Operation)})");

        // ---- Members ----

        /// <param name="owner">The record or the class, or null for a protocol, which only declares.</param>
        private IEnumerable<Member> Properties(IEnumerable<ProductProperty> properties, ProductType? owner)
        {
            var self = Code.Of($"self");
            foreach (var property in properties)
            {
                var type = Type(property.Type);
                var decorators = owner == null ? [] : Decorators(property.Inheritance);
                var isAbstract = owner != null && property.Inheritance == Inheritance.Abstract;
                if (property.Index.Count > 0)
                {
                    // Several indexes make a tuple.
                    var keys = property.Index.Select(parameter => Type(parameter.Type)).ToArray();
                    var key = keys.Length == 1 ? keys[0] : Code.Of($"tuple[{List(keys)}]");
                    yield return new("__getitem__", decorators, Code.Empty, self, [("key", key)], type) { IsAbstract = isAbstract };
                    if (property.Access == PropertyAccess.Write)
                        yield return new("__setitem__", decorators, Code.Empty, self, [("key", key), ("value", type)], Code.Of($"None")) { IsAbstract = isAbstract };
                    continue;
                }
                var name = Private(Snake(property.Name), property.Visibility);
                yield return new(name, [Code.Of($"@property"), .. decorators], Code.Empty, self, [], type) { IsAbstract = isAbstract };
                if (property.Access == PropertyAccess.Write)
                    yield return new(name, [Code.Of($"@{Identifier(name)}.setter"), .. decorators], Code.Empty, self, [(name, type)], Code.Of($"None")) { IsSetter = true, IsAbstract = isAbstract };
                if (property.Access == PropertyAccess.Init && owner != null)
                    yield return new($"with_{name}", [], Code.Empty, self, [(name, type)], Std("Self"));
            }
        }

        private static string PropertyName(ProductProperty property) => property.Index.Count > 0 ? "__getitem__" : Private(Snake(property.Name), property.Visibility);

        /// <summary>A protected member begins with _, as Python marks what belongs to the class and those that extend it.</summary>
        private static string Private(string name, Visibility visibility) => visibility == Visibility.Protected ? "_" + name : name;

        private Code[] Decorators(Inheritance inheritance) => inheritance switch
        {
            Inheritance.Abstract => [Code.Of($"@{Std("abstractmethod")}")],
            Inheritance.Override => [Code.Of($"@{Std("override")}")],
            Inheritance.Sealed => [Code.Of($"@{Std("final")}"), Code.Of($"@{Std("override")}")],
            _ => []
        };

        private IEnumerable<Member> Methods(ProductType type, IEnumerable<ProductMethod> methods, bool inProtocol)
        {
            var own = Own(type);
            var used = new HashSet<string>();
            foreach (var method in methods)
            {
                var snake = Private(Snake(method.Name), method.Visibility);
                var inputs = method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In);
                var name = used.Add(snake) ? snake : $"{snake}_with_{string.Join("_and_", inputs.Select(parameter => Snake(parameter.Name)))}";
                // A method of an object that returns the object's type is made to be chained.
                var chained = type.Shape == TypeShape.Class && !method.IsStatic && method.Returns is DeclaredRef returned &&
                    returned.Component == product.Name && returned.ToString() == own.ToString();
                var outs = method.Parameters.Any(parameter => parameter.Direction == ParameterDirection.Out);
                // An async function returns its value, which its caller awaits.
                var isAsync = method.Returns is AsyncRef && !outs;
                var returns = chained ? Std("Self") : method.Returns is AsyncRef { Value: var awaited } && isAsync ? awaited == null ? Code.Of($"None") : Type(awaited) : Returns(method);
                Code[] decorators = [.. method.IsStatic ? [Code.Of($"@staticmethod")] : Array.Empty<Code>(), .. inProtocol ? [] : Decorators(method.Inheritance)];
                yield return new(name, decorators, Generic(method.TypeParameters, method.Where), method.IsStatic ? null : Code.Of($"self"),
                    [.. Classes(method.TypeParameters, method.Where, method.Parameters), .. Parameters(method.Parameters)], returns)
                {
                    Operation = method.Operation,
                    IsAsync = isAsync,
                    IsAbstract = !inProtocol && method.Inheritance == Inheritance.Abstract
                };
            }
        }

        /// <summary>The parameters that the caller gives: those that are out are returned. One with a default value takes None.</summary>
        private IReadOnlyList<(string, Code)> Parameters(IEnumerable<Parameter> parameters) =>
            [.. parameters.Where(parameter => parameter.Direction == ParameterDirection.In).Select(parameter => (Snake(parameter.Name),
                parameter.HasDefault ? Code.Of($"{Type(parameter.Type is OptionalRef optional ? optional.Value : parameter.Type)} | None = None") : Type(parameter.Type)))];

        /// <summary>
        /// What a function returns. Out parameters come after the result, in a tuple. A function that says whether it found
        /// what it gives out returns it, or None.
        /// </summary>
        private Code Returns(ProductMethod method)
        {
            var outs = method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.Out).ToArray();
            if (outs.Length == 0) return method.Returns is { } returns ? Type(returns) : Code.Of($"None");
            if (outs.Length == 1 && method.Returns is BasicRef { Type: BasicType.Bool } && outs[0].Type is not OptionalRef) return Type(new OptionalRef(outs[0].Type));
            if (outs.Length == 1 && method.Returns == null) return Type(outs[0].Type);
            return Code.Of($"tuple[{List([.. method.Returns is { } result ? [Type(result)] : Array.Empty<Code>(), .. outs.Select(parameter => Type(parameter.Type))])}]");
        }

        /// <summary>
        /// The classes of the type parameters that a function constructs, and of the errors that it catches when nothing else
        /// says their type: TMaker gives maker_class.
        /// </summary>
        private IEnumerable<(string, Code)> Classes(IReadOnlyList<string> parameters, IReadOnlyList<Constraint> where, IReadOnlyList<Parameter> given)
        {
            var mentioned = given.SelectMany(parameter => parameter.Type.All()).OfType<ParameterRef>().Select(parameter => parameter.Name).ToHashSet();
            foreach (var parameter in parameters)
            {
                var constraint = where.FirstOrDefault(constraint => constraint.Parameter == parameter);
                var name = Snake((parameter.Length > 1 && parameter[0] == 'T' && char.IsUpper(parameter[1]) ? parameter[1..] : parameter) + "Class");
                if (constraint?.IsConstructible == true || constraint?.Bounds.Any(bound => bound is ErrorRef) == true && !mentioned.Contains(parameter))
                    yield return (name, Code.Of($"type[{Identifier(parameter)}]"));
            }
        }

        /// <summary>A definition with its decorators. A body of null declares only, as in a protocol.</summary>
        /// <param name="depth">The level of indentation of the definition: 1 in a class.</param>
        private Code Definition(Member member, Code? body, int depth = 1)
        {
            var docstring = member.Operation != null && body != null ? Code.Of($"\n    {Docstring(member.Operation)}") : Code.Empty;
            var signature = Signature(member, body == null ? Code.Of($": ...") : Code.Of($":"), depth);
            var definition = body == null ? signature : Code.Of($"{signature}{docstring}\n    {body}");
            return member.Decorators.Count == 0 ? definition : Code.Of($"{Lines(member.Decorators)}\n{definition}");
        }

        /// <summary>
        /// A signature as Ruff writes it inside a class: on one line when it fits, then with the parameters on one line of
        /// their own, then with one parameter per line.
        /// </summary>
        private static Code Signature(Member member, Code end, int depth)
        {
            Code[] parameters = [.. member.Parameters.Select(parameter => Code.Of($"{Identifier(parameter.Name)}: {parameter.Type}"))];
            if (member.Receiver is { } receiver) parameters = [receiver, .. parameters];
            var head = Code.Of($"{(member.IsAsync ? Code.Of($"async ") : Code.Empty)}def {Identifier(member.Name)}{member.Generic}(");
            var tail = Code.Of($") -> {member.Returns}{end}");
            var line = Code.Of($"{head}{List(parameters)}{tail}");
            if (depth * 4 + line.Text.Length <= Width) return line;
            // A parameter alone takes a comma when it goes on a line of its own.
            if (parameters.Length == 1 && depth * 4 + 4 + parameters[0].Text.Length + 1 <= Width) return Code.Of($"{head}\n    {parameters[0]},\n{tail}");
            return depth * 4 + 4 + List(parameters).Text.Length <= Width ? Code.Of($"{head}\n    {List(parameters)}\n{tail}")
                : Code.Of($"{head}\n{Lines(parameters.Select(parameter => Code.Of($"    {parameter},")))}\n{tail}");
        }

        // ---- References to types ----

        /// <param name="held">Whether a record holds the value, which must not change then.</param>
        private Code Type(TypeRef type, bool held = false) => type switch
        {
            BasicRef { Type: BasicType.Bool } => Code.Of($"bool"),
            BasicRef { Type: BasicType.Int32 or BasicType.Int64 } => Code.Of($"int"),
            BasicRef { Type: BasicType.Float64 } => Code.Of($"float"),
            BasicRef { Type: BasicType.Text } => Code.Of($"str"),
            ParameterRef parameter => Identifier(parameter.Name),
            ListRef list => held ? Code.Of($"tuple[{Type(list.Item, held)}, ...]") : Code.Of($"{Std("Sequence")}[{Type(list.Item)}]"),
            SequenceRef sequence => held ? Code.Of($"tuple[{Type(sequence.Item, held)}, ...]") : Code.Of($"{Std("Iterable")}[{Type(sequence.Item)}]"),
            MutableListRef list => Code.Of($"list[{Type(list.Item)}]"),
            ArrayRef array => Code.Of($"list[{Type(array.Item)}]"),
            IteratorRef iterator => Code.Of($"{Std("Iterator")}[{Type(iterator.Item)}]"),
            MapRef map => Code.Of($"dict[{Type(map.Key)}, {Type(map.Value)}]"),
            EqualityRef equality => Code.Of($"{Std("Callable")}[[{Type(equality.Item)}, {Type(equality.Item)}], bool]"),
            TupleRef tuple => Code.Of($"tuple[{List(tuple.Items.Select(item => Type(item, held)))}]"),
            AsyncRef async => Code.Of($"{Std("Awaitable")}[{(async.Value is { } value ? Type(value) : Code.Of($"None"))}]"),
            CancellationRef => Std("Event"),
            AnyRef => Code.Of($"object"),
            TypeInfoRef => Code.Of($"type[object]"),
            ErrorRef => Code.Of($"Exception"),
            OptionalRef optional => Code.Of($"{Type(optional.Value, held)} | None"),
            CallbackRef callback => Code.Of($"{Std("Callable")}[[{List(callback.Parameters.Select(parameter => Type(parameter)))}], {(callback.Returns is { } returns ? Type(returns) : Code.Of($"None"))}]"),
            DeclaredRef declared => Path(declared),
            _ => throw Refused($"{type} has no Python type")
        };

        /// <summary>The name of a type with its arguments, which the file imports, or its module when two types share the name.</summary>
        private Code Path(DeclaredRef type)
        {
            Code name;
            if (type is { Component: "typing", Name: "Any" }) return Std("Any");
            if (type.Component == product.Name)
            {
                var declaration = types.GetValueOrDefault(type.Name) ?? throw Refused($"{type.Name} is not one of its types");
                if (declaration != current) locals[FileName(declaration)] = type.Name;
                name = Identifier(type.Name);
            }
            else
            {
                var module = Module(Distribution(type.Component));
                if (ambiguous.Contains(type.Name))
                {
                    modules.Add(module);
                    name = Code.Of($"{Identifier(module)}.{Identifier(type.Name)}");
                }
                else
                {
                    if (!others.TryGetValue(module, out var names)) others[module] = names = new(StringComparer.Ordinal);
                    names.Add(type.Name);
                    name = Identifier(type.Name);
                }
            }
            return type.Arguments.Count == 0 ? name : Code.Of($"{name}[{List(type.Arguments.Select(argument => Type(argument)))}]");
        }

        /// <summary>A name from the standard library, which the file imports, or its full path when the product uses the name.</summary>
        private Code Std(string name)
        {
            var module = Standard[name];
            if (taken.Contains(name))
            {
                modules.Add(module);
                return Code.Of($"{Dotted(module)}.{Identifier(name)}");
            }
            if (!standard.TryGetValue(module, out var names)) standard[module] = names = new(StringComparer.Ordinal);
            names.Add(name);
            return Identifier(name);
        }

        private Code Generic(IReadOnlyList<string> parameters, IReadOnlyList<Constraint> where) => parameters.Count == 0 ? Code.Empty
            : Code.Of($"[{List(parameters.Select(parameter => Code.Of($"{Identifier(parameter)}{Bound(where.FirstOrDefault(constraint => constraint.Parameter == parameter))}")))}]");

        /// <summary>
        /// The bound of a type parameter: one type, which cannot use type parameters, so Any replaces them. Every type is an
        /// object, and None is the only null.
        /// </summary>
        private Code Bound(Constraint? constraint)
        {
            var bounds = constraint?.Bounds ?? [];
            if (bounds.Count > 1) throw Refused($"{current.Name} bounds {constraint!.Parameter} by {bounds.Count} types, and Python by one");
            if (bounds.Count == 0) return Code.Empty;
            var any = bounds[0].All().OfType<ParameterRef>().Select(parameter => parameter.Name).Distinct()
                .ToDictionary(name => name, _ => (TypeRef)new DeclaredRef("typing", "Any", []));
            return Code.Of($": {Type(Lowering.Substitute(bounds[0], any))}");
        }

        /// <summary>What the class extends: a class of the product, an exception, a list or a dict.</summary>
        private Code? Extended(ProductType type) => type.Base switch
        {
            null => null,
            DeclaredRef declared when Declaration(declared) is { Shape: TypeShape.Class } => Path(declared),
            ErrorRef => Code.Of($"Exception"),
            MutableListRef list => Code.Of($"list[{Type(list.Item)}]"),
            MapRef map => Type(map),
            var other => throw Refused($"{type.Name} extends {other}, which a Python class cannot extend")
        };

        /// <summary>
        /// The item of the list, sequence or map that a type is, through what it implements or what its protocols inherit:
        /// a map gives its keys.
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
                    case MapRef map: return Type(map.Key);
                }
            }
            return null;
        }

        /// <summary>The names of the members that a class has from the classes of the product that it extends.</summary>
        private IEnumerable<string> Inherited(ProductType type)
        {
            for (var parent = Declaration(type.Base ?? new AnyRef()); parent != null; parent = Declaration(parent.Base ?? new AnyRef()))
            {
                foreach (var property in parent.Properties) yield return PropertyName(property);
                foreach (var method in parent.Methods.Where(method => !method.IsStatic)) yield return Private(Snake(method.Name), method.Visibility);
                foreach (var contract in AllContracts(parent))
                {
                    foreach (var property in types[contract.Name].Properties) yield return PropertyName(property);
                    foreach (var method in types[contract.Name].Methods) yield return Snake(method.Name);
                }
                if (Iterated(parent) != null) yield return "__iter__";
            }
        }

        // ---- What the model says about a type ----

        private ProductType? Declaration(TypeRef type) => type is DeclaredRef declared && declared.Component == product.Name ? types.GetValueOrDefault(declared.Name) : null;

        private DeclaredRef Own(ProductType type) => Lowering.Own(product.Name, type);

        private ProductType[] Members(ProductType type) => [.. product.Types.Where(member => member.Implements.Any(contract => Declaration(contract) == type))];

        /// <summary>Whether an interface only names its members. The product declares them all, so the list is closed.</summary>
        private bool IsFamily(ProductType type) => type is { Shape: TypeShape.Interface, Properties.Count: 0, Methods.Count: 0, TypeParameters.Count: 0 } &&
            Members(type) is { Length: > 0 } members && members.All(member => member.TypeParameters.Count == 0 && member.Base == null);

        /// <summary>The protocols that a type names itself, without the families, which are unions.</summary>
        private IEnumerable<DeclaredRef> Contracts(ProductType type, IEnumerable<TypeRef> named)
        {
            foreach (var contract in named.OfType<DeclaredRef>())
            {
                if (contract.Component != product.Name) throw Refused($"{type.Name} implements {contract}, an interface of {contract.Component}");
                if (!IsFamily(types[contract.Name])) yield return contract;
            }
        }

        /// <summary>The protocols that a type implements, with those that they inherit, and the arguments that the type gives them.</summary>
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

        private static Dictionary<string, TypeRef> Arguments(DeclaredRef type, ProductType definition) =>
            definition.TypeParameters.Zip(type.Arguments).ToDictionary(pair => pair.First, pair => pair.Second);

        // ---- Text ----

        private static Code Docstring(string text) => Code.Of($"\"\"\"{PythonLanguage.Instance.Docstring(text)}\"\"\"");

        private static Code Indent(Code code) => Lines(code.Lines().Select(line => line.Text.Length == 0 ? line : Code.Of($"    {line}")));

        private static Code Lines(IEnumerable<Code> lines) => Code.Join(Code.Of($"\n"), lines);

        private static Code List(IEnumerable<Code> items) => Code.Join(Code.Of($", "), items);

        private static Code Identifier(string name) => PythonLanguage.Instance.Identifier(name);

        private static Code Literal(string text) => PythonLanguage.Instance.Literal(text);

        private static void Unique(IEnumerable<string> names, string problem)
        {
            if (names.GroupBy(name => name).FirstOrDefault(same => same.Count() > 1) is { } twice) throw Refused($"{problem} {twice.Key}");
        }

        private static ArgumentException Refused(string reason) => new($"The product cannot be written in Python: {reason}.");
    }
}
