using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.CSharp;

/// <summary>
/// Carries a product's structure in both directions: <see cref="Read"/> takes it from compiled C# types, and
/// <see cref="Project"/> writes it as C#. Reading what it wrote gives the same model. Neither direction carries
/// behaviour: a body is not read, and a projected one throws.
/// </summary>
/// <param name="suffix">
/// The end of each component's namespace, such as .CSharp in Builder.CSharp. The PowerShell pack writes the C# of its
/// modules under .PowerShell, so that a process can load both.
/// </param>
public sealed class CSharpTransformer(string suffix = CSharpTransformer.Suffix) : ITransformer
{
    /// <summary>The end of a product project's name, such as Builder.CSharp.</summary>
    public const string Suffix = ".CSharp";

    /// <summary>One file per type. A type that simulates a .NET type has none: C# uses the .NET type.</summary>
    public IReadOnlyList<PlannedFile> Project(ProductModel product) =>
        [.. product.Types.Where(type => type.Simulates == null).Select(type => new PlannedFile($"{type.Name}.cs", Source(product, type, suffix).Text.TrimEnd('\n') + "\n"))];

    /// <summary>Reads every public type of a product's assembly, and the members that code outside it can use. No code of the product runs.</summary>
    /// <param name="subject">The type that the specification describes, such as AbstractBuilder&lt;TClass&gt;. Its assembly is the product.</param>
    /// <param name="operations">The methods that the specification binds, with their qualified IDs.</param>
    /// <param name="names">
    /// The names that the specification gives to types, by their definition, and to methods, by their definition in the
    /// definition of their type. A method that implements, or overrides, a named one takes its name.
    /// </param>
    /// <exception cref="InvalidDataException">Lists everything that the neutral model cannot express.</exception>
    public static ProductModel Read(Type subject, IReadOnlyDictionary<MethodInfo, string> operations, IReadOnlyDictionary<MemberInfo, string>? names = null) =>
        new Reader(operations, names ?? new Dictionary<MemberInfo, string>()).Read(subject.Assembly);

    // ---- The model as C# ----

    private static Code Source(ProductModel product, ProductType type, string suffix)
    {
        var usings = type.Uses().Where(component => component != product.Name).Order(StringComparer.Ordinal)
            .Select(component => Code.Of($"using {Namespace(component, suffix)};\n")).ToArray();
        return Code.Of($$"""
            {{Code.Join(Code.Empty, usings)}}{{(usings.Length > 0 ? Code.Of($"\n") : Code.Empty)}}namespace {{Namespace(product.Name, suffix)}};

            {{Declaration(product, type)}}
            """);
    }

    private static Code Declaration(ProductModel product, ProductType type)
    {
        var name = Code.Of($"{Identifier(type.CSharpName ?? type.Name)}{Generic(type.TypeParameters)}");
        if (type.Shape == TypeShape.Enum) return Code.Of($$"""public enum {{name}} { {{List(type.Cases.Select(Identifier))}} }""");
        var open = type.IsAbstract ? Code.Of($"abstract ") : type.IsOpen ? Code.Empty : Code.Of($"sealed ");
        var keyword = type.Shape switch
        {
            TypeShape.Interface => Code.Of($"interface"),
            TypeShape.Module => Code.Of($"static class"),
            TypeShape.Record => Code.Of($"{open}record"),
            _ => Code.Of($"{open}class")
        };
        var fields = type.Fields.Count > 0 ? Parameters(type.Fields) : Code.Empty;
        Code[] bases =
        [
            .. type.Shape == TypeShape.Annotation ? [Code.Of($"Attribute")] : type.Base is { } extended ? [Base(extended)] : Array.Empty<Code>(),
            .. type.Implements.Select(Contract)
        ];
        var head = Code.Of($"public {keyword} {name}{fields}{(bases.Length > 0 ? Code.Of($" : {List(bases)}") : Code.Empty)}{Where(product, type.Where)}");
        Code[] members =
        [
            .. Constructors(type), .. type.Properties.Select(property => Property(type, property)),
            .. type.Methods.Select(method => Method(product, type, method)), .. Enumerator(product, type)
        ];
        return members.Length == 0 ? Code.Of($"{head};") : Code.Of($$"""
            {{head}}
            {
            {{Code.Join(Code.Of($"\n"), members.Select(member => Code.Of($"    {member}")))}}
            }
            """);
    }

    private static IEnumerable<Code> Constructors(ProductType type)
    {
        // C# adds a constructor without parameters to a class that declares none: public, or protected in an abstract class.
        if (type.Shape is TypeShape.Interface or TypeShape.Module || type.Fields.Count > 0 || type.Constructors is [{ Count: 0 }]) return [];
        if (type.Constructors.Count == 0) return type.IsAbstract ? [] : [Code.Of($"private {Identifier(type.CSharpName ?? type.Name)}() {{ }}")];
        return type.Constructors.Select(parameters => Code.Of($"public {Identifier(type.CSharpName ?? type.Name)}{Parameters(parameters)} => {NotImplemented(null)};"));
    }

    private static Code Property(ProductType type, ProductProperty property)
    {
        var name = property.Index.Count > 0 ? Code.Of($"this[{List(property.Index.Select(Parameter))}]") : Identifier(property.Name);
        var head = Code.Of($"{Type(property.Type)} {name}");
        var setter = property.Access == PropertyAccess.Init ? Code.Of($"init") : Code.Of($"set");
        var body = NotImplemented(null);
        var read = property.Access == PropertyAccess.Read;
        if (type.Shape == TypeShape.Interface) return read ? Code.Of($"{head} {{ get; }}") : Code.Of($"{head} {{ get; {setter}; }}");
        var modifiers = Modifiers(property.Visibility, false, property.Inheritance);
        if (property.Inheritance == Inheritance.Abstract) return read ? Code.Of($"{modifiers}{head} {{ get; }}") : Code.Of($"{modifiers}{head} {{ get; {setter}; }}");
        return read ? Code.Of($"{modifiers}{head} => {body};") : Code.Of($"{modifiers}{head} {{ get => {body}; {setter} => {body}; }}");
    }

    private static Code Method(ProductModel product, ProductType type, ProductMethod method)
    {
        var returns = method.Returns is { } result ? Type(result) : Code.Of($"void");
        var name = Identifier(method.CSharpName ?? method.Name);
        var parameters = Code.Of($"({List(method.Parameters.Select((parameter, index) => index == 0 && method.IsExtension ? Code.Of($"this {Parameter(parameter)}") : Parameter(parameter)))})");
        var signature = Code.Of($"{Generic(method.TypeParameters)}{parameters}{Where(product, method.Where)}");
        if (type.Shape == TypeShape.Interface) return Code.Of($"{returns} {name}{signature};");
        // C# gives the member only through the interface: the class has another member with its name.
        if (method.Through is { } contract) return Code.Of($"{returns} {Type(contract)}.{name}{signature} => {NotImplemented(method.Operation)};");
        var head = Code.Of($"{Modifiers(method.Visibility, method.IsStatic, method.Inheritance)}{returns} {name}{signature}");
        return method.Inheritance == Inheritance.Abstract ? Code.Of($"{head};") : Code.Of($"{head} => {NotImplemented(method.Operation)};");
    }

    // A class that is a sequence through an interface must also be one for code that knows only IEnumerable.
    private static IEnumerable<Code> Enumerator(ProductModel product, ProductType type) =>
        type.Shape is TypeShape.Class or TypeShape.Record && type.Base is not (MutableListRef or MapRef) && IsSequence(product, type)
            ? [Code.Of($"System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => {NotImplemented(null)};")] : [];

    private static bool IsSequence(ProductModel product, ProductType type) => type.Implements.Any(contract => contract switch
    {
        SequenceRef or ListRef or MutableListRef or MapRef => true,
        DeclaredRef declared when declared.Component == product.Name => product.Types.FirstOrDefault(other => other.Name == declared.Name) is { } inner && IsSequence(product, inner),
        _ => false
    });

    private static Code Modifiers(Visibility visibility, bool isStatic, Inheritance inheritance) => Code.Of($"{(visibility == Visibility.Protected ? Code.Of($"protected ") : Code.Of($"public "))}{(isStatic ? Code.Of($"static ") : Code.Empty)}{inheritance switch
    {
        Inheritance.Virtual => Code.Of($"virtual "),
        Inheritance.Abstract => Code.Of($"abstract "),
        Inheritance.Override => Code.Of($"override "),
        Inheritance.Sealed => Code.Of($"sealed override "),
        _ => Code.Empty
    }}");

    // C# allows notnull only without class and without a base class, and wants a base class before the interfaces.
    private static Code Where(ProductModel product, IReadOnlyList<Constraint> constraints) => Code.Join(Code.Empty, constraints.Select(constraint =>
    {
        var classes = constraint.Bounds.Where(bound => IsClass(product, bound)).ToArray();
        Code[] parts =
        [
            .. constraint.IsObject ? [constraint.IsNotNull ? Code.Of($"class") : Code.Of($"class?")]
                : constraint.IsNotNull && classes.Length == 0 ? [Code.Of($"notnull")] : Array.Empty<Code>(),
            .. classes.Concat(constraint.Bounds.Except(classes)).Select(Type),
            .. constraint.IsConstructible ? [Code.Of($"new()")] : Array.Empty<Code>()
        ];
        return Code.Of($" where {Identifier(constraint.Parameter)} : {List(parts)}");
    }));

    private static bool IsClass(ProductModel product, TypeRef bound) => bound switch
    {
        ErrorRef => true,
        DeclaredRef declared when declared.Component == product.Name => product.Types.FirstOrDefault(type => type.Name == declared.Name)?.Shape is not TypeShape.Interface,
        _ => false
    };

    private static Code NotImplemented(string? operation) => operation == null ? Code.Of($"throw new NotImplementedException()")
        : Code.Of($"throw new NotImplementedException({CSharpLanguage.Instance.Literal($"Not implemented: {operation}")})");

    // A class extends the concrete collections; a type implements the interfaces of collections.
    private static Code Base(TypeRef type) => type switch
    {
        MutableListRef list => Code.Of($"List<{Type(list.Item)}>"),
        MapRef map => Code.Of($"Dictionary<{Type(map.Key)}, {Type(map.Value)}>"),
        _ => Type(type)
    };

    private static Code Contract(TypeRef type) => type switch
    {
        MutableListRef list => Code.Of($"IList<{Type(list.Item)}>"),
        MapRef map => Code.Of($"IDictionary<{Type(map.Key)}, {Type(map.Value)}>"),
        _ => Type(type)
    };

    /// <summary>A type of a design as the generator writes it in C#, such as IReadOnlyList&lt;int&gt;: rac design patch writes it the same way.</summary>
    public static string Written(TypeRef type) => Type(type).Text;

    private static Code Type(TypeRef type) => type switch
    {
        BasicRef { Type: var basic } => basic switch
        {
            BasicType.Bool => Code.Of($"bool"),
            BasicType.Int32 => Code.Of($"int"),
            BasicType.Int64 => Code.Of($"long"),
            BasicType.Float64 => Code.Of($"double"),
            _ => Code.Of($"string")
        },
        ParameterRef parameter => Identifier(parameter.Name),
        DeclaredRef { CSharpName: { } name } declared when name.StartsWith("global::", StringComparison.Ordinal) => Code.Escaped(name),
        DeclaredRef { Arguments.Count: 0 } declared => Identifier(declared.CSharpName ?? declared.Name),
        DeclaredRef declared => Code.Of($"{Identifier(declared.CSharpName ?? declared.Name)}<{List(declared.Arguments.Select(Type))}>"),
        ListRef list => Code.Of($"IReadOnlyList<{Type(list.Item)}>"),
        MutableListRef list => Code.Of($"List<{Type(list.Item)}>"),
        ArrayRef array => Code.Of($"{Type(array.Item)}[]"),
        SequenceRef sequence => Code.Of($"IEnumerable<{Type(sequence.Item)}>"),
        IteratorRef iterator => Code.Of($"IEnumerator<{Type(iterator.Item)}>"),
        MapRef map => Code.Of($"Dictionary<{Type(map.Key)}, {Type(map.Value)}>"),
        EqualityRef equality => Code.Of($"IEqualityComparer<{Type(equality.Item)}>"),
        TupleRef tuple => Code.Of($"({List(tuple.Items.Select(Type))})"),
        AsyncRef { Value: null } => Code.Of($"Task"),
        AsyncRef { Value: { } value } => Code.Of($"Task<{Type(value)}>"),
        CancellationRef => Code.Of($"CancellationToken"),
        AnyRef => Code.Of($"object"),
        TypeInfoRef => Code.Of($"Type"),
        ErrorRef => Code.Of($"Exception"),
        CallbackRef { Returns: { } returns } callback => Code.Of($"Func<{List(callback.Parameters.Append(returns).Select(Type))}>"),
        CallbackRef { Parameters.Count: 0 } => Code.Of($"Action"),
        CallbackRef callback => Code.Of($"Action<{List(callback.Parameters.Select(Type))}>"),
        OptionalRef optional => Code.Of($"{Type(optional.Value)}?"),
        _ => throw new ArgumentException($"{type.GetType().Name} cannot be written in C#.", nameof(type))
    };

    private static Code Parameters(IEnumerable<Parameter> parameters) => Code.Of($"({List(parameters.Select(Parameter))})");

    private static Code Parameter(Parameter parameter) =>
        Code.Of($"{(parameter.Direction == ParameterDirection.Out ? Code.Of($"out ") : Code.Empty)}{Type(parameter.Type)} {Identifier(parameter.Name)}{(parameter.HasDefault ? Code.Of($" = default") : Code.Empty)}");

    private static Code Generic(IReadOnlyList<string> parameters) => parameters.Count == 0 ? Code.Empty : Code.Of($"<{List(parameters.Select(Identifier))}>");

    private static Code List(IEnumerable<Code> items) => Code.Join(Code.Of($", "), items);

    private static Code Namespace(string component, string suffix) => Code.Join(Code.Of($"."), (component + suffix).Split('.').Select(Identifier));

    private static Code Identifier(string name) => CSharpLanguage.Instance.Identifier(name);

    // ---- C# as the model ----

    private sealed class Reader
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        // The .NET types that a product may use although no language but C# has them. Each becomes a type of the first
        // product that uses it, which the products that use that one share.
        private static readonly Dictionary<string, Func<string, ProductType>> Simulations = new(StringComparer.Ordinal)
        {
            // DataAnnotations: a message, and the names of the members that it is about.
            ["System.ComponentModel.DataAnnotations.ValidationResult"] = name => new(name, TypeShape.Record)
            {
                Simulates = "System.ComponentModel.DataAnnotations.ValidationResult",
                Fields = [new("ErrorMessage", new OptionalRef(new BasicRef(BasicType.Text))), new("MemberNames", new SequenceRef(new BasicRef(BasicType.Text)))]
            }
        };

        // A specification binds a method of a closed type, such as Result<int, string>. Its token names the definition too.
        private readonly Dictionary<(Module, int), string> operations;
        private readonly Dictionary<Type, string> typeNames;
        private readonly Dictionary<(Module, int), string> methodNames;
        // The methods that are one member in the languages without overloads: an interface's and its implementation, a
        // virtual one and its overrides. Each points towards the representative of its member.
        private readonly Dictionary<(Module, int), (Module, int)> members = [];
        private readonly Dictionary<(Module, int), string> memberNames = [];
        private readonly SortedDictionary<string, ProductType> simulated = new(StringComparer.Ordinal);
        private readonly Dictionary<Assembly, HashSet<string>> mentioned = [];
        private readonly List<string> problems = [];
        private readonly SortedDictionary<string, string> versions = new(StringComparer.Ordinal);
        private Assembly product = null!;

        public Reader(IReadOnlyDictionary<MethodInfo, string> bound, IReadOnlyDictionary<MemberInfo, string> names)
        {
            operations = bound.ToDictionary(pair => Key(pair.Key), pair => pair.Value);
            typeNames = names.Where(pair => pair.Key is Type).ToDictionary(pair => (Type)pair.Key, pair => pair.Value);
            methodNames = names.Where(pair => pair.Key is MethodInfo).ToDictionary(pair => Key((MethodInfo)pair.Key), pair => pair.Value);
        }

        public ProductModel Read(Assembly assembly)
        {
            product = assembly;
            var exported = product.GetExportedTypes().OrderBy(type => type.MetadataToken).ToArray();
            Join(exported);
            var types = exported.Select(Read).Concat(simulated.Values).ToList();
            Clashes(exported);
            foreach (var name in types.GroupBy(type => type.Name).Where(same => same.Count() > 1)) problems.Add($"Two types are named {name.Key}.");
            foreach (var (_, operation) in operations) problems.Add($"{operation} is bound to a method that code outside the product cannot use.");
            if (problems.Count > 0)
                throw new InvalidDataException($"The structure of {product.GetName().Name} cannot be modelled:{Environment.NewLine}{string.Join(Environment.NewLine, problems.Distinct())}");
            return new(Component(product), [.. types.OrderBy(type => type.Name, StringComparer.Ordinal)])
            {
                Version = Version(product),
                Description = product.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? "",
                DependencyVersions = versions
            };
        }

        // ---- Members and their names ----

        private static (Module, int) Key(MethodInfo method) => (method.Module, method.MetadataToken);

        private (Module, int) Root((Module, int) key)
        {
            while (members.TryGetValue(key, out var next)) key = next;
            return key;
        }

        private void Join(IEnumerable<Type> exported)
        {
            void Union(MethodInfo one, MethodInfo other)
            {
                var (first, second) = (Root(Key(one)), Root(Key(other)));
                if (first != second) members[first] = second;
            }
            foreach (var type in exported)
            {
                if (type.IsClass)
                    foreach (var contract in type.GetInterfaces())
                    {
                        var map = type.GetInterfaceMap(contract);
                        for (var index = 0; index < map.InterfaceMethods.Length; index++)
                            if (map.TargetMethods[index] is { } target) Union(map.InterfaceMethods[index], target);
                    }
                foreach (var method in type.GetMethods(Declared))
                    if (Key(method.GetBaseDefinition()) != Key(method)) Union(method, method.GetBaseDefinition());
            }
            foreach (var same in methodNames.GroupBy(pair => Root(pair.Key)))
            {
                var given = same.Select(pair => pair.Value).Distinct().ToArray();
                if (given.Length > 1) problems.Add($"One member is named {string.Join(" and ", given)}: a method, the methods that it implements and those that override it have one name.");
                memberNames[same.Key] = given[0];
            }
        }

        private string MethodName(MethodInfo method) => memberNames.TryGetValue(Root(Key(method)), out var name) ? name : Short(method.Name);

        // An explicit implementation is named after its interface, as I.Reference.
        private static string Short(string name) => name[(name.LastIndexOf('.') + 1)..];

        /// <summary>Two members of a type with one name, which the languages without overloads cannot tell apart.</summary>
        private void Clashes(Type[] exported)
        {
            var extensions = exported.Where(IsModule).SelectMany(module => module.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(method => method.IsDefined(typeof(ExtensionAttribute))).ToLookup(Receiver);
            foreach (var type in exported.Where(type => !type.IsEnum && !IsModule(type)))
            {
                var own = new List<(string Name, object Member, string Shown)>();
                for (var level = type; level != null && level.Assembly == product; level = level.BaseType)
                    own.AddRange(Members(level));
                foreach (var contract in type.GetInterfaces().Where(contract => contract.Assembly == product)) own.AddRange(Members(contract));
                Clash(TypeName(type), own.Concat(extensions[(Definition(type), false)].Select(Member)));
                Clash($"the pending {TypeName(type)}", extensions[(Definition(type), true)].Select(Member));
            }
        }

        private void Clash(string owner, IEnumerable<(string Name, object Member, string Shown)> all)
        {
            foreach (var same in all.GroupBy(member => member.Name))
                if (same.DistinctBy(member => member.Member).ToArray() is { Length: > 1 } distinct)
                    problems.Add($"{owner} has {distinct.Length} members named {same.Key}: {string.Join(", ", distinct.Select(member => member.Shown))}. " +
                        "Give the others a name in Specification.Names.");
        }

        private IEnumerable<(string Name, object Member, string Shown)> Members(Type type) =>
            type.GetMethods(Declared).Where(method => Visible(method) && IsStructure(method)).Select(Member)
                .Concat(type.GetProperties(Declared).Where(property => property.GetMethod is { } getter && Visible(getter) && property.GetIndexParameters().Length == 0)
                    .Select(property => (property.Name, (object)$"property {property.Name}", $"{Shown(type)}.{property.Name}")));

        private (string Name, object Member, string Shown) Member(MethodInfo method) =>
            (MethodName(method), Root(Key(method)), $"{Shown(method.DeclaringType!)}.{Short(method.Name)}({string.Join(", ", method.GetParameters().Select(parameter => Shown(parameter.ParameterType)))})");

        private static string Shown(Type type) => type.IsGenericType
            ? $"{CSharpTypeName(type)}<{string.Join(", ", type.GetGenericArguments().Select(Shown))}>" : type.IsArray ? $"{Shown(type.GetElementType()!)}[]" : type.Name;

        // The type that an extension method extends, and whether it extends the pending value of an async one.
        private static (Type, bool) Receiver(MethodInfo method)
        {
            var receiver = Definition(method.GetParameters()[0].ParameterType);
            return receiver == typeof(Task<>) ? (Definition(method.GetParameters()[0].ParameterType.GetGenericArguments()[0]), true) : (receiver, false);
        }

        private static Type Definition(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

        private static bool IsModule(Type type) => type.IsClass && type.IsAbstract && type.IsSealed;

        private static bool Visible(MethodBase method) => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly;

        // Accessors belong to their property. The compiler writes the equality of a record. An override of ToString, Equals
        // or GetHashCode is behaviour: the structure has those methods anyway.
        private static bool IsStructure(MethodInfo method) => !method.IsDefined(typeof(CompilerGeneratedAttribute)) &&
            method.GetBaseDefinition().DeclaringType != typeof(object) && !(method.IsSpecialName && (method.Name.StartsWith("get_", StringComparison.Ordinal) || method.Name.StartsWith("set_", StringComparison.Ordinal)));

        // ---- Types ----

        private ProductType Read(Type type)
        {
            var name = TypeName(type);
            var csharp = CSharpTypeName(type) is var plain && plain != name ? plain : null;
            void Refuse(bool condition, string reason)
            {
                if (condition) problems.Add($"{name} {reason}.");
            }
            Refuse(type.IsNested, "is nested in another type");
            if (type.IsEnum)
            {
                var values = Enum.GetValuesAsUnderlyingType(type).Cast<object>().Select(Convert.ToInt64);
                Refuse(!values.SequenceEqual(Enumerable.Range(0, values.Count()).Select(index => (long)index)), "gives its names other values than 0, 1, 2 and so on");
                return new(name, TypeShape.Enum) { CSharpName = csharp, Cases = [.. Enum.GetNames(type)] };
            }
            Refuse(type.IsValueType, "is a struct");
            Refuse(typeof(Delegate).IsAssignableFrom(type), "is a delegate type");
            Refuse(type.GetFields(Declared).Any(field => field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly), "has a public field");
            Refuse(type.GetEvents(Declared).Any(@event => @event.AddMethod is { } add && Visible(add)), "has an event");
            Refuse(type.IsDefined(typeof(RequiredMemberAttribute)), "has a required member");

            var isAnnotation = typeof(Attribute).IsAssignableFrom(type);
            var shape = type.IsInterface ? TypeShape.Interface : IsModule(type) ? TypeShape.Module : isAnnotation ? TypeShape.Annotation
                : type.GetMethod("<Clone>$") != null ? TypeShape.Record : TypeShape.Class;
            Refuse(isAnnotation && type.BaseType != typeof(Attribute), "extends another annotation");
            var extended = shape is TypeShape.Class or TypeShape.Record && type.BaseType is { } parent && parent != typeof(object) ? Base(parent, name) : null;
            var abstracted = shape is TypeShape.Class or TypeShape.Record && type.IsAbstract;
            Refuse(abstracted && type.GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Any(constructor => Visible(constructor) && constructor.GetParameters().Length > 0),
                "has a protected constructor with parameters");

            var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance).OrderBy(constructor => constructor.MetadataToken).ToArray();
            // The compiler gives a positional record a Deconstruct method with the same parameters as its constructor.
            var positional = shape != TypeShape.Record ? null : type.GetMethods(Declared)
                .FirstOrDefault(method => method.Name == "Deconstruct" && method.IsDefined(typeof(CompilerGeneratedAttribute)))?.GetParameters().Select(parameter => parameter.Name).ToArray();
            var primary = positional == null ? null : constructors.Single(constructor => constructor.GetParameters().Select(parameter => parameter.Name).SequenceEqual(positional));
            Refuse(primary != null && constructors.Length > 1, "is a positional record with another public constructor");

            var isInterface = shape == TypeShape.Interface;
            return new(name, shape)
            {
                CSharpName = csharp,
                TypeParameters = Names(type.GetGenericArguments()),
                Where = Constraints(type.GetGenericArguments(), type, name),
                Base = extended,
                IsOpen = shape is TypeShape.Class or TypeShape.Record && !type.IsSealed,
                IsAbstract = abstracted,
                Implements = Implements(type, name),
                Fields = primary == null ? [] : Parameters(primary, name),
                Constructors = primary != null ? [] : [.. constructors.Select(constructor => Parameters(constructor, name))],
                Properties = [.. type.GetProperties(Declared).OrderBy(property => property.MetadataToken)
                    .Where(property => property.GetMethod is { } getter ? Visible(getter) : property.SetMethod is { } setter && Visible(setter))
                    .Where(property => (positional == null || !positional.Contains(property.Name)) && !(shape == TypeShape.Record && property.Name == "EqualityContract"))
                    .Select(property => Property(property, name, isInterface))],
                Methods =
                [
                    .. type.GetMethods(Declared).OrderBy(method => method.MetadataToken).Where(method => Visible(method) && IsStructure(method))
                        .Select(method => Method(method, name, isInterface, null)),
                    .. Explicit(type, name)
                ]
            };
        }

        private TypeRef? Base(Type parent, string name)
        {
            var extended = Reference(parent, Annotations.Oblivious, name);
            if (extended is DeclaredRef or ErrorRef or MutableListRef or MapRef) return extended;
            problems.Add($"{name} extends {parent}, which is neither a type of a product, an error, a list nor a map.");
            return null;
        }

        private IReadOnlyList<TypeRef> Implements(Type type, string name)
        {
            var inherited = type.BaseType?.GetInterfaces() ?? [];
            var all = type.GetInterfaces().Except(inherited).ToArray();
            var direct = all.Where(candidate => !all.Any(other => other != candidate && candidate.IsAssignableFrom(other)));
            // Every record is IEquatable of itself.
            return [.. direct.Where(contract => !(contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IEquatable<>)))
                .OrderBy(contract => contract.Name, StringComparer.Ordinal).Select(contract =>
                {
                    var reference = Reference(contract, Annotations.Oblivious, name);
                    if (reference is not (DeclaredRef or SequenceRef or ListRef or MutableListRef or MapRef))
                        problems.Add($"{name} implements {contract}, which is neither an interface of a product, a sequence, a list nor a map.");
                    return reference;
                })];
        }

        // The members that a class gives only through an interface of a product, because it has another member with their name.
        private IEnumerable<ProductMethod> Explicit(Type type, string name)
        {
            if (!type.IsClass) return [];
            return type.GetInterfaces().Where(contract => IsProduct(contract.Assembly)).SelectMany(contract =>
            {
                var map = type.GetInterfaceMap(contract);
                return map.TargetMethods.Where(target => target != null && target.DeclaringType == type && target.IsPrivate)
                    .Select(target => Method(target, name, false, Reference(contract, Annotations.Oblivious, name)));
            });
        }

        private ProductProperty Property(PropertyInfo property, string owner, bool isInterface)
        {
            var where = $"{owner}.{property.Name}";
            var getter = property.GetMethod;
            if (getter == null || !Visible(getter)) problems.Add($"{where} cannot be read.");
            else if (getter.IsStatic) problems.Add($"{where} is static.");
            var visibility = getter is { IsPublic: false } ? Visibility.Protected : Visibility.Public;
            var access = property.SetMethod is not { } setter || !(setter.IsPublic || visibility == Visibility.Protected && Visible(setter)) ? PropertyAccess.Read
                : setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)) ? PropertyAccess.Init : PropertyAccess.Write;
            return new(property.Name, Reference(property.PropertyType, Annotations.Of(property.GetCustomAttributesData(), property.DeclaringType!), where), access)
            {
                Index = getter == null ? [] : Parameters(getter, where),
                Visibility = visibility,
                Inheritance = getter == null ? Inheritance.None : Inherits(getter, isInterface)
            };
        }

        private ProductMethod Method(MethodInfo method, string owner, bool isInterface, TypeRef? through)
        {
            var where = $"{owner}.{Short(method.Name)}";
            if (method.IsSpecialName) problems.Add($"{where} is an operator.");
            var inheritance = through != null ? Inheritance.None : Inherits(method, isInterface);
            operations.Remove(Key(method), out var operation);
            var name = MethodName(method);
            return new(name, Parameters(method, where),
                method.ReturnType == typeof(void) ? null : Reference(method.ReturnType, Annotations.Of(method.ReturnParameter.GetCustomAttributesData(), method), where))
            {
                IsStatic = method.IsStatic,
                TypeParameters = Names(method.GetGenericArguments()),
                // An override and an explicit implementation take the constraints of what they replace, and cannot repeat them.
                Where = inheritance is Inheritance.Override or Inheritance.Sealed || through != null ? [] : Constraints(method.GetGenericArguments(), method, where),
                Visibility = method.IsPublic || through != null ? Visibility.Public : Visibility.Protected,
                Inheritance = inheritance,
                IsExtension = method.IsDefined(typeof(ExtensionAttribute)),
                Through = through,
                CSharpName = name == Short(method.Name) ? null : Short(method.Name),
                Operation = operation
            };
        }

        private static Inheritance Inherits(MethodInfo method, bool isInterface)
        {
            if (isInterface || method.IsStatic) return Inheritance.None;
            if (method.IsAbstract) return Inheritance.Abstract;
            if (Key(method.GetBaseDefinition()) != Key(method)) return method.IsFinal ? Inheritance.Sealed : Inheritance.Override;
            return method.IsVirtual && !method.IsFinal ? Inheritance.Virtual : Inheritance.None;
        }

        private IReadOnlyList<Parameter> Parameters(MethodBase method, string where) => [.. method.GetParameters().Select(parameter =>
        {
            var type = parameter.ParameterType;
            var direction = ParameterDirection.In;
            if (type.IsByRef)
            {
                if (parameter.IsOut) direction = ParameterDirection.Out;
                else problems.Add($"{where} passes {parameter.Name} by reference.");
                type = type.GetElementType()!;
            }
            if (parameter.HasDefaultValue && !IsEmpty(parameter.DefaultValue, type))
                problems.Add($"{where} has a default value for {parameter.Name} other than null or the empty value of its type.");
            if (parameter.IsDefined(typeof(ParamArrayAttribute))) problems.Add($"{where} takes any number of {parameter.Name}.");
            return new Parameter(parameter.Name!, Reference(type, Annotations.Of(parameter.GetCustomAttributesData(), method), where))
            {
                Direction = direction,
                HasDefault = parameter.HasDefaultValue
            };
        })];

        private static bool IsEmpty(object? value, Type type) =>
            value == null || type.IsValueType && !type.ContainsGenericParameters && value.Equals(Activator.CreateInstance(type));

        private IReadOnlyList<Constraint> Constraints(Type[] parameters, MemberInfo context, string where)
        {
            var all = new List<Constraint>();
            foreach (var parameter in parameters.Where(parameter => parameter.IsGenericParameter))
            {
                var attributes = parameter.GenericParameterAttributes;
                if (attributes.HasFlag(GenericParameterAttributes.NotNullableValueTypeConstraint)) problems.Add($"{where} requires a struct for {parameter.Name}.");
                var bounds = parameter.GetGenericParameterConstraints().Where(bound => bound != typeof(ValueType))
                    .OrderBy(bound => bound.IsInterface).ThenBy(bound => bound.Name, StringComparer.Ordinal).Select(bound => Reference(bound, Annotations.Oblivious, where)).ToArray();
                var constraint = new Constraint(parameter.Name)
                {
                    IsNotNull = Annotations.Of(parameter.GetCustomAttributesData(), context).Next() == Annotations.NotNull,
                    IsObject = attributes.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint),
                    IsConstructible = attributes.HasFlag(GenericParameterAttributes.DefaultConstructorConstraint),
                    Bounds = bounds
                };
                if (constraint.IsNotNull || constraint.IsObject || constraint.IsConstructible || bounds.Length > 0) all.Add(constraint);
            }
            return all;
        }

        // ---- Types of members ----

        private TypeRef Reference(Type type, Annotations annotations, string where)
        {
            // A value type has no annotation of its own: only its type arguments do.
            if (type.IsValueType)
                return Nullable.GetUnderlyingType(type) is { } value ? new OptionalRef(Reference(value, annotations, where)) : Plain(type, annotations, where);
            var optional = annotations.Next() == Annotations.Optional;
            var plain = Plain(type, annotations, where);
            return optional ? new OptionalRef(plain) : plain;
        }

        private TypeRef Plain(Type type, Annotations annotations, string where)
        {
            TypeRef[] Arguments() => [.. type.GetGenericArguments().Select(argument => Reference(argument, annotations, where))];
            if (type.IsGenericParameter) return new ParameterRef(type.Name);
            if (Basic(type) is { } basic) return new BasicRef(basic);
            if (type.IsArray)
            {
                if (type.GetArrayRank() == 1) return new ArrayRef(Reference(type.GetElementType()!, annotations, where));
                return Unknown(type, where);
            }
            var definition = Definition(type);
            if (definition == typeof(IReadOnlyList<>)) return new ListRef(Arguments()[0]);
            if (definition == typeof(List<>) || definition == typeof(IList<>)) return new MutableListRef(Arguments()[0]);
            if (definition == typeof(IEnumerable<>) || definition == typeof(IQueryable<>)) return new SequenceRef(Arguments()[0]);
            if (definition == typeof(IEnumerator<>)) return new IteratorRef(Arguments()[0]);
            if (definition == typeof(Dictionary<,>) || definition == typeof(IDictionary<,>))
            {
                var pair = Arguments();
                return new MapRef(pair[0], pair[1]);
            }
            if (definition == typeof(IEqualityComparer<>)) return new EqualityRef(Arguments()[0]);
            if (type == typeof(Task)) return new AsyncRef(null);
            if (definition == typeof(Task<>)) return new AsyncRef(Arguments()[0]);
            if (type == typeof(CancellationToken)) return new CancellationRef();
            if (type == typeof(object)) return new AnyRef();
            if (type == typeof(Type)) return new TypeInfoRef();
            if (definition.IsValueType && definition.FullName?.StartsWith("System.ValueTuple`", StringComparison.Ordinal) == true && type.GetGenericArguments().Length < 8)
                return new TupleRef(Arguments());
            if (definition == typeof(Action) || IsDelegate(definition, "Action`")) return new CallbackRef(Arguments(), null);
            if (IsDelegate(definition, "Func`"))
            {
                var all = Arguments();
                return new CallbackRef(all[..^1], all[^1]);
            }
            if (type.FullName is { } full && Simulations.TryGetValue(full, out var simulation)) return Simulated(type, simulation);
            if (!IsProduct(type.Assembly)) return typeof(Exception).IsAssignableFrom(type) ? new ErrorRef() : Unknown(type, where);
            if (type.Assembly != product) versions[Component(type.Assembly)] = Version(type.Assembly);
            var name = TypeName(type);
            return new DeclaredRef(Component(type.Assembly), name, Arguments()) { CSharpName = CSharpTypeName(type) is var plain && plain != name ? plain : null };
        }

        private BasicRef Unknown(Type type, string where)
        {
            problems.Add($"{where} uses {type}, which has no neutral type.");
            return new BasicRef(BasicType.Text);
        }

        private bool IsProduct(Assembly assembly) => assembly == product || assembly.GetName().Name!.EndsWith(Suffix, StringComparison.Ordinal);

        private DeclaredRef Simulated(Type type, Func<string, ProductType> simulation)
        {
            var home = Home(product, type.FullName!);
            var name = TypeName(type);
            if (home == product) simulated.TryAdd(type.FullName!, simulation(name));
            else versions[Component(home)] = Version(home);
            return new(Component(home), name, []) { CSharpName = $"global::{type.FullName}" };
        }

        // The product that declares the type which stands for a .NET type: the deepest product that uses it.
        private Assembly Home(Assembly assembly, string type)
        {
            var context = AssemblyLoadContext.GetLoadContext(assembly) ?? AssemblyLoadContext.Default;
            foreach (var reference in assembly.GetReferencedAssemblies().Where(reference => reference.Name!.EndsWith(Suffix, StringComparison.Ordinal)).OrderBy(reference => reference.Name, StringComparer.Ordinal))
            {
                var dependency = context.Assemblies.FirstOrDefault(loaded => loaded.GetName().Name == reference.Name) ?? context.LoadFromAssemblyName(reference);
                if (Mentions(dependency).Contains(type)) return Home(dependency, type);
            }
            return assembly;
        }

        private HashSet<string> Mentions(Assembly assembly)
        {
            if (mentioned.TryGetValue(assembly, out var known)) return known;
            const BindingFlags visible = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            static IEnumerable<Type> Inside(Type type) => type.HasElementType ? Inside(type.GetElementType()!)
                : type.IsGenericType ? type.GetGenericArguments().SelectMany(Inside).Prepend(type) : [type];
            var types = assembly.GetExportedTypes().SelectMany(type => type.GetInterfaces().Append(type.BaseType ?? typeof(object))
                .Concat(type.GetConstructors(visible).SelectMany(constructor => constructor.GetParameters().Select(parameter => parameter.ParameterType)))
                .Concat(type.GetMethods(visible).SelectMany(method => method.GetParameters().Select(parameter => parameter.ParameterType).Append(method.ReturnType)))
                .Concat(type.GetProperties(visible).Select(property => property.PropertyType)));
            return mentioned[assembly] = [.. types.SelectMany(Inside).Select(type => type.FullName).OfType<string>()];
        }

        private static bool IsDelegate(Type definition, string prefix) =>
            definition.Assembly == typeof(Func<>).Assembly && definition.Namespace == "System" && definition.Name.StartsWith(prefix, StringComparison.Ordinal);

        private static BasicType? Basic(Type type) => type == typeof(bool) ? BasicType.Bool : type == typeof(int) ? BasicType.Int32
            : type == typeof(long) ? BasicType.Int64 : type == typeof(double) ? BasicType.Float64 : type == typeof(string) ? BasicType.Text : null;

        private static string[] Names(Type[] parameters) => [.. parameters.Select(parameter => parameter.Name)];

        private string TypeName(Type type) => typeNames.TryGetValue(Definition(type), out var name) ? name : CSharpTypeName(type);

        private static string CSharpTypeName(Type type) => type.Name.Split('`')[0];

        // The package version. The SDK adds the commit to it, after a +.
        private static string Version(Assembly assembly) =>
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? assembly.GetName().Version!.ToString(3);

        private static string Component(Assembly assembly)
        {
            var name = assembly.GetName().Name!;
            return name.EndsWith(Suffix, StringComparison.Ordinal) ? name[..^Suffix.Length] : name;
        }
    }

    /// <summary>
    /// Which types of a member are written with a ?. The compiler records one byte per type, from the outside in: 2 for
    /// T?, 1 for T, 0 where nullability is not known. A value type has none, only its type arguments. NullabilityInfoContext
    /// is not used: it reports every T without constraints as nullable.
    /// </summary>
    private sealed class Annotations(byte[] flags)
    {
        public const byte NotNull = 1;
        public const byte Optional = 2;

        private int index;

        /// <summary>For the types whose annotations reflection does not give, such as a base class: none is optional.</summary>
        public static Annotations Oblivious => new([0]);

        /// <summary>The annotation of the next type of the member.</summary>
        public byte Next() => flags.Length == 1 ? flags[0] : index < flags.Length ? flags[index++] : (byte)0;

        /// <summary>The annotations of a member, or what its method and its type say for members that have none.</summary>
        public static Annotations Of(IList<CustomAttributeData> attributes, MemberInfo context)
        {
            var own = Find(attributes, "System.Runtime.CompilerServices.NullableAttribute");
            for (var scope = context; own == null && scope != null; scope = scope.DeclaringType)
                own = Find(scope.GetCustomAttributesData(), "System.Runtime.CompilerServices.NullableContextAttribute");
            return new(own ?? [0]);
        }

        private static byte[]? Find(IList<CustomAttributeData> attributes, string name) =>
            attributes.FirstOrDefault(attribute => attribute.AttributeType.FullName == name)?.ConstructorArguments[0].Value switch
            {
                byte same => [same],
                IReadOnlyCollection<CustomAttributeTypedArgument> each => [.. each.Select(flag => (byte)flag.Value!)],
                _ => null
            };
    }
}
