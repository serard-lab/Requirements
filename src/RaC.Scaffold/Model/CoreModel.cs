namespace RaC.Scaffold.Model;

/// <summary>
/// The constructs that every transformer projected before the model grew to the FrenchExDev libraries: enumerations,
/// interfaces, sealed records and classes, and members of the basic types, lists, callbacks and optional values. A
/// transformer that projects only these refuses a product with anything else, instead of dropping it.
/// </summary>
public static class CoreModel
{
    /// <summary>What a product has beyond the core constructs, as sentences; none when it has only those.</summary>
    public static IReadOnlyList<string> Beyond(ProductModel product)
    {
        var found = new List<string>();
        foreach (var type in product.Types)
        {
            if (type.Shape is TypeShape.Module or TypeShape.Annotation) found.Add($"{type.Name} is a {type.Shape.ToString().ToLowerInvariant()}");
            if (type.Awaits != null) found.Add($"{type.Name} awaits {type.Awaits}");
            if (type.Base != null) found.Add($"{type.Name} extends {type.Base}");
            if (type.IsOpen || type.IsAbstract) found.Add($"{type.Name} can be extended");
            if (type.Where.Count > 0) found.Add($"{type.Name} constrains its type parameters");
            foreach (var property in type.Properties)
                if (property.Index.Count > 0 || property.Visibility != Visibility.Public || property.Inheritance != Inheritance.None)
                    found.Add($"{type.Name}.{property.Name} is an indexer, protected or overridable");
            foreach (var method in type.Methods)
                if (method.Where.Count > 0 || method.Visibility != Visibility.Public || method.Inheritance != Inheritance.None || method.IsExtension || method.Through != null ||
                    method.Parameters.Any(parameter => parameter.HasDefault || parameter.Direction != ParameterDirection.In))
                    found.Add($"{type.Name}.{method.Name} is constrained, protected, overridable or an extension, or has a default or an out parameter");
        }
        var kinds = product.Types.SelectMany(type => type.Mentions()).SelectMany(type => type.All())
            .Where(type => type is not (BasicRef or ParameterRef or DeclaredRef or ListRef or CallbackRef or OptionalRef))
            .Select(type => type.GetType().Name).Distinct().Order(StringComparer.Ordinal);
        found.AddRange(kinds.Select(kind => $"a member uses a {kind}"));
        return found;
    }

    /// <exception cref="ArgumentException">The product has something beyond the core constructs.</exception>
    public static void Require(ProductModel product, string language)
    {
        var beyond = Beyond(product);
        if (beyond.Count > 0)
            throw new ArgumentException($"The product cannot be written in {language} yet: {string.Join("; ", beyond.Distinct())}.", nameof(product));
    }
}
