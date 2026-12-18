using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PHP;

/// <summary>The names that every PHP template derives from the model, so that they agree with each other.</summary>
public sealed class PhpWorkspace(ScaffoldModel model, PhpVersion version)
{
    public ScaffoldModel Model => model;
    public PhpVersion Version => version;

    /// <summary>The specification ID in kebab case, such as result. It names the Composer packages.</summary>
    public string Name { get; } = Naming.Kebab(model.Id);

    /// <summary>The specification ID in Pascal case, such as Result. It begins every namespace.</summary>
    public string Namespace { get; } = Naming.Pascal(model.Id);

    /// <summary>The root package. It takes the name of the specification, unless a product package already has it.</summary>
    public string RootPackage => Product == null ? $"{PhpTransformer.Vendor}/{Name}" : $"{PhpTransformer.Vendor}/{Name}-workspace";

    /// <summary>The product's package, or null when the model has only criteria.</summary>
    public PhpProduct? Product { get; } = model.Product == null ? null : Distinct(new(model.Product), Naming.Kebab(model.Id));

    private static PhpProduct Distinct(PhpProduct product, string name) =>
        product.Folder != $"packages/{name}-requirements" ? product
            : throw new ArgumentException($"The package of {product.Model.Name} would be the one of the requirements.", nameof(product));

    public string RequirementsPackage => $"rac-local/{Name}-requirements";
    public string RequirementsFolder => $"packages/{Name}-requirements";
    public string RequirementsNamespace => $@"{Namespace}\Requirements";
    public string TestsNamespace => $@"{Namespace}\Tests";
    public string AcceptanceNamespace => $@"{TestsNamespace}\Acceptance";

    /// <summary>The test class of a criterion, such as AcMap001Test.</summary>
    public static string TestClass(AcceptanceCriterion criterion) => Naming.Pascal(criterion.LocalId) + "Test";

    /// <summary>The Containerfile of a runtime's image, such as toolchains/php-8.5.Containerfile.</summary>
    public static string Containerfile(PhpRuntime runtime) => $"toolchains/php-{runtime.Version}.Containerfile";
}

/// <summary>The package of a product, such as rac-local/result for Result, with the packages of the products it uses.</summary>
public sealed class PhpProduct(ProductModel model)
{
    public ProductModel Model => model;
    public string Package { get; } = $"{PhpTransformer.Vendor}/{PhpTransformer.Package(model.Name)}";
    public string Folder { get; } = $"packages/{PhpTransformer.Package(model.Name)}";

    /// <summary>The namespace of the product's classes, such as Result.</summary>
    public string Namespace { get; } = PhpTransformer.Namespace(model.Name);

    /// <summary>
    /// The packages of the other products that this one uses, in the order of their names, with their versions. rac copies
    /// the local registry to .rac/registry before each run, and the root composer.json takes them from there.
    /// </summary>
    public IReadOnlyList<(string Package, string Version)> Dependencies { get; } = [.. model.Dependencies.Select(component =>
    {
        var version = model.DependencyVersions.GetValueOrDefault(component) ?? throw new ArgumentException($"{model.Name} uses {component}, whose version is unknown.", nameof(model));
        return ($"{PhpTransformer.Vendor}/{PhpTransformer.Package(component)}", version);
    })];
}

/// <summary>A PHP profile: one PHP version and one test framework.</summary>
public abstract class PhpProfile : Profile<PhpWorkspace>
{
    public abstract override PhpVersion Version { get; }

    public override bool WritesProduct => true;

    protected override PhpWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of PHP files, with the language's escaping at hand.</summary>
public abstract class PhpTemplate : FileTemplate<PhpWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => PhpLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => PhpLanguage.Instance.Identifier(text);

    /// <summary>A namespace, such as Result\Tests: each part is a name.</summary>
    protected static Code Namespace(string text) => Code.Join(Code.Of($"\\"), text.Split('\\').Select(Identifier));
}
