using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python.Python315.Pytest.Templates;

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

/// <summary>The Containerfile of the workspace's image: the official Python image, and uv copied from its own image.</summary>
public class ToolchainImage : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) =>
        workspace.Runtimes.Select(runtime => File(workspace.Containerfile(runtime), Content(workspace, runtime)));

    protected virtual Code Content(PythonWorkspace workspace, Runtime runtime) => Code.Of($$"""
        # The image that rac test runs this workspace in. rac.toolchain.json names this file.
        FROM {{runtime.Image.Reference}}
        COPY --from={{workspace.Version.Uv.Reference}} /uv /uvx /usr/local/bin/
        """);
}
