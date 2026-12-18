using System.Text.Json.Nodes;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Rust.Rust1100.Nextest.Templates;

/// <summary>.gitattributes: LF in every text file, as the generated files have.</summary>
public class GitAttributes : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace) => [File(".gitattributes", Code.Of($"* text=auto eol=lf"))];
}

/// <summary>
/// .gitignore: what rac and the tools write into the workspace, such as the test results in .rac and the dependencies
/// that rac install puts where editors find them.
/// </summary>
public class GitIgnore : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace) => [File(".gitignore", Code.Of($"""
        .rac/
        target/
        """))];
}

/// <summary>
/// The workspace's Cargo.toml: every crate in crates/, and the package settings they share. The image pins the
/// toolchain, so the workspace has no rust-toolchain.toml, which would make rustup download another one.
/// </summary>
public class WorkspaceManifest : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace) => [File("Cargo.toml", Content(workspace))];

    protected virtual Code Content(RustWorkspace workspace) => Code.Of($$"""
        [workspace]
        members = {{Toml.Strings(["crates/*"])}}
        resolver = "3"

        [workspace.package]
        version = "0.0.0"
        edition = {{Toml.String(workspace.Version.Edition)}}
        rust-version = {{Toml.String(workspace.Version.Rust)}}
        publish = false
        """);
}

/// <summary>.config/nextest.toml: cargo-nextest writes its JUnit report in .rac, where rac test reads it.</summary>
public class NextestConfig : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace) => [File(".config/nextest.toml", Code.Of($$"""
        # cargo nextest writes its JUnit report in .rac, where rac test reads it.
        [store]
        dir = ".rac/test-results/rust"

        [profile.default.junit]
        path = "junit.xml"
        """))];
}

/// <summary>rac.toolchain.json: the Containerfile that rac test builds the workspace's image from, and the crate that rac publish packs.</summary>
public class Toolchain : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace)
    {
        var settings = new JsonObject
        {
            ["target"] = "rust",
            ["default"] = workspace.Version.Rust,
            ["versions"] = new JsonObject { [workspace.Version.Rust] = new JsonObject { ["build"] = workspace.Containerfile } }
        };
        if (workspace.Product != null) settings["publish"] = new JsonArray(workspace.Product.Crate);
        return [Json("rac.toolchain.json", settings)];
    }
}

/// <summary>
/// The Containerfile of the workspace's image: the official Rust image, with Clippy, rustfmt and cargo-nextest. The image
/// has no download tool, so cargo builds cargo-nextest, once, when the image is built.
/// </summary>
public class ToolchainImage : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace) => [File(workspace.Containerfile, Content(workspace))];

    protected virtual Code Content(RustWorkspace workspace) => Code.Of($$"""
        # The image that rac test runs this workspace in. rac.toolchain.json names this file.
        FROM {{workspace.Version.Image.Reference}}
        # cargo-nextest runs the tests and writes their JUnit report. It is built once, with the image.
        RUN rustup component add clippy rustfmt \
            && cargo install cargo-nextest --version {{VersionNumber(workspace.Version.Nextest)}} --locked --root /usr/local
        """);
}
