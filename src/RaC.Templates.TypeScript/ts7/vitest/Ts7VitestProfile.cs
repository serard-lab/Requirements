using RaC.Scaffold;
using RaC.Scaffold.Templates;
using RaC.Templates.TypeScript.Ts7.Vitest.Templates;

namespace RaC.Templates.TypeScript.Ts7.Vitest;

/// <summary>
/// TypeScript 7 with Vitest: npm workspaces with the product's package, a requirements package and a tests package. tsc
/// only checks types: Node and Vitest run the sources as they are, so imports name the .ts files and nothing is written
/// inside a source folder. Only rac publish compiles the product. Its expected output is in Golden/.
/// </summary>
public class Ts7VitestProfile : TypeScriptProfile
{
    public override TypeScriptVersion Version => TypeScriptPack.Ts7;
    public override string Name => "vitest";

    public override IReadOnlyList<FileTemplate<TypeScriptWorkspace>> Templates { get; } =
    [
        new GitAttributes<TypeScriptWorkspace>(),
        new GitIgnore<TypeScriptWorkspace>("node_modules/", "dist/", "coverage/"),
        new RootPackage(),
        new TsConfig(),
        new VitestConfig(),
        new ToolchainFile<TypeScriptWorkspace>(),
        new ToolchainImage(),
        new NpmConfig(),
        new ProductManifest(),
        new ProductBuildConfig(),
        new ProductSources(),
        new RequirementsPackage(),
        new RequirementsIndex(),
        new Catalogue(),
        new TestsPackage(),
        new ContractTest(),
        new WireCodec(),
        new PayloadTests()
    ];
}
