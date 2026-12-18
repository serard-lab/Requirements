using RaC.Scaffold;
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
        new GitAttributes(),
        new GitIgnore(),
        new PythonVersionFile(),
        new RootProject(),
        new Toolchain(),
        new ToolchainImage(),
        new ProductProject(),
        new ProductSources(),
        new RequirementsProject(),
        new RequirementsInit(),
        new TypedMarker(),
        new Catalogue(),
        new Conftest(),
        new ContractTest()
    ];
}
