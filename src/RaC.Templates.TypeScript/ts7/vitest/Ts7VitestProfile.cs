using RaC.Scaffold;
using RaC.Templates.TypeScript.Ts7.Vitest.Templates;

namespace RaC.Templates.TypeScript.Ts7.Vitest;

/// <summary>
/// TypeScript 7 with Vitest. tsc only checks types: Node and Vitest run the sources as they are, so imports name the
/// .ts files and nothing is written inside a source folder. Its expected output is in Golden/.
/// </summary>
public class Ts7VitestProfile : TypeScriptProfile
{
    public override TypeScriptVersion Version => TypeScriptPack.Ts7;
    public override string Name => "vitest";

    public override IReadOnlyList<FileTemplate<TypeScriptWorkspace>> Templates { get; } =
    [
        new GitAttributes(),
        new RootPackage(),
        new TsConfig(),
        new VitestConfig(),
        new Toolchain(),
        new ToolchainImage(),
        new RequirementsPackage(),
        new RequirementsIndex(),
        new Catalogue(),
        new TestsPackage(),
        new ContractTest()
    ];
}
