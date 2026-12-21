using RaC.Scaffold;
using RaC.Scaffold.Templates;
using RaC.Templates.PHP.Php84.PHPUnit.Templates;

namespace RaC.Templates.PHP.Php84.PHPUnit;

/// <summary>
/// PHP 8.4 with PHPUnit: a Composer root whose path repository holds the product's package and the requirements package,
/// and the tests in tests/Acceptance. PHPStan and PHP-CS-Fixer have their configuration at the root. rac test builds one
/// image per PHP line from the workspace's Containerfiles. Its expected output is in Golden/.
/// </summary>
public class Php84PHPUnitProfile : PhpProfile
{
    public override PhpVersion Version => PhpPack.Php84;
    public override string Name => "phpunit";

    public override IReadOnlyList<FileTemplate<PhpWorkspace>> Templates { get; } =
    [
        new GitAttributes<PhpWorkspace>(),
        new GitIgnore<PhpWorkspace>("vendor/", ".php-cs-fixer.cache"),
        new RootComposer(),
        new PhpUnitConfig(),
        new PhpStanConfig(),
        new PhpCsFixerConfig(),
        new ToolchainFile<PhpWorkspace>(),
        new ToolchainImage(),
        new ProductComposer(),
        new ProductSources(),
        new RequirementsComposer(),
        new Catalogue(),
        new ContractTest(),
        new TestIndex(),
        new WireCodec(),
        new PayloadTests()
    ];
}
