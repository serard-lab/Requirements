using System.Text.RegularExpressions;
using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Rust;

/// <summary>
/// Writes a product's structure as the sources of a Rust crate, with one module per type. Where Rust lacks a concept:
/// <list type="bullet">
/// <item>An interface without members names a closed family, so it becomes an enum with one variant per member. Other
/// interfaces become traits, whose implementations call the type's own functions.</item>
/// <item>An abstract class becomes a trait. Its abstract members are required, the others are provided, and its static
/// functions and state belong to a struct, XState, that the implementer holds. The interfaces that it implements and
/// the abstract class that it extends are supertraits, whose members the implementer gives. A class that extends
/// another abstract class holds the state of that one, and gets a struct of its own only for its static functions.</item>
/// <item>A class that extends an error implements std::error::Error. One that extends a list or a map dereferences to a Vec or a HashMap.</item>
/// <item>Rust has no overloading. The first function keeps its name, and the others add the names of their parameters.</item>
/// <item>Rust has no default values: a parameter with one is an Option. An out parameter is returned: a bool with one
/// out parameter becomes an Option of it, and other results become a tuple.</item>
/// <item>Async work is an async fn, and a callback that returns it an AsyncFnMut. Cancellation is tokio-util's CancellationToken.</item>
/// <item>References are not shared. What makes a value takes its parts, other functions borrow, and type parameters are Clone.</item>
/// </list>
/// Extensions are methods of the type that they extend, as <see cref="Lowering"/> rewrites them. Nothing in the model
/// says that a method of a class leaves its object unchanged, so each one takes &amp;mut self.
/// </summary>
public sealed partial class RustTransformer : ITransformer
{
    // Crates that the compiler brings. A crate with the same name would hide one of them.
    private static readonly HashSet<string> BuiltInCrates = ["alloc", "core", "proc_macro", "std", "test"];

    // src/lib.rs and src/main.rs are the roots of a crate, and src/mod.rs reads like one. The others name a module already.
    private static readonly HashSet<string> NotAModule = ["lib", "main", "mod", "crate", "self", "super"];

    public IReadOnlyList<PlannedFile> Project(ProductModel product) => new Writer(Lowering.Extensions(product)).Files();

    /// <summary>The crates of crates.io that the product's sources use, with their versions, in the order of their names.</summary>
    public static IReadOnlyList<(string Crate, string Version)> ExternalCrates(ProductModel product) =>
        product.Types.SelectMany(type => type.Mentions()).SelectMany(type => type.All()).Any(type => type is CancellationRef) ? [("tokio-util", "0.7")] : [];

    /// <summary>The crate of a component: Builder gives builder, and OrderSaga gives order_saga.</summary>
    /// <exception cref="ArgumentException">Cargo or the compiler would not accept the name.</exception>
    public static string Crate(string component)
    {
        var name = Snake(component.Replace('.', '_'));
        return !BuiltInCrates.Contains(name) && RustLanguage.Instance.Identifier(name).Text == name ? name
            : throw new ArgumentException($"A Rust crate cannot be named {name}.", nameof(component));
    }

    /// <summary>A name in snake case: IsOk and isOk give is_ok, and HTTPServer gives http_server.</summary>
    public static string Snake(string name) => Hump().Replace(name, "_").ToLowerInvariant();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex Hump();

    private enum Passing
    {
        /// <summary>The receiver gets the value itself: a field, a result, or a part of a new value.</summary>
        Owned,
        /// <summary>The argument of a function that does not keep it.</summary>
        Borrowed,
        /// <summary>What a getter shows of its object.</summary>
        Viewed
    }

    /// <summary>What can be derived for a type: nothing when it holds a trait object or a callback.</summary>
    private enum Derives { Nothing, Debug, Value }

    /// <param name="Receiver">Such as &amp;self. Null for an associated function.</param>
    private sealed record Function(string Name, Code Generic, Code? Receiver, IReadOnlyList<(string Name, Code Type)> Parameters, Code? Returns)
    {
        public string? Operation { get; init; }
        public bool IsAsync { get; init; }

        /// <summary>The expression that the function returns, or null when nobody has written it.</summary>
        public Code? Body { get; init; }
    }

    private sealed class Writer
    {
        private static readonly Code Shared = Code.Of($"&self");
        private static readonly Code Exclusive = Code.Of($"&mut self");
        private static readonly Code Consumed = Code.Of($"self");
        private static readonly Code Self = Code.Of($"Self");

        private readonly ProductModel product;
        private readonly Dictionary<string, ProductType> types;

        // Names that a file cannot use for something else: the types and type parameters, and those that two types share.
        private readonly HashSet<string> taken;
        private readonly HashSet<string> ambiguous;

        // The file being written.
        private readonly SortedSet<string> imports = new(StringComparer.Ordinal);
        private ProductType current = null!;

        public Writer(ProductModel product)
        {
            // The state of each abstract class is a struct of its own, which holds the class's static functions.
            this.product = product with
            {
                Types = [.. product.Types.Concat(product.Types.Where(type => HasState(product, type)).Select(type => new ProductType(State(type), TypeShape.Class)
                {
                    TypeParameters = type.TypeParameters,
                    Where = type.Where,
                    Constructors = [[]],
                    Methods = [.. type.Methods.Where(method => method.IsStatic)]
                })).OrderBy(type => type.Name, StringComparer.Ordinal)]
            };
            types = this.product.Types.ToDictionary(type => type.Name);
            string[] names = [.. types.Keys, .. this.product.Types.SelectMany(type => type.Mentions()).SelectMany(type => type.All()).OfType<DeclaredRef>()
                .Where(type => type.Component != product.Name).Select(type => (type.Component, type.Name)).Distinct().Select(type => type.Name)];
            ambiguous = [.. names.GroupBy(name => name).Where(same => same.Count() > 1).Select(same => same.Key)];
            taken = [.. names, .. this.product.Types.SelectMany(type => type.TypeParameters.Concat(type.Methods.SelectMany(method => method.TypeParameters)))];
        }

        public IReadOnlyList<PlannedFile> Files()
        {
            var modules = product.Types.Select(type => (Name: Module(type), Type: type)).OrderBy(module => module.Name, StringComparer.Ordinal).ToArray();
            Unique(modules.Select(module => module.Name), $"{product.Name} has two types in module");
            var about = product.Description.Length > 0 ? product.Description : $"The product {product.Name}.";
            // A module of functions is public, so that they are called through it. A module of a type gives the type.
            var declared = modules.Select(module => module.Type.Shape == TypeShape.Module ? Code.Of($"pub mod {Identifier(module.Name)};") : Code.Of($"mod {Identifier(module.Name)};"));
            var exported = modules.Where(module => module.Type.Shape != TypeShape.Module).Select(module => Code.Of($"pub use {Identifier(module.Name)}::{Identifier(module.Type.Name)};"));
            var library = Code.Of($"""
                //! {RustLanguage.Instance.Comment(about)}

                {Lines(declared)}

                {Lines(exported)}
                """);
            return [File("src/lib.rs", library), .. modules.Select(module => File($"src/{module.Name}.rs", Source(module.Type)))];
        }

        private static PlannedFile File(string path, Code content) => new(path, content.Text.TrimEnd('\n') + "\n");

        private static string Module(ProductType type)
        {
            var name = Snake(type.Name);
            return NotAModule.Contains(name) ? name + "_type" : name;
        }

        private Code Source(ProductType type)
        {
            imports.Clear();
            current = type;
            var declaration = Code.Join(Code.Of($"\n\n"), type.Shape switch
            {
                TypeShape.Enum => [Enumeration(type)],
                TypeShape.Interface => IsFamily(type) ? Family(type) : [Trait(type)],
                TypeShape.Module => FreeFunctions(type),
                TypeShape.Annotation => [Annotation(type)],
                _ when IsAbstract(type) => [Abstract(type)],
                _ => Structure(type)
            });
            // rustfmt sorts each group of imports. Those of other crates come first.
            var groups = imports.GroupBy(path => path.StartsWith("crate::", StringComparison.Ordinal)).OrderBy(group => group.Key)
                .Select(group => Code.Of($"{Lines(group.Select(path => Code.Of($"use {Import(path)};")))}\n\n"));
            return Code.Of($"{Code.Join(Code.Empty, groups)}{declaration}");
        }

        // ---- Declarations ----

        private static Code Enumeration(ProductType type) => Code.Of($$"""
            #[derive(Debug, Clone, Copy, PartialEq, Eq)]
            pub enum {{Identifier(type.Name)}} {
            {{Lines(type.Cases.Select(name => Code.Of($"    {Identifier(name)},")))}}
            }
            """);

        /// <summary>An enum of the types that name the interface, and the conversion of each one into it.</summary>
        private IEnumerable<Code> Family(ProductType type)
        {
            var name = Identifier(type.Name);
            var members = Members(type).Select(member => (Variant: Identifier(member.Name), Type: Type(Own(member), Passing.Owned))).ToArray();
            yield return Code.Of($$"""
                {{Derive(Level(type, []))}}pub enum {{name}} {
                {{Lines(members.Select(member => Code.Of($"    {member.Variant}({member.Type}),")))}}
                }
                """);
            foreach (var member in members)
                yield return Code.Of($$"""
                    impl From<{{member.Type}}> for {{name}} {
                        fn from(value: {{member.Type}}) -> Self {
                            Self::{{member.Variant}}(value)
                        }
                    }
                    """);
        }

        private Code Trait(ProductType type)
        {
            foreach (var property in type.Properties.Where(property => property.Access == PropertyAccess.Init))
                throw Refused($"{type.Name}.{property.Name} is set when an object is made, which a trait cannot ask for");
            foreach (var property in type.Properties.Where(property => property.Index.Count > 0))
                throw Refused($"{type.Name} has an indexer, which a trait cannot ask for");
            foreach (var method in type.Methods.Where(method => method.IsStatic || method.TypeParameters.Count > 0))
                throw Refused($"{type.Name}.{method.Name} is static or generic, which a trait object cannot call");
            var parents = type.Implements.Where(IsTrait).Cast<DeclaredRef>().Select(Path).ToArray();
            var head = Opening(Code.Of($"pub trait {Identifier(type.Name)}"), type.TypeParameters, type.Where, Parents(parents));
            var contract = Contract(type, type.Properties, type.Methods);
            Code[] functions = [.. contract.Select(function => Signature(function, Code.Of($";")))];
            return Code.Of($"{AllowAsync(contract)}{(functions.Length == 0 ? Closed(head) : Block(head, functions, Code.Of($"\n")))}");
        }

        // A public trait with an async fn does not say whether its future can cross threads. The implementer decides.
        private static Code AllowAsync(IEnumerable<Function> functions) => functions.Any(function => function.IsAsync) ? Code.Of($"#[allow(async_fn_in_trait)]\n") : Code.Empty;

        /// <summary>An abstract class: a trait whose implementer holds the class's state, and gives what the class leaves abstract.</summary>
        private Code Abstract(ProductType type)
        {
            var parents = Supertraits(type).Select(Path).ToArray();
            var head = Opening(Code.Of($"pub trait {Identifier(type.Name)}"), type.TypeParameters, type.Where, Parents(parents));
            // What an interface or the class that this one extends declares, the implementer gives through that trait.
            var inherited = Inherited(type);
            var name = Snake(type.Name);
            var used = new HashSet<string>([$"{name}_state", $"{name}_state_mut"]);
            List<Function> functions = [];
            if (HasState(product, type))
            {
                var state = Path(new DeclaredRef(product.Name, State(type), [.. type.TypeParameters.Select(parameter => (TypeRef)new ParameterRef(parameter))]));
                functions.Add(new($"{name}_state", Code.Empty, Shared, [], Code.Of($"&{state}")));
                functions.Add(new($"{name}_state_mut", Code.Empty, Exclusive, [], Code.Of($"&mut {state}")));
            }
            foreach (var property in type.Properties.Where(property => !inherited.Contains(Snake(property.Name)) && property.Inheritance is not (Inheritance.Override or Inheritance.Sealed)))
            {
                if (property.Index.Count > 0 || property.Access != PropertyAccess.Read) throw Refused($"{type.Name}.{property.Name} can be set or indexed, which a trait cannot ask for");
                functions.Add(new(Snake(property.Name), Code.Empty, Shared, [], Type(property.Type, Passing.Viewed)) { Body = property.Inheritance == Inheritance.Abstract ? null : Code.Empty });
            }
            var own = type.Methods.Where(method => !method.IsStatic && method.Through == null && method.Inheritance is not (Inheritance.Override or Inheritance.Sealed));
            foreach (var (method, methodName) in Overloads(own, used).Where(pair => !inherited.Contains(pair.Name)))
                functions.Add(Method(type, method, methodName, Exclusive) with { Body = method.Inheritance == Inheritance.Abstract ? null : Code.Empty });
            Unique(functions.Select(function => function.Name), $"{type.Name} has two functions named");
            // A required function has no body. A provided one fails until someone writes it.
            var members = functions.Select(function => function.Body == null ? Signature(function, Code.Of($";"))
                : Implementation(function with { Body = null }, isPublic: false));
            // A trait cannot give again what its supertraits declare, so the operations of those functions mark the trait.
            var given = type.Methods.Where(method => method.Operation != null && !method.IsStatic
                && (method.Through != null || method.Inheritance is Inheritance.Override or Inheritance.Sealed || inherited.Contains(Snake(method.Name))));
            var marks = given.Select(method => Code.Of($"/// {RustLanguage.Instance.Comment($"{Snake(method.Name)}: {method.Operation}")}\n"));
            return Code.Of($"{Code.Join(Code.Empty, marks)}{AllowAsync(functions)}{Block(head, members, Code.Of($"\n\n"))}");
        }

        /// <summary>The settings of an annotation, which a generator reads. Rust has no annotation that a crate can declare for itself.</summary>
        private Code Annotation(ProductType type)
        {
            var fields = type.Properties.Select(property => Code.Of($"pub {Identifier(Snake(property.Name))}: {Field(type, property.Type)},"));
            var level = type.Properties.Select(property => Level(property.Type, [])).Append(Derives.Value).Min();
            var derive = level == Derives.Value ? Code.Of($"#[derive(Debug, Clone, Default, PartialEq)]\n") : Code.Of($"#[derive(Debug, Default)]\n");
            return Code.Of($$"""
                {{derive}}pub struct {{Identifier(type.Name)}} {
                {{Lines(fields.Select(field => Code.Of($"    {field}")))}}
                }
                """);
        }

        /// <summary>A record or a class: the struct, its functions, its default value and its traits.</summary>
        private IEnumerable<Code> Structure(ProductType type)
        {
            switch (type.Base)
            {
                case null or ErrorRef or MutableListRef or MapRef: break;
                case DeclaredRef extended when Declaration(extended) is { } parent && IsAbstract(parent):
                    throw Refused($"{type.Name} extends the abstract {extended.Name}, which Rust writes as a trait: implement it for a struct by hand");
                default: throw Refused($"{type.Name} extends {type.Base}, and a Rust struct extends nothing");
            }
            var own = Code.Of($"{Identifier(type.Name)}{Generic(type.TypeParameters)}");
            Code implement(Code after) => Opening(Code.Of($"impl"), type.TypeParameters, type.Where, Code.Of($" {after}"), Keeps(type));
            yield return Code.Of($$"""
                {{Derive(Level(type, []))}}pub struct {{own}} {
                {{Lines(Fields(type).Select(field => Code.Of($"    {field}")))}}
                }
                """);

            var functions = Functions(type).ToArray();
            Unique(functions.Select(function => function.Name), $"{type.Name} has two functions named");
            if (functions.Length > 0)
                yield return Block(implement(own), functions.Select(function => Implementation(function, isPublic: true)), Code.Of($"\n\n"));

            if (type.Constructors.Any(parameters => parameters.Count == 0))
                yield return Code.Of($$"""
                    {{implement(Code.Of($"{Std("Default")} for {own}"))}}
                        fn default() -> Self {
                            Self::new()
                        }
                    }
                    """);

            foreach (var indexer in type.Properties.Where(property => property.Index.Count > 0))
                foreach (var code in Indexer(implement, own, indexer)) yield return code;

            if (type.Base is ErrorRef)
            {
                yield return Code.Of($$"""
                    {{implement(Code.Of($"std::fmt::Display for {own}"))}}
                        fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
                            let _ = formatter;
                            todo!()
                        }
                    }
                    """);
                yield return Closed(implement(Code.Of($"std::error::Error for {own}")));
            }
            if (type.Base is MutableListRef or MapRef)
            {
                var target = type.Base is MutableListRef list ? Code.Of($"{Std("Vec")}<{Type(list.Item, Passing.Owned)}>") : Type(type.Base, Passing.Owned);
                yield return Code.Of($$"""
                    {{implement(Code.Of($"std::ops::Deref for {own}"))}}
                        type Target = {{target}};

                        fn deref(&self) -> &Self::Target {
                            todo!()
                        }
                    }
                    """);
                yield return Code.Of($$"""
                    {{implement(Code.Of($"std::ops::DerefMut for {own}"))}}
                        fn deref_mut(&mut self) -> &mut Self::Target {
                            todo!()
                        }
                    }
                    """);
            }
            if (type.Awaits is { } awaited)
                yield return Code.Of($$"""
                    {{implement(Code.Of($"IntoFuture for {own}"))}}
                        type Output = {{Type(awaited, Passing.Owned)}};
                        type IntoFuture = std::pin::Pin<{{Std("Box")}}<dyn Future<Output = Self::Output>>>;

                        fn into_future(self) -> Self::IntoFuture {
                            todo!()
                        }
                    }
                    """);

            foreach (var contract in Contracts(type))
            {
                var definition = types[contract.Name];
                var arguments = Arguments(contract, definition);
                var properties = definition.Properties.Select(property => property with { Type = Lowering.Substitute(property.Type, arguments) });
                var methods = definition.Methods.Select(method => method with
                {
                    Parameters = [.. method.Parameters.Select(parameter => parameter with { Type = Lowering.Substitute(parameter.Type, arguments) })],
                    Returns = method.Returns == null ? null : Lowering.Substitute(method.Returns, arguments)
                });
                var members = Contract(definition, properties, methods);
                var head = implement(Code.Of($"{Path(contract)} for {own}"));
                yield return members.Count == 0 ? Closed(head) : Block(head,
                    members.Select(member => Implementation(member with { Body = Delegation(type, contract, member, functions) }, isPublic: false)), Code.Of($"\n\n"));
            }
        }

        /// <summary>The item at an index: Index, and IndexMut when it can be replaced. Several parameters make a tuple.</summary>
        private IEnumerable<Code> Indexer(Func<Code, Code> implement, Code own, ProductProperty indexer)
        {
            var parameters = indexer.Index.Select(parameter => (Name: Identifier(Snake(parameter.Name)), Type: Type(parameter.Type, Passing.Owned))).ToArray();
            var (key, pattern) = parameters.Length == 1 ? (parameters[0].Type, parameters[0].Name)
                : (Code.Of($"({List(parameters.Select(parameter => parameter.Type))})"), Code.Of($"({List(parameters.Select(parameter => parameter.Name))})"));
            var output = Type(indexer.Type, Passing.Owned);
            yield return Code.Of($$"""
                {{implement(Code.Of($"std::ops::Index<{key}> for {own}"))}}
                    type Output = {{output}};

                    fn index(&self, {{pattern}}: {{key}}) -> &Self::Output {
                        let _ = {{pattern}};
                        todo!()
                    }
                }
                """);
            if (indexer.Access == PropertyAccess.Write)
                yield return Code.Of($$"""
                    {{implement(Code.Of($"std::ops::IndexMut<{key}> for {own}"))}}
                        fn index_mut(&mut self, {{pattern}}: {{key}}) -> &mut Self::Output {
                            let _ = {{pattern}};
                            todo!()
                        }
                    }
                    """);
        }

        private IEnumerable<Code> Fields(ProductType type)
        {
            if (type.Fields.Count == 0)
                return type.TypeParameters.Count == 0 ? [Code.Of($"// The state goes here.")]
                    // The compiler refuses a type parameter that no field uses.
                    : [Code.Of($"// The state goes here, in place of this field."), Code.Of($"_state: std::marker::PhantomData<{Phantom(type.TypeParameters)}>,")];
            var used = type.Fields.SelectMany(field => field.Type.All()).OfType<ParameterRef>().Select(parameter => parameter.Name).ToHashSet();
            if (type.TypeParameters.FirstOrDefault(parameter => !used.Contains(parameter)) is { } unused)
                throw Refused($"no field of {type.Name} uses its type parameter {unused}");
            Unique(type.Fields.Select(field => Snake(field.Name)), $"{type.Name} has two fields named");
            return type.Fields.Select(field => Code.Of($"pub {Identifier(Snake(field.Name))}: {Field(type, field.Type)},"));
        }

        // ---- Functions ----

        /// <summary>The functions of a module: free functions, which its module gives.</summary>
        private IEnumerable<Code> FreeFunctions(ProductType module)
        {
            var functions = Overloads(module.Methods, []).Select(pair => Method(module, pair.Method, pair.Name, null)).ToArray();
            Unique(functions.Select(function => function.Name), $"{module.Name} has two functions named");
            return functions.Select(function => Implementation(function, isPublic: true));
        }

        private IEnumerable<Function> Functions(ProductType type)
        {
            // The constructor without parameters comes first, so that it is the one named new. A method does not take its name.
            var used = new HashSet<string>();
            foreach (var (parameters, name) in Named(type.Constructors.OrderBy(parameters => parameters.Count > 0), _ => "new", parameters => parameters, used, "with"))
                yield return new(name, Code.Empty, null, Parameters(parameters, Passing.Owned, type.Awaits != null), Self);

            foreach (var property in type.Properties.Where(property => property.Index.Count == 0))
            {
                var name = Snake(property.Name);
                yield return new(name, Code.Empty, Shared, [], Type(property.Type, Passing.Viewed));
                if (property.Access == PropertyAccess.Init)
                    yield return new($"with_{name}", Code.Empty, Consumed, [(name, Type(property.Type, Passing.Owned))], Self);
                if (property.Access == PropertyAccess.Write)
                    yield return new($"set_{name}", Code.Empty, Exclusive, [(name, Argument(property.Type, Passing.Borrowed, false, false))], null);
            }

            foreach (var (method, name) in Overloads(type.Methods, used))
            {
                // A pending value is awaited once. A conversion to another value leaves its object as it is.
                var receiver = method.IsStatic ? null : type.Awaits != null ? Consumed : type.Shape == TypeShape.Class && !name.StartsWith("to_", StringComparison.Ordinal) ? Exclusive : Shared;
                yield return Method(type, method, name, receiver);
            }
        }

        /// <summary>A method as a function of the type, or of its module or its trait.</summary>
        private Function Method(ProductType type, ProductMethod method, string name, Code? receiver)
        {
            var inputs = method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.In).ToArray();
            var outputs = method.Parameters.Where(parameter => parameter.Direction == ParameterDirection.Out).Select(parameter => Type(parameter.Type, Passing.Owned)).ToArray();
            var isAsync = method.Returns is AsyncRef;
            var value = method.Returns is AsyncRef async ? async.Value : method.Returns;
            var returnsOwn = value is DeclaredRef returned && returned.Component == product.Name && returned.ToString() == Own(type).ToString() && type.Shape != TypeShape.Module;
            var returns = !returnsOwn ? value is { } other ? Type(other, Passing.Owned) : null
                // A method of an object that returns the object's type is made to be chained.
                : type.Shape == TypeShape.Class && receiver == Exclusive ? Code.Of($"&mut Self") : Self;
            if (outputs.Length > 0)
                returns = value is BasicRef { Type: BasicType.Bool } && outputs.Length == 1 ? Code.Of($"{Std("Option")}<{outputs[0]}>")
                    : Code.Of($"({List([.. returns is { } first ? [first] : Array.Empty<Code>(), .. outputs])})");
            var passing = returnsOwn && method.IsStatic ? Passing.Owned : Passing.Borrowed;
            var keeps = ReturnsPending(method);
            return new(name, Generic(method.TypeParameters, method.Where, keeps), receiver,
                [.. inputs.Select(parameter => (Snake(parameter.Name), Argument(parameter.Type, passing, false, parameter.HasDefault, keeps)))], returns)
            {
                Operation = method.Operation,
                IsAsync = isAsync
            };
        }

        /// <summary>The functions that a trait asks for. A trait object must be able to call them, so a callback is an object too.</summary>
        private List<Function> Contract(ProductType type, IEnumerable<ProductProperty> properties, IEnumerable<ProductMethod> methods)
        {
            var functions = new List<Function>();
            foreach (var property in properties)
            {
                var name = Snake(property.Name);
                functions.Add(new(name, Code.Empty, Shared, [], Type(property.Type, Passing.Viewed)));
                if (property.Access == PropertyAccess.Write)
                    functions.Add(new($"set_{name}", Code.Empty, Exclusive, [(name, Argument(property.Type, Passing.Borrowed, true, false))], null));
            }
            foreach (var (method, name) in Overloads(methods, []))
            {
                var value = method.Returns is AsyncRef async ? async.Value : method.Returns;
                functions.Add(new(name, Code.Empty, Exclusive, [.. method.Parameters.Select(parameter => (Snake(parameter.Name), Argument(parameter.Type, Passing.Borrowed, true, parameter.HasDefault)))],
                    value is { } returns ? Type(returns, Passing.Owned) : null) { IsAsync = method.Returns is AsyncRef });
            }
            Unique(functions.Select(function => function.Name), $"{type.Name} has two functions named");
            return functions;
        }

        /// <summary>What a trait's function does for a type: it calls the type's own function, or reads the type's field.</summary>
        private Code Delegation(ProductType type, DeclaredRef contract, Function member, Function[] own)
        {
            if (own.SingleOrDefault(function => function.Name == member.Name) is { } function)
                return function.Returns?.Text == member.Returns?.Text && function.Parameters.Count == member.Parameters.Count && function.IsAsync == member.IsAsync
                    ? Code.Of($"Self::{Identifier(member.Name)}({List(member.Parameters.Select(parameter => Identifier(parameter.Name)).Prepend(Code.Of($"self")))}){(member.IsAsync ? Code.Of($".await") : Code.Empty)}")
                    : throw Refused($"{type.Name} and {contract.Name} do not agree on {member.Name}");
            if (member.Receiver != Shared || type.Fields.SingleOrDefault(field => Snake(field.Name) == member.Name) is not { } field)
                throw Refused($"{type.Name} has no public member for {member.Name} of {contract.Name}");
            var read = Code.Of($"self.{Identifier(member.Name)}");
            var value = field.Type is OptionalRef optional ? optional.Value : field.Type;
            if (IsCopy(value)) return read;
            if (field.Type is OptionalRef)
                return value is BasicRef or ListRef || IsTrait(value) || IsBoxed(type, value) ? Code.Of($"{read}.as_deref()") : Code.Of($"{read}.as_ref()");
            return IsTrait(value) ? Code.Of($"&*{read}") : Code.Of($"&{read}");
        }

        private static IEnumerable<(ProductMethod Method, string Name)> Overloads(IEnumerable<ProductMethod> methods, HashSet<string> used) =>
            Named(methods, method => Snake(method.Name), method => method.Parameters, used);

        /// <summary>The first item with a name keeps it. The next ones add their parameters: find, then find_with_key_and_order.</summary>
        private static IEnumerable<(T Item, string Name)> Named<T>(IEnumerable<T> items, Func<T, string> name, Func<T, IReadOnlyList<Parameter>> parameters, HashSet<string> used, string? prefix = null)
        {
            foreach (var item in items)
            {
                var chosen = used.Add(name(item)) ? name(item)
                    : $"{prefix ?? $"{name(item)}_with"}_{string.Join("_and_", parameters(item).Select(parameter => Snake(parameter.Name)))}".TrimEnd('_');
                used.Add(chosen);
                yield return (item, chosen);
            }
        }

        private IReadOnlyList<(string, Code)> Parameters(IEnumerable<Parameter> parameters, Passing passing, bool keeps = false) =>
            [.. parameters.Select(parameter => (Snake(parameter.Name), Argument(parameter.Type, passing, false, parameter.HasDefault, keeps)))];

        /// <summary>
        /// The type of a parameter. A function that does not keep a callback, a sequence or async work takes any value that
        /// gives it, but a trait object needs objects. A parameter that can be left out is an Option.
        /// </summary>
        /// <param name="keeps">
        /// The function keeps the callback or the async work beyond its call, in the pending value that it returns, so they
        /// own what they use: they are 'static.
        /// </param>
        private Code Argument(TypeRef type, Passing passing, bool inTrait, bool hasDefault, bool keeps = false)
        {
            var kept = keeps ? Code.Of($" + 'static") : Code.Empty;
            var argument = type switch
            {
                CallbackRef { Returns: AsyncRef async } callback when passing != Passing.Owned && !inTrait =>
                    Code.Of($"impl AsyncFnMut({List(callback.Parameters.Select(parameter => Type(parameter, Passing.Owned)))}){(async.Value is { } value ? Code.Of($" -> {Type(value, Passing.Owned)}") : Code.Empty)}{kept}"),
                CallbackRef callback when passing != Passing.Owned => inTrait ? Code.Of($"&mut dyn {Callback(callback)}") : Code.Of($"impl {Callback(callback)}{kept}"),
                // Clippy finds a boxed closure too complex for a parameter.
                EqualityRef equality when !inTrait => Code.Of($"impl Fn(&{Type(equality.Item, Passing.Owned)}, &{Type(equality.Item, Passing.Owned)}) -> bool{kept}"),
                SequenceRef sequence when passing != Passing.Owned && !inTrait => Code.Of($"impl IntoIterator<Item = {Type(sequence.Item, Passing.Owned)}>"),
                AsyncRef async when !inTrait => Code.Of($"impl Future<Output = {(async.Value is { } value ? Type(value, Passing.Owned) : Code.Of($"()"))}>{kept}"),
                _ => Type(type, passing)
            };
            return hasDefault && type is not OptionalRef ? Code.Of($"{Std("Option")}<{argument}>") : argument;
        }

        private static Code Implementation(Function function, bool isPublic)
        {
            var operation = function.Operation == null ? Code.Empty : Code.Of($"/// {RustLanguage.Instance.Comment(function.Operation)}\n");
            Code[] body = function.Body is { } written ? [function.Returns == null ? Code.Of($"{written};") : written]
                // Clippy refuses a parameter that nothing reads, and a future that is let go without being awaited.
                : [.. function.Parameters.Select(parameter => parameter.Type.Text.StartsWith("impl Future", StringComparison.Ordinal)
                        ? Code.Of($"drop({Identifier(parameter.Name)});") : Code.Of($"let _ = {Identifier(parameter.Name)};")),
                    Code.Of($"todo!({(function.Operation == null ? Code.Empty : RustLanguage.Instance.Literal(function.Operation))})")];
            return Code.Of($$"""
                {{operation}}{{Signature(function, Code.Of($" {{"), isPublic)}}
                {{Lines(body.Select(line => Code.Of($"    {line}")))}}
                }
                """);
        }

        /// <summary>A signature on one line when rustfmt keeps it there, at one level of indentation, or with one parameter per line.</summary>
        private static Code Signature(Function function, Code end, bool isPublic = false)
        {
            var head = Code.Of($"{(isPublic ? Code.Of($"pub ") : Code.Empty)}{(function.IsAsync ? Code.Of($"async ") : Code.Empty)}fn {Identifier(function.Name)}{function.Generic}");
            var parameters = function.Parameters.Select(parameter => Code.Of($"{Identifier(parameter.Name)}: {parameter.Type}"));
            Code[] all = [.. function.Receiver is { } receiver ? parameters.Prepend(receiver) : parameters];
            var tail = Code.Of($"{(function.Returns is { } returns ? Code.Of($" -> {returns}") : Code.Empty)}{end}");
            var line = Code.Of($"{head}({List(all)}){tail}");
            return all.Length == 0 || line.Text.Length + 4 <= RustLanguage.Width ? line
                : Code.Of($"{head}(\n{Lines(all.Select(parameter => Code.Of($"    {parameter},")))}\n){tail}");
        }

        // ---- References to types ----

        private Code Type(TypeRef type, Passing passing) => type switch
        {
            BasicRef { Type: BasicType.Text } => passing == Passing.Owned ? Std("String") : Code.Of($"&str"),
            BasicRef { Type: BasicType.Bool } => Code.Of($"bool"),
            BasicRef { Type: BasicType.Int32 } => Code.Of($"i32"),
            BasicRef { Type: BasicType.Int64 } => Code.Of($"i64"),
            BasicRef { Type: BasicType.Float64 } => Code.Of($"f64"),
            ParameterRef parameter => passing == Passing.Viewed ? Code.Of($"&{Identifier(parameter.Name)}") : Identifier(parameter.Name),
            ListRef list => passing == Passing.Owned ? Code.Of($"{Std("Vec")}<{Type(list.Item, Passing.Owned)}>") : Code.Of($"&[{Type(list.Item, Passing.Owned)}]"),
            // A list that the receiver changes, and a sequence, are given whole.
            MutableListRef or SequenceRef => passing == Passing.Viewed ? Code.Of($"&[{Type(Item(type), Passing.Owned)}]") : Code.Of($"{Std("Vec")}<{Type(Item(type), Passing.Owned)}>"),
            ArrayRef array => passing switch
            {
                Passing.Owned => Code.Of($"{Std("Vec")}<{Type(array.Item, Passing.Owned)}>"),
                Passing.Borrowed => Code.Of($"&mut [{Type(array.Item, Passing.Owned)}]"),
                _ => Code.Of($"&[{Type(array.Item, Passing.Owned)}]")
            },
            IteratorRef iterator => Code.Of($"std::vec::IntoIter<{Type(iterator.Item, Passing.Owned)}>"),
            MapRef map => Code.Of($"{(passing == Passing.Owned ? Code.Empty : Code.Of($"&"))}std::collections::HashMap<{Type(map.Key, Passing.Owned)}, {Type(map.Value, Passing.Owned)}>"),
            EqualityRef equality => passing == Passing.Owned ? Code.Of($"{Std("Box")}<dyn Fn(&{Type(equality.Item, Passing.Owned)}, &{Type(equality.Item, Passing.Owned)}) -> bool>")
                : Code.Of($"&dyn Fn(&{Type(equality.Item, Passing.Owned)}, &{Type(equality.Item, Passing.Owned)}) -> bool"),
            TupleRef tuple => Code.Of($"({List(tuple.Items.Select(item => Type(item, Passing.Owned)))})"),
            AsyncRef async => Code.Of($"std::pin::Pin<{Std("Box")}<dyn Future<Output = {(async.Value is { } value ? Type(value, Passing.Owned) : Code.Of($"()"))}>>>"),
            CancellationRef => Code.Of($"{(passing == Passing.Owned ? Code.Empty : Code.Of($"&"))}tokio_util::sync::CancellationToken"),
            AnyRef => passing == Passing.Owned ? Code.Of($"{Std("Box")}<dyn std::any::Any>") : Code.Of($"&dyn std::any::Any"),
            // A type by its full name, from std::any::type_name: a TypeId has no name to show.
            TypeInfoRef => Code.Of($"&'static str"),
            ErrorRef => passing == Passing.Owned ? Code.Of($"{Std("Box")}<dyn std::error::Error>") : Code.Of($"&dyn std::error::Error"),
            OptionalRef optional => Code.Of($"{Std("Option")}<{Type(optional.Value, passing)}>"),
            CallbackRef callback => Code.Of($"{Std("Box")}<dyn {Callback(callback)}>"),
            DeclaredRef declared when Declaration(declared) is { } abstracted && IsAbstract(abstracted) =>
                throw Refused($"{current.Name} uses the abstract {declared.Name} as a value, and Rust only uses its trait as a bound"),
            DeclaredRef declared when IsTrait(declared) => passing == Passing.Owned ? Code.Of($"{Std("Box")}<dyn {Path(declared)}>") : Code.Of($"&dyn {Path(declared)}"),
            DeclaredRef declared => passing == Passing.Owned || IsCopy(declared) ? Path(declared) : Code.Of($"&{Path(declared)}"),
            _ => throw Refused($"{type} has no Rust type")
        };

        private static TypeRef Item(TypeRef type) => type switch { MutableListRef list => list.Item, SequenceRef sequence => sequence.Item, _ => type };

        private Code Callback(CallbackRef callback)
        {
            var call = Code.Of($"FnMut({List(callback.Parameters.Select(parameter => Type(parameter, Passing.Owned)))})");
            return callback.Returns is { } returns ? Code.Of($"{call} -> {Type(returns, Passing.Owned)}") : call;
        }

        /// <summary>The type of a field. A value that can hold another one of its own type needs a box, or it would have no size.</summary>
        private Code Field(ProductType owner, TypeRef type) =>
            type is OptionalRef optional ? Code.Of($"{Std("Option")}<{Field(owner, optional.Value)}>")
                : IsBoxed(owner, type) ? Code.Of($"{Std("Box")}<{Type(type, Passing.Owned)}>") : Type(type, Passing.Owned);

        /// <summary>The name of a type with its arguments, which the file then imports unless two types share the name.</summary>
        private Code Path(DeclaredRef type)
        {
            var name = Identifier(type.Name);
            if (type.Component == product.Name)
            {
                if (type.Name != current.Name) imports.Add($"crate::{type.Name}");
            }
            else if (ambiguous.Contains(type.Name)) name = Code.Of($"{Identifier(Crate(type.Component))}::{name}");
            else imports.Add($"{Crate(type.Component)}::{type.Name}");
            return type.Arguments.Count == 0 ? name : Code.Of($"{name}<{List(type.Arguments.Select(argument => Type(argument, Passing.Owned)))}>");
        }

        private static Code Import(string path)
        {
            var parts = path.Split("::");
            return Code.Of($"{(parts[0] == "crate" ? Code.Of($"crate") : Identifier(parts[0]))}::{Identifier(parts[1])}");
        }

        /// <summary>A name that every Rust file knows, or its full path when the product uses the same name.</summary>
        private Code Std(string name) => !taken.Contains(name) ? Identifier(name) : name switch
        {
            "Box" => Code.Of($"std::boxed::Box"),
            "Clone" => Code.Of($"std::clone::Clone"),
            "Default" => Code.Of($"std::default::Default"),
            "Option" => Code.Of($"std::option::Option"),
            "String" => Code.Of($"std::string::String"),
            "Vec" => Code.Of($"std::vec::Vec"),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null)
        };

        /// <summary>The type parameters, with their bounds when the constraints are given: every one is Clone.</summary>
        /// <param name="isStatic">The values of the parameters are kept in a pending value, so they own what they hold.</param>
        private Code Generic(IReadOnlyList<string> parameters, IReadOnlyList<Constraint>? where = null, bool isStatic = false) => parameters.Count == 0 ? Code.Empty
            : Code.Of($"<{List(parameters.Select(parameter => where == null ? Identifier(parameter) : Code.Of($"{Identifier(parameter)}: {Bounds(where.FirstOrDefault(constraint => constraint.Parameter == parameter), isStatic)}")))}>");

        private Code Bounds(Constraint? constraint, bool isStatic = false)
        {
            Code[] bounds =
            [
                Std("Clone"),
                .. constraint?.IsConstructible == true ? [Std("Default")] : Array.Empty<Code>(),
                .. (constraint?.Bounds ?? []).Select(bound => bound switch
                {
                    ErrorRef => Code.Of($"std::error::Error"),
                    DeclaredRef declared when IsTrait(declared) || Declaration(declared) is { } parent && IsAbstract(parent) => Path(declared),
                    _ => throw Refused($"{current.Name} constrains {constraint!.Parameter} to {bound}, which is not a trait in Rust")
                }),
                .. isStatic ? [Code.Of($"'static")] : Array.Empty<Code>()
            ];
            return Code.Join(Code.Of($" + "), bounds);
        }

        private static Code Phantom(IReadOnlyList<string> parameters) =>
            parameters.Count == 1 ? Identifier(parameters[0]) : Code.Of($"({List(parameters.Select(Identifier))})");

        // ---- What the model says about a type ----

        /// <summary>Whether a method returns a pending value, which keeps what it is given until it is awaited.</summary>
        private bool ReturnsPending(ProductMethod method) =>
            Declaration(method.Returns is AsyncRef async ? async.Value ?? new AnyRef() : method.Returns ?? new AnyRef())?.Awaits != null;

        /// <summary>Whether a type keeps values in pending ones: it is pending, or a method of it returns a pending value.</summary>
        private bool Keeps(ProductType type) => type.Awaits != null || type.Methods.Any(ReturnsPending);

        private ProductType? Declaration(TypeRef type) => type is DeclaredRef declared && declared.Component == product.Name ? types.GetValueOrDefault(declared.Name) : null;

        private DeclaredRef Own(ProductType type) => Lowering.Own(product.Name, type);

        private static bool IsAbstract(ProductType type) => type.IsAbstract && type.Shape is TypeShape.Class or TypeShape.Record;

        private static string State(ProductType type) => $"{type.Name}State";

        /// <summary>
        /// Whether an abstract class gets a state struct. One that extends another abstract class of the product has that
        /// class's state through its supertrait: it needs one of its own only for its static functions.
        /// </summary>
        private static bool HasState(ProductModel product, ProductType type) =>
            IsAbstract(type) && (type.Methods.Any(method => method.IsStatic)
                || !(type.Base is DeclaredRef extended && extended.Component == product.Name
                    && product.Types.Any(other => other.Name == extended.Name && IsAbstract(other))));

        private ProductType[] Members(ProductType type) => [.. product.Types.Where(member => member.Implements.Any(contract => Declaration(contract) == type))];

        /// <summary>Whether an interface only names its members. The product declares them all, so the list is closed.</summary>
        private bool IsFamily(ProductType type) => type is { Shape: TypeShape.Interface, Properties.Count: 0, Methods.Count: 0, TypeParameters.Count: 0 } &&
            Members(type) is { Length: > 0 } members && members.All(member => member.TypeParameters.Count == 0);

        private bool IsTrait(TypeRef type) => Declaration(type) is { Shape: TypeShape.Interface } declaration && !IsFamily(declaration);

        private bool IsCopy(TypeRef type) => type is BasicRef { Type: not BasicType.Text } or TypeInfoRef || Declaration(type) is { Shape: TypeShape.Enum };

        /// <summary>The supertraits of an abstract class's trait: its interfaces, and the abstract class that it extends.</summary>
        private IEnumerable<DeclaredRef> Supertraits(ProductType type) =>
            type.Implements.OfType<DeclaredRef>().Where(IsTrait).Concat(type.Base is DeclaredRef extended && Declaration(extended) is { } parent && IsAbstract(parent) ? [extended] : []);

        /// <summary>The names of the functions that the supertraits of an abstract class's trait declare, with those of theirs.</summary>
        private HashSet<string> Inherited(ProductType type)
        {
            var names = new HashSet<string>();
            void Add(ProductType parent)
            {
                foreach (var property in parent.Properties) names.Add(Snake(property.Name));
                foreach (var method in parent.Methods) names.Add(Snake(method.Name));
                foreach (var next in parent.Implements.OfType<DeclaredRef>().Select(Declaration).OfType<ProductType>()) Add(next);
                if (parent.Base is DeclaredRef extended && Declaration(extended) is { } grand) Add(grand);
            }
            foreach (var parent in Supertraits(type).Select(Declaration).OfType<ProductType>()) Add(parent);
            return names;
        }

        /// <summary>The traits that a type implements, with those that they inherit, and the arguments that the type gives them.</summary>
        private List<DeclaredRef> Contracts(ProductType type)
        {
            var found = new List<DeclaredRef>();
            void Add(DeclaredRef contract)
            {
                if (contract.Component != product.Name) throw Refused($"{type.Name} implements {contract}, an interface of {contract.Component}");
                var definition = types[contract.Name];
                if (IsTrait(contract) && found.All(known => known.ToString() != contract.ToString())) found.Add(contract);
                foreach (var parent in definition.Implements.OfType<DeclaredRef>()) Add((DeclaredRef)Lowering.Substitute(parent, Arguments(contract, definition)));
            }
            foreach (var contract in type.Implements.OfType<DeclaredRef>()) Add(contract);
            return found;
        }

        private static Dictionary<string, TypeRef> Arguments(DeclaredRef type, ProductType definition) =>
            definition.TypeParameters.Zip(type.Arguments).ToDictionary(pair => pair.First, pair => pair.Second);

        private bool IsBoxed(ProductType owner, TypeRef type) => Declaration(type) is { } target && !IsTrait(type) && Holds(target, owner, []);

        // A list keeps its items elsewhere, so it ends the search, as a trait object does.
        private bool Holds(ProductType type, ProductType target, HashSet<string> seen)
        {
            if (type == target) return true;
            if (!seen.Add(type.Name)) return false;
            var parts = IsFamily(type) ? Members(type)
                : type.Fields.Select(field => Declaration(field.Type is OptionalRef optional ? optional.Value : field.Type)).OfType<ProductType>();
            return parts.Any(part => Holds(part, target, seen));
        }

        private Derives Level(ProductType type, HashSet<string> seen) => !seen.Add(type.Name) ? Derives.Value : type.Shape switch
        {
            TypeShape.Enum => Derives.Value,
            TypeShape.Class => Derives.Debug,
            TypeShape.Record => type.Fields.Select(field => Level(field.Type, seen)).Append(Derives.Value).Min(),
            _ => IsFamily(type) ? Members(type).Min(member => Level(member, seen)) : Derives.Nothing
        };

        private Derives Level(TypeRef type, HashSet<string> seen) => type.All().Min(part => part switch
        {
            CallbackRef or AsyncRef or EqualityRef => Derives.Nothing,
            ErrorRef or AnyRef or CancellationRef => Derives.Debug,
            _ => Declaration(part) is { } declaration ? Level(declaration, seen) : Derives.Value
        });

        private static Code Derive(Derives level) => level switch
        {
            Derives.Value => Code.Of($"#[derive(Debug, Clone, PartialEq)]\n"),
            Derives.Debug => Code.Of($"#[derive(Debug)]\n"),
            _ => Code.Empty
        };

        // ---- Text ----

        /// <summary>
        /// The head of an item and its opening brace. The bounds stay in the generics while the line fits. Otherwise they go to a
        /// where clause, which rustfmt keeps as written, whereas it would break the line at places of its own.
        /// </summary>
        private Code Opening(Code before, IReadOnlyList<string> parameters, IReadOnlyList<Constraint> where, Code after, bool isStatic = false)
        {
            var line = Code.Of($"{before}{Generic(parameters, where, isStatic)}{after} {{");
            if (line.Text.Length <= RustLanguage.Width) return line;
            var head = Code.Of($"{before}{Generic(parameters)}{after}");
            // The supertraits of a trait that do not fit after its name go on a line of their own.
            if (head.Text.Length > RustLanguage.Width && after.Text.StartsWith(": ", StringComparison.Ordinal))
                head = Code.Of($"{before}{Generic(parameters)}:\n    {Code.Escaped(after.Text[2..])}");
            if (parameters.Count == 0) return Code.Of($"{head}\n{{");
            var clauses = parameters.Select(parameter => Code.Of($"    {Identifier(parameter)}: {Bounds(where.FirstOrDefault(constraint => constraint.Parameter == parameter), isStatic)},"));
            return Code.Of($"{head}\nwhere\n{Lines(clauses)}\n{{");
        }

        /// <summary>An item with no members, after its opening.</summary>
        private static Code Closed(Code opening) => opening.Text.EndsWith("\n{", StringComparison.Ordinal) ? Code.Of($"{opening}\n}}") : Code.Of($"{opening}}}");

        private static Code Parents(Code[] parents) => parents.Length == 0 ? Code.Empty : Code.Of($": {Code.Join(Code.Of($" + "), parents)}");

        private static Code Block(Code opening, IEnumerable<Code> members, Code separator)
        {
            var all = members.ToArray();
            // An empty block closes on the line of its brace, or on the next line after a where clause, as rustfmt does.
            if (all.Length == 0)
                return opening.Text.EndsWith("\n{", StringComparison.Ordinal) ? Code.Of($"{opening}\n}}") : Code.Of($"{opening}}}");
            return Code.Of($$"""
                {{opening}}
                {{Code.Join(separator, all.Select(Indent))}}
                }
                """);
        }

        private static Code Indent(Code code) => Code.Of($"    {Code.Join(Code.Of($"\n    "), code.Lines())}");

        private static Code Lines(IEnumerable<Code> lines) => Code.Join(Code.Of($"\n"), lines);

        private static Code List(IEnumerable<Code> items) => Code.Join(Code.Of($", "), items);

        private static Code Identifier(string name) => RustLanguage.Instance.Identifier(name);

        private static void Unique(IEnumerable<string> names, string problem)
        {
            if (names.GroupBy(name => name).FirstOrDefault(same => same.Count() > 1) is { } twice) throw Refused($"{problem} {twice.Key}");
        }

        private static ArgumentException Refused(string reason) => new($"The product cannot be written in Rust: {reason}.");
    }
}
