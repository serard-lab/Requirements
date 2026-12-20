using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PowerShell;

/// <summary>The names that every PowerShell template derives from the model, so that they agree with each other.</summary>
public sealed class PowerShellWorkspace(ScaffoldModel model, PowerShellVersion version) : PackWorkspace<PowerShellVersion>(model, version)
{
    public override string Target => "powershell";
    public override IReadOnlyList<Runtime> Runtimes => Version.Runtimes;
    public override IReadOnlyList<string> Published => Product == null ? [] : [Product.Module];

    /// <summary>The specification ID in Pascal case, such as Result. It names the catalogue.</summary>
    public string Name { get; } = Naming.Pascal(model.Id);

    /// <summary>The product's module, or null when the model has only criteria.</summary>
    public PowerShellProduct? Product { get; } = model.Product == null ? null : new(model.Product);

    /// <summary>The catalogue, such as requirements/Result.Requirements.g.psd1.</summary>
    public string Catalogue => $"requirements/{Name}.Requirements.g.psd1";

    /// <summary>
    /// The test file of a criterion, such as tests/AC-MAP-001.Tests.ps1. Pester runs the files whose names end with
    /// .Tests.ps1, and the ID as it is keeps two criteria apart.
    /// </summary>
    public static string TestFile(AcceptanceCriterion criterion) => $"tests/{Naming.FileName(criterion.LocalId)}.Tests.ps1";
}

/// <summary>
/// The module of a product, such as modules/Result for Result, with the modules of the products it uses. Its C# types go
/// to the assembly Result.PowerShell, which references the assemblies of those modules.
/// </summary>
public sealed class PowerShellProduct(ProductModel model)
{
    public ProductModel Model => model;

    /// <summary>The module's name, such as Result, which names its folder, its manifest and its scripts.</summary>
    public string Module { get; } = PowerShellTransformer.Module(model.Name);

    public string Folder => $"modules/{Module}";

    /// <summary>The assembly of the module's C# types, which is also their namespace, such as Result.PowerShell.</summary>
    public string Assembly { get; } = PowerShellTransformer.Namespace(model.Name);

    /// <summary>
    /// The modules of the other products that this one uses, in the order of their names, with their versions and their
    /// assemblies. rac copies the local registry to .rac/registry before each run, and build.ps1 puts it in PSModulePath.
    /// </summary>
    public IReadOnlyList<(string Module, string Version, string Assembly)> Dependencies { get; } = [.. model.Dependencies.Select(component =>
    {
        var version = model.DependencyVersions.GetValueOrDefault(component) ?? throw new ArgumentException($"{model.Name} uses {component}, whose version is unknown.", nameof(model));
        return (PowerShellTransformer.Module(component), version, PowerShellTransformer.Namespace(component));
    })];
}

/// <summary>A PowerShell profile: one PowerShell version and one test framework.</summary>
public abstract class PowerShellProfile : Profile<PowerShellWorkspace>
{
    public abstract override PowerShellVersion Version { get; }

    public override bool WritesProduct => true;

    protected override PowerShellWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of PowerShell files, with the language's escaping at hand.</summary>
public abstract class PowerShellTemplate : FileTemplate<PowerShellWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => PowerShellLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => PowerShellLanguage.Instance.Identifier(text);
}
