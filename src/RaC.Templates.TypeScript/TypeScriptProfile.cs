using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.TypeScript;

/// <summary>The names that every TypeScript template derives from the model, so that they agree with each other.</summary>
public sealed class TypeScriptWorkspace(ScaffoldModel model, TypeScriptVersion version) : PackWorkspace<TypeScriptVersion>(model, version)
{
    public override string Target => "typescript";

    /// <summary>The Node line of the version, with its image.</summary>
    public override IReadOnlyList<Runtime> Runtimes { get; } = [new(version.Node, version.Image)];

    public override IReadOnlyList<string> Published => Product == null ? [] : [Product.Package];

    /// <summary>The specification ID in kebab case, such as result.</summary>
    public string Name { get; } = Naming.Kebab(model.Id);

    public string RequirementsPackage => $"{TypeScriptTransformer.Scope}/{Name}-requirements";
    public string RequirementsFolder => $"packages/{Name}-requirements";
    public string TestsPackage => $"{TypeScriptTransformer.Scope}/{Name}-tests";
    public string TestsFolder => $"packages/{Name}-tests";

    /// <summary>The product's package, or null when the model has only criteria.</summary>
    public TypeScriptProduct? Product { get; } = model.Product == null ? null : Distinct(new(model.Product), Naming.Kebab(model.Id));

    private static TypeScriptProduct Distinct(TypeScriptProduct product, string name) =>
        product.Folder != $"packages/{name}-requirements" && product.Folder != $"packages/{name}-tests" ? product
            : throw new ArgumentException($"The package of {product.Model.Name} would be the one of the requirements or of the tests.", nameof(product));
}

/// <summary>The package of a product, such as @rac-local/result for Result.</summary>
public sealed class TypeScriptProduct(ProductModel model)
{
    public ProductModel Model => model;
    public string Package { get; } = $"{TypeScriptTransformer.Scope}/{TypeScriptTransformer.Package(model.Name)}";
    public string Folder { get; } = $"packages/{TypeScriptTransformer.Package(model.Name)}";

    /// <summary>
    /// The packages of the other products that this one uses, in the order of their names, with the tarball that rac
    /// publish wrote for each one. rac copies the local registry to .rac/registry before each run.
    /// </summary>
    public IReadOnlyList<(string Package, string Version, string Tarball)> Dependencies { get; } = [.. model.Dependencies.Select(component =>
    {
        var name = TypeScriptTransformer.Package(component);
        var version = model.DependencyVersions.GetValueOrDefault(component) ?? throw new ArgumentException($"{model.Name} uses {component}, whose version is unknown.", nameof(model));
        // npm pack names the tarball after the package, without the @ and with - for the /.
        return ($"{TypeScriptTransformer.Scope}/{name}", version, $".rac/registry/{TypeScriptTransformer.Scope[1..]}-{name}-{version}.tgz");
    })];
}

/// <summary>A TypeScript profile: one TypeScript version and one test framework.</summary>
public abstract class TypeScriptProfile : Profile<TypeScriptWorkspace>
{
    public override bool WritesProduct => true;

    public abstract override TypeScriptVersion Version { get; }

    protected override TypeScriptWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of TypeScript files, with the language's escaping at hand.</summary>
public abstract class TypeScriptTemplate : FileTemplate<TypeScriptWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => TypeScriptLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => TypeScriptLanguage.Instance.Identifier(text);
}
