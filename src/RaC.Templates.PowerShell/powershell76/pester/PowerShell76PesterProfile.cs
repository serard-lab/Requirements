using RaC.Scaffold;
using RaC.Scaffold.Templates;
using RaC.Templates.PowerShell.PowerShell76.Pester.Templates;

namespace RaC.Templates.PowerShell.PowerShell76.Pester;

/// <summary>
/// PowerShell 7.6 with Pester: build.ps1, which runs PSScriptAnalyzer and the Pester tests of tests/, the catalogue in
/// requirements/, the product's module in modules/, whose C# types it compiles when it is imported, and one Containerfile
/// per PowerShell line, 7.6 and 7.7. Pester writes the JUnit report, whose test names are the qualified IDs. Its expected
/// output is in Golden/.
/// </summary>
public class PowerShell76PesterProfile : PowerShellProfile
{
    public override PowerShellVersion Version => PowerShellPack.PowerShell76;
    public override string Name => "pester";

    public override IReadOnlyList<FileTemplate<PowerShellWorkspace>> Templates { get; } =
    [
        new GitAttributes<PowerShellWorkspace>(),
        new GitIgnore<PowerShellWorkspace>(),
        new BuildScript(),
        new AnalyzerSettings(),
        new ToolchainFile<PowerShellWorkspace>(),
        new ToolchainImage(),
        new ModuleManifest(),
        new ModuleLoader(),
        new GlobalUsings(),
        new ModuleSources(),
        new Catalogue(),
        new ContractTest(),
        new WireCodec(),
        new PayloadTests()
    ];
}
