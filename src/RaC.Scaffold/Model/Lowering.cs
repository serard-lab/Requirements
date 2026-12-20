namespace RaC.Scaffold.Model;

/// <summary>
/// Rewrites the constructs of a model that only C# has into constructs that every other language has. Each transformer
/// other than C#'s projects the lowered model.
/// </summary>
public static class Lowering
{
    /// <summary>
    /// Moves each extension of a module to the class or record that it extends, as a method of that type, and adds a
    /// pending type for the extensions of an async value: an extension of async&lt;X&gt; becomes a method of PendingX,
    /// which holds the async X and gives it when awaited. An extension that returns async&lt;X&gt; returns PendingX
    /// instead, so that the calls chain. A module left without functions goes away.
    /// </summary>
    /// <exception cref="ArgumentException">An extension extends something else than a type of the product, with its type parameters.</exception>
    public static ProductModel Extensions(ProductModel product)
    {
        var types = product.Types.ToDictionary(type => type.Name);
        var extensions = product.Types.Where(type => type.Shape == TypeShape.Module)
            .SelectMany(module => module.Methods.Where(method => method.IsExtension).Select(method => (Module: module, Method: method)))
            .Select(pair => (pair.Module, pair.Method, Receiver: Receiver(product, types, pair.Module, pair.Method))).ToArray();
        if (extensions.Length == 0) return product;

        var pending = extensions.Where(extension => extension.Receiver.Pending).Select(extension => extension.Receiver.Type.Name).ToHashSet();
        foreach (var name in pending)
            if (types.ContainsKey(Pending(name))) throw Refused(product, $"it declares {Pending(name)}, the name of the pending {name}");

        var moved = extensions.ToLookup(extension => (extension.Receiver.Type.Name, extension.Receiver.Pending),
            extension => Lowered(extension.Method, extension.Receiver.Type, extension.Receiver.Arguments, pending, product.Name));
        var lowered = new List<ProductType>();
        foreach (var type in product.Types)
        {
            if (type.Shape == TypeShape.Module)
            {
                var functions = type.Methods.Where(method => !method.IsExtension).ToArray();
                if (functions.Length > 0) lowered.Add(type with { Methods = functions });
                continue;
            }
            lowered.Add(type with { Methods = [.. type.Methods, .. moved[(type.Name, false)]] });
            if (pending.Contains(type.Name))
                lowered.Add(new(Pending(type.Name), TypeShape.Class)
                {
                    TypeParameters = type.TypeParameters,
                    Where = type.Where,
                    Awaits = Own(product.Name, type),
                    Constructors = [[new("value", new AsyncRef(Own(product.Name, type)))]],
                    Methods = [.. moved[(type.Name, true)]]
                });
        }
        return product with { Types = [.. lowered.OrderBy(type => type.Name, StringComparer.Ordinal)] };
    }

    /// <summary>The name of the type that holds a pending value of a type, such as PendingValidatedResult.</summary>
    public static string Pending(string type) => $"Pending{type}";

    /// <summary>A type of a product with its own type parameters, as its members mention it, and its name in C#.</summary>
    public static DeclaredRef Own(string component, ProductType type) =>
        new(component, type.Name, [.. type.TypeParameters.Select(parameter => new ParameterRef(parameter))]) { CSharpName = type.CSharpName };

    /// <summary>A type with the type parameters that <paramref name="arguments"/> names replaced.</summary>
    public static TypeRef Substitute(TypeRef type, IReadOnlyDictionary<string, TypeRef> arguments) => type switch
    {
        ParameterRef parameter => arguments.GetValueOrDefault(parameter.Name, parameter),
        DeclaredRef declared => declared with { Arguments = [.. declared.Arguments.Select(argument => Substitute(argument, arguments))] },
        ListRef list => new ListRef(Substitute(list.Item, arguments)),
        MutableListRef list => new MutableListRef(Substitute(list.Item, arguments)),
        ArrayRef array => new ArrayRef(Substitute(array.Item, arguments)),
        SequenceRef sequence => new SequenceRef(Substitute(sequence.Item, arguments)),
        IteratorRef iterator => new IteratorRef(Substitute(iterator.Item, arguments)),
        MapRef map => new MapRef(Substitute(map.Key, arguments), Substitute(map.Value, arguments)),
        EqualityRef equality => new EqualityRef(Substitute(equality.Item, arguments)),
        TupleRef tuple => new TupleRef([.. tuple.Items.Select(item => Substitute(item, arguments))]),
        AsyncRef { Value: { } value } => new AsyncRef(Substitute(value, arguments)),
        OptionalRef optional => new OptionalRef(Substitute(optional.Value, arguments)),
        CallbackRef callback => new CallbackRef([.. callback.Parameters.Select(parameter => Substitute(parameter, arguments))],
            callback.Returns == null ? null : Substitute(callback.Returns, arguments)),
        _ => type
    };

    private sealed record Received(ProductType Type, bool Pending, IReadOnlyList<string> Arguments);

    private static Received Receiver(ProductModel product, Dictionary<string, ProductType> types, ProductType module, ProductMethod method)
    {
        var first = method.Parameters.Count > 0 ? method.Parameters[0].Type : null;
        var pending = first is AsyncRef;
        var extended = first is AsyncRef { Value: { } value } ? value : first;
        if (extended is not DeclaredRef declared || declared.Component != product.Name || !types.TryGetValue(declared.Name, out var type) ||
            type.Shape is not (TypeShape.Class or TypeShape.Record))
            throw Refused(product, $"{module.Name}.{method.Name} extends {first?.ToString() ?? "nothing"}, which is not a class or a record of {product.Name}, nor its pending value");
        var arguments = declared.Arguments.Select(argument => (argument as ParameterRef)?.Name).ToArray();
        if (arguments.Any(argument => argument == null || !method.TypeParameters.Contains(argument)) || arguments.Distinct().Count() != arguments.Length)
            throw Refused(product, $"{module.Name}.{method.Name} extends {declared}, whose arguments are not distinct type parameters of the method");
        return new(type, pending, arguments!);
    }

    /// <summary>The method that the type gets: the receiver goes, and the type's own parameters replace those that the receiver gave.</summary>
    private static ProductMethod Lowered(ProductMethod method, ProductType type, IReadOnlyList<string> arguments, HashSet<string> pending, string component)
    {
        var renamed = new Dictionary<string, TypeRef>();
        for (var index = 0; index < arguments.Count; index++) renamed[arguments[index]] = new ParameterRef(type.TypeParameters[index]);
        // A type parameter of the method that keeps its own name must not take one of the type's.
        var own = method.TypeParameters.Where(parameter => !arguments.Contains(parameter)).ToArray();
        var kept = new List<string>();
        foreach (var parameter in own)
        {
            var name = parameter;
            while (type.TypeParameters.Contains(name) || kept.Contains(name)) name += "2";
            kept.Add(name);
            if (name != parameter) renamed[parameter] = new ParameterRef(name);
        }
        TypeRef Rewrite(TypeRef reference)
        {
            var substituted = Substitute(reference, renamed);
            return substituted is AsyncRef { Value: DeclaredRef awaited } && awaited.Component == component && pending.Contains(awaited.Name)
                ? awaited with { Name = Pending(awaited.Name), CSharpName = null } : substituted;
        }
        return method with
        {
            Parameters = [.. method.Parameters.Skip(1).Select(parameter => parameter with { Type = Substitute(parameter.Type, renamed) })],
            Returns = method.Returns == null ? null : Rewrite(method.Returns),
            TypeParameters = kept,
            Where = [.. method.Where.Where(constraint => own.Contains(constraint.Parameter)).Select(constraint => constraint with
            {
                Parameter = ((ParameterRef)renamed.GetValueOrDefault(constraint.Parameter, new ParameterRef(constraint.Parameter))).Name,
                Bounds = [.. constraint.Bounds.Select(bound => Substitute(bound, renamed))]
            })],
            IsStatic = false,
            IsExtension = false
        };
    }

    private static ArgumentException Refused(ProductModel product, string reason) => new($"The extensions of {product.Name} cannot be lowered: {reason}.", nameof(product));
}
