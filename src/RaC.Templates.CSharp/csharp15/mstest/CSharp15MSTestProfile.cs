using RaC.Scaffold;
using RaC.Scaffold.Templates;
using RaC.Templates.CSharp.CSharp15.MSTest.Templates;

namespace RaC.Templates.CSharp.CSharp15.MSTest;

/// <summary>
/// C# 15 on .NET 11 with MSTest. The projects share one Directory.Build.props and central package versions, and
/// dotnet test writes a TRX report in .rac/test-results/csharp. Its expected output is in Golden/.
/// </summary>
public class CSharp15MSTestProfile : CSharpProfile
{
    public override CSharpVersion Version => CSharpPack.CSharp15;
    public override string Name => "mstest";

    public override IReadOnlyList<FileTemplate<CSharpWorkspace>> Templates { get; } =
    [
        new GitAttributes<CSharpWorkspace>(),
        new GitIgnore<CSharpWorkspace>("bin/", "obj/", "artifacts/"),
        new GlobalJson(),
        new BuildProps(),
        new PackagesProps(),
        new SolutionFile(),
        new ToolchainFile<CSharpWorkspace>(),
        new ToolchainImage(),
        new RequirementsProject(),
        new Catalogue(),
        new TestsProject(),
        new ContractTest()
    ];
}
