using RaC.Scaffold;
using RaC.Templates.PHP.Php84.PHPUnit.Templates;

namespace RaC.Templates.PHP.Php84.PHPUnit;

/// <summary>
/// PHP 8.4 with PHPUnit: a Composer root whose path repository holds the requirements package, and the tests in
/// tests/Acceptance. rac test builds one image per PHP line from the workspace's Containerfiles. Its expected output is
/// in Golden/.
/// </summary>
public class Php84PHPUnitProfile : PhpProfile
{
    public override PhpVersion Version => PhpPack.Php84;
    public override string Name => "phpunit";

    public override IReadOnlyList<FileTemplate<PhpWorkspace>> Templates { get; } =
    [
        new GitAttributes(),
        new RootComposer(),
        new PhpUnitConfig(),
        new Toolchain(),
        new ToolchainImage(),
        new RequirementsComposer(),
        new Catalogue(),
        new ContractTest(),
        new TestIndex()
    ];
}
