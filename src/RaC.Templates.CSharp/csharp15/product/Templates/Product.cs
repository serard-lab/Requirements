using System.Xml.Linq;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Templates.CSharp.CSharp15.MSTest.Templates;

namespace RaC.Templates.CSharp.CSharp15.Product.Templates;

/// <summary>
/// The project of the product, which is also its package. A product that uses another one takes its package at the
/// version that the model binds.
/// </summary>
public class ProductProject : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) =>
        workspace.Product is { } product ? [Xml(CSharpWorkspace.ProjectFile(workspace.ProductProject), Content(product))] : [];

    protected virtual XElement Content(ProductModel product) => new("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
        new XElement("PropertyGroup",
            new XElement("IsPackable", "true"),
            new XElement("Version", product.Version),
            product.Description.Length > 0 ? new XElement("Description", product.Description) : null),
        product.Dependencies.Count > 0
            ? new XElement("ItemGroup", product.Dependencies.Select(dependency => new XElement("PackageReference", new XAttribute("Include", CSharpWorkspace.PackageOf(dependency)))))
            : null);
}

/// <summary>
/// One file per type of the product, as <see cref="CSharpTransformer"/> writes it. A body throws until someone writes it,
/// so RaC creates each file once and leaves it alone.
/// </summary>
public class ProductTypes : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) => workspace.Product is not { } product ? []
        : new CSharpTransformer().Project(product).Select(file => file with { Path = $"{workspace.ProductProject}/{file.Path}" });
}

/// <summary>
/// Directory.Build.targets, with nothing in it. MSBuild imports the nearest one above a project, so without this file a
/// workspace that lies in another repository would take that repository's targets. The workspace's own
/// Directory.Build.props stops the same search for properties.
/// </summary>
public class ProductBuildTargets : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) =>
    [
        Xml("Directory.Build.targets", new XElement("Project",
            new XComment(" MSBuild stops at this file: the workspace builds the same way inside another repository as it does alone. ")))
    ];
}

/// <summary>The solution, with the project of the product first. A model without a product gives the tests alone, as in every pack.</summary>
public class ProductSolutionFile : SolutionFile
{
    protected override IEnumerable<string> Projects(CSharpWorkspace workspace) =>
        workspace.Product == null ? base.Projects(workspace) : [workspace.ProductProject, .. base.Projects(workspace)];
}

/// <summary>The tests project, which also references the product that it tests.</summary>
public class ProductTestsProject : TestsProject
{
    protected override XElement Content(CSharpWorkspace workspace)
    {
        var project = base.Content(workspace);
        if (workspace.Product == null) return project;
        project.Elements("ItemGroup").Last().Add(new XElement("ProjectReference", new XAttribute("Include", "../" + CSharpWorkspace.ProjectFile(workspace.ProductProject))));
        return project;
    }
}

/// <summary>Directory.Packages.props, with the version of each product that this one uses.</summary>
public class ProductPackagesProps : PackagesProps
{
    protected override IEnumerable<(string Id, string Version)> Packages(CSharpWorkspace workspace) =>
    [
        .. base.Packages(workspace),
        .. (workspace.Product?.Dependencies ?? []).Select(dependency => (CSharpWorkspace.PackageOf(dependency), Bound(workspace.Product!, dependency)))
    ];

    private static string Bound(ProductModel product, string dependency) => product.DependencyVersions.TryGetValue(dependency, out var version) ? version
        : throw new InvalidDataException($"{product.Name} uses {dependency}, and the model binds no version of it.");
}

/// <summary>
/// nuget.config: the packages of other products come from the copy of the local registry in .rac/registry, and never
/// from nuget.org, where anyone could publish a package of the same name. Only a product that uses another one needs it.
/// </summary>
public class ProductNuGetConfig : CSharpTemplate
{
    /// <summary>Where a workspace reads the packages of other products, relative to it.</summary>
    public const string Registry = ".rac/registry";

    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) => workspace.Product is not { Dependencies.Count: > 0 } product ? [] :
    [
        Xml("nuget.config", new XElement("configuration",
            new XElement("packageSources",
                new XElement("clear"),
                new XElement("add", new XAttribute("key", "rac-local"), new XAttribute("value", Registry)),
                new XElement("add", new XAttribute("key", "nuget.org"), new XAttribute("value", "https://api.nuget.org/v3/index.json"))),
            new XComment(" The longest pattern wins: a product of the local registry never comes from nuget.org. "),
            new XElement("packageSourceMapping",
                new XElement("packageSource", new XAttribute("key", "rac-local"),
                    product.Dependencies.Select(dependency => new XElement("package", new XAttribute("pattern", CSharpWorkspace.PackageOf(dependency))))),
                new XElement("packageSource", new XAttribute("key", "nuget.org"), new XElement("package", new XAttribute("pattern", "*"))))))
    ];
}
