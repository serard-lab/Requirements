using System.Text.Json.Nodes;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python.Python315.Pytest.Templates;

/// <summary>.gitattributes: LF in every text file, as the generated files have.</summary>
public class GitAttributes : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => [File(".gitattributes", Code.Of($"* text=auto eol=lf"))];
}

/// <summary>
/// .gitignore: what rac and the tools write into the workspace, such as the test results in .rac and the dependencies
/// that rac install puts where editors find them.
/// </summary>
public class GitIgnore : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => [File(".gitignore", Code.Of($"""
        .rac/
        .venv/
        __pycache__/
        .pytest_cache/
        .mypy_cache/
        .ruff_cache/
        """))];
}

/// <summary>.python-version: the Python that uv uses.</summary>
public class PythonVersionFile : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => [File(".python-version", VersionNumber(workspace.Version.Python))];
}

/// <summary>
/// The root pyproject.toml: a virtual workspace, which is not a package. Its dev group holds pytest, the product and the
/// requirements package, which uv sync installs. The products that the product uses come from the local registry only.
/// pytest's settings are native TOML, as pytest 9 reads them. Ruff reads the Python version here, as the workspace has no
/// project of its own.
/// </summary>
public class RootProject : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => [File("pyproject.toml", Content(workspace))];

    protected virtual Code Content(PythonWorkspace workspace)
    {
        var product = workspace.Product;
        var sources = new SortedDictionary<string, Code>(StringComparer.Ordinal) { [workspace.RequirementsDistribution] = Code.Of($"{{ workspace = true }}") };
        string[] dev = [$"pytest=={workspace.Version.Pytest}", .. product == null ? [] : new[] { product.Distribution }, workspace.RequirementsDistribution];
        var index = Code.Empty;
        if (product != null)
        {
            sources[product.Distribution] = Code.Of($"{{ workspace = true }}");
            foreach (var dependency in product.Dependencies) sources[dependency.Distribution] = Code.Of($"{{ index = {Toml.String(PythonProduct.Registry)} }}");
            if (product.Dependencies.Count > 0) index = Code.Of($"""

                # rac copies the local registry here before each run. explicit keeps it for the packages that name it above.
                [[tool.uv.index]]
                name = {Toml.String(PythonProduct.Registry)}
                url = ".rac/registry"
                format = "flat"
                explicit = true

                """);
        }
        return Code.Of($$"""
            [tool.uv.workspace]
            members = {{Toml.Strings(["packages/*"])}}

            [tool.uv.sources]
            {{Code.Join(Code.Of($"\n"), sources.Select(source => Code.Of($"{Toml.Key(source.Key)} = {source.Value}")))}}
            {{index}}
            [dependency-groups]
            dev = {{Toml.Strings(dev)}}

            [tool.pytest]
            testpaths = {{Toml.Strings(["tests"])}}
            # The tests can import the modules of tests/, such as helpers that several of them share.
            pythonpath = {{Toml.Strings(["tests"])}}
            addopts = {{Toml.Strings(["--strict-markers", "--import-mode=importlib", "--junitxml=.rac/test-results/python/junit.xml"])}}
            markers = {{Toml.Strings(["rac(id): the qualified ID of the acceptance criterion that the test checks"])}}
            # The rac_id property of each test, which tests/conftest.py records, belongs to this format.
            junit_family = "xunit1"

            [tool.ruff]
            target-version = {{Toml.String("py" + workspace.Version.Python.Replace(".", ""))}}
            """);
    }
}

/// <summary>rac.toolchain.json: the Containerfile that rac test builds the workspace's image from, and the distribution that rac publish builds.</summary>
public class Toolchain : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace)
    {
        var settings = new JsonObject
        {
            ["target"] = "python",
            ["default"] = workspace.Version.Python,
            ["versions"] = new JsonObject { [workspace.Version.Python] = new JsonObject { ["build"] = workspace.Containerfile } }
        };
        if (workspace.Product != null) settings["publish"] = new JsonArray(workspace.Product.Distribution);
        return [Json("rac.toolchain.json", settings)];
    }
}

/// <summary>The Containerfile of the workspace's image: the official Python image, and uv copied from its own image.</summary>
public class ToolchainImage : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => [File(workspace.Containerfile, Content(workspace))];

    protected virtual Code Content(PythonWorkspace workspace) => Code.Of($$"""
        # The image that rac test runs this workspace in. rac.toolchain.json names this file.
        FROM {{workspace.Version.Image.Reference}}
        COPY --from={{workspace.Version.Uv.Reference}} /uv /uvx /usr/local/bin/
        """);
}
