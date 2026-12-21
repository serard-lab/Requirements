using RaC.Scaffold;
using RaC.Scaffold.Templates;
using RaC.Templates.Python.Python315.Pytest.Templates;

namespace RaC.Templates.Python.Python315.Pytest;

/// <summary>
/// Python 3.15 with pytest: a virtual uv workspace root, the product and the requirements package as members, and the
/// tests in tests/acceptance. pytest writes the qualified ID of each test as the rac_id property of its JUnit report. Its expected
/// output is in Golden/.
/// </summary>
public class Python315PytestProfile : PythonProfile
{
    public override PythonVersion Version => PythonPack.Python315;
    public override string Name => "pytest";

    public override IReadOnlyList<FileTemplate<PythonWorkspace>> Templates { get; } =
    [
        new GitAttributes<PythonWorkspace>(),
        new GitIgnore<PythonWorkspace>(".venv/", "__pycache__/", ".pytest_cache/", ".mypy_cache/", ".ruff_cache/"),
        new PythonVersionFile(),
        new RootProject(),
        new ToolchainFile<PythonWorkspace>(),
        new ToolchainImage(),
        new ProductProject(),
        new ProductSources(),
        new RequirementsProject(),
        new RequirementsInit(),
        new TypedMarker(),
        new Catalogue(),
        new Conftest(),
        new ContractTest(),
        new WireCodec(),
        new PayloadTests()
    ];
}
