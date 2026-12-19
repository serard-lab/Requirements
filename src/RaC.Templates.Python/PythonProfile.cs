using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python;

/// <summary>The names that every Python template derives from the model, so that they agree with each other.</summary>
public sealed class PythonWorkspace(ScaffoldModel model, PythonVersion version) : PackWorkspace<PythonVersion>(model, version)
{
    public override string Target => "python";

    /// <summary>The Python line of the version, with its image.</summary>
    public override IReadOnlyList<Runtime> Runtimes { get; } = [new(version.Python, version.Image)];

    public override IReadOnlyList<string> Published => Product == null ? [] : [Product.Distribution];

    /// <summary>The specification ID in kebab case, such as result. It names the distributions.</summary>
    public string Name { get; } = Naming.Kebab(model.Id);

    public string RequirementsDistribution => $"{Name}-requirements";
    public string RequirementsFolder => $"packages/{RequirementsDistribution}";
    /// <summary>The import name of the requirements package, such as result_requirements.</summary>
    public string RequirementsModule => RequirementsDistribution.Replace('-', '_');

    /// <summary>The product's distribution, or null when the model has only criteria.</summary>
    public PythonProduct? Product { get; } = model.Product == null ? null : Distinct(new(model.Product), Naming.Kebab(model.Id));

    private static PythonProduct Distinct(PythonProduct product, string name) => product.Distribution != $"{name}-requirements" ? product
        : throw new ArgumentException($"The distribution of {product.Model.Name} would be the one of the requirements.", nameof(product));

    /// <summary>The test function and its module of a criterion, such as test_ac_map_001.</summary>
    public static string TestName(AcceptanceCriterion criterion) => "test_" + Naming.Kebab(criterion.LocalId).Replace('-', '_');
}

/// <summary>The distribution of a product, such as result for Result, and the module that it installs.</summary>
public sealed class PythonProduct(ProductModel model)
{
    /// <summary>The name of the local registry in the root pyproject.toml.</summary>
    public const string Registry = "rac-local";

    public ProductModel Model => model;
    public string Distribution { get; } = PythonTransformer.Distribution(model.Name);
    public string Module => PythonTransformer.Module(Distribution);
    public string Folder => $"packages/{Distribution}";

    /// <summary>The distributions of the other products that this one uses, in the order of their names.</summary>
    public IReadOnlyList<(string Distribution, string Version)> Dependencies { get; } = [.. model.Dependencies.Select(component => (PythonTransformer.Distribution(component),
        model.DependencyVersions.GetValueOrDefault(component) ?? throw new ArgumentException($"{model.Name} uses {component}, whose version is unknown.", nameof(model))))];
}

/// <summary>A Python profile: one Python version and one test framework.</summary>
public abstract class PythonProfile : Profile<PythonWorkspace>
{
    public override bool WritesProduct => true;

    public abstract override PythonVersion Version { get; }

    protected override PythonWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of Python files, with the language's escaping at hand.</summary>
public abstract class PythonTemplate : FileTemplate<PythonWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => PythonLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => PythonLanguage.Instance.Identifier(text);
}
