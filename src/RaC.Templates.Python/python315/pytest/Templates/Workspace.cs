using System.Text.Json.Nodes;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python.Python315.Pytest.Templates;

/// <summary>.gitattributes: LF in every text file, as the generated files have.</summary>
public class GitAttributes : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => [File(".gitattributes", Code.Of($"* text=auto eol=lf"))];
}

/// <summary>.python-version: the Python that uv uses.</summary>
public class PythonVersionFile : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => [File(".python-version", VersionNumber(workspace.Version.Python))];
}

/// <summary>
/// The root pyproject.toml: a virtual workspace, which is not a package. Its dev group holds pytest and the requirements
/// package, which uv sync installs. pytest's settings are native TOML, as pytest 9 reads them.
/// </summary>
public class RootProject : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => [File("pyproject.toml", Content(workspace))];

    protected virtual Code Content(PythonWorkspace workspace) => Code.Of($$"""
        [tool.uv.workspace]
        members = {{Toml.Strings(["packages/*"])}}

        [tool.uv.sources]
        {{Toml.Key(workspace.RequirementsDistribution)}} = { workspace = true }

        [dependency-groups]
        dev = {{Toml.Strings([$"pytest=={workspace.Version.Pytest}", workspace.RequirementsDistribution])}}

        [tool.pytest]
        testpaths = {{Toml.Strings(["tests"])}}
        addopts = {{Toml.Strings(["--strict-markers", "--import-mode=importlib", "--junitxml=.rac/test-results/python/junit.xml"])}}
        markers = {{Toml.Strings(["rac(id): the qualified ID of the acceptance criterion that the test checks"])}}
        # The rac_id property of each test, which tests/conftest.py records, belongs to this format.
        junit_family = "xunit1"
        """);
}

/// <summary>rac.toolchain.json: the Containerfile that rac test builds the workspace's image from.</summary>
public class Toolchain : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) =>
    [
        Json("rac.toolchain.json", new JsonObject
        {
            ["target"] = "python",
            ["default"] = workspace.Version.Python,
            ["versions"] = new JsonObject { [workspace.Version.Python] = new JsonObject { ["build"] = workspace.Containerfile } }
        })
    ];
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
