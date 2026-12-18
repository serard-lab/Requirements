using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python.Python315.Pytest.Templates;

/// <summary>
/// The product's pyproject.toml, built by uv's build backend from the src layout. rac publish builds its wheel into the
/// local registry, which is also where the products that it uses come from. The version is the one of the C# product.
/// </summary>
public class ProductProject : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) =>
        workspace.Product == null ? [] : [File($"{workspace.Product.Folder}/pyproject.toml", Content(workspace, workspace.Product))];

    protected virtual Code Content(PythonWorkspace workspace, PythonProduct product)
    {
        var description = product.Model.Description.Length == 0 ? Code.Empty : Code.Of($"description = {Toml.String(product.Model.Description)}\n");
        var dependencies = product.Dependencies.Count == 0 ? Code.Empty
            : Code.Of($"\ndependencies = {Toml.Strings([.. product.Dependencies.Select(dependency => $"{dependency.Distribution}=={dependency.Version}")])}");
        return Code.Of($$"""
            [project]
            name = {{Toml.String(product.Distribution)}}
            version = {{Toml.String(product.Model.Version)}}
            {{description}}requires-python = {{Toml.String($">={workspace.Version.Python}")}}{{dependencies}}

            [build-system]
            requires = {{Toml.Strings([workspace.Version.UvBuild])}}
            build-backend = "uv_build"
            """);
    }
}

/// <summary>The product's sources, whose functions fail until someone writes them. The developer owns them.</summary>
public class ProductSources : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => workspace.Product == null ? []
        : new PythonTransformer().Project(workspace.Product.Model).Select(file => file with { Path = $"{workspace.Product.Folder}/src/{workspace.Product.Module}/{file.Path}" });
}
