using RaC.Scaffold;
using RaC.Scaffold.Templates;
using RaC.Templates.Rust.Rust1100.Nextest.Templates;

namespace RaC.Templates.Rust.Rust1100.Nextest;

/// <summary>
/// Rust 1.100, edition 2024, with cargo-nextest: a Cargo workspace whose acceptance crate has one test binary, with a
/// module per criterion. cargo-nextest writes the JUnit report, and rac.test-index.g.json names each test's criterion.
/// Its expected output is in Golden/.
/// </summary>
public class Rust1100NextestProfile : RustProfile
{
    public override RustVersion Version => RustPack.Rust1100;
    public override string Name => "nextest";

    public override IReadOnlyList<FileTemplate<RustWorkspace>> Templates { get; } =
    [
        new GitAttributes<RustWorkspace>(),
        new GitIgnore<RustWorkspace>("target/"),
        new WorkspaceManifest(),
        new NextestConfig(),
        new ToolchainFile<RustWorkspace>(),
        new ToolchainImage(),
        new CargoConfig(),
        new ProductManifest(),
        new ProductSources(),
        new RequirementsManifest(),
        new RequirementsLib(),
        new Catalogue(),
        new AcceptanceManifest(),
        new AcceptanceLib(),
        new AcceptanceMain(),
        new ContractTest(),
        new TestIndex(),
        new WireCodec(),
        new PayloadTests()
    ];
}
