using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Rust;

/// <summary>The names that every Rust template derives from the model, so that they agree with each other.</summary>
public sealed class RustWorkspace(ScaffoldModel model, RustVersion version)
{
    public ScaffoldModel Model => model;
    public RustVersion Version => version;

    /// <summary>The specification ID in snake case, such as result. It begins each crate's name.</summary>
    public string Name { get; } = Snake(model.Id);

    public string RequirementsCrate => $"{Name}_requirements";
    public string AcceptanceCrate => $"{Name}_acceptance";
    public static string CrateFolder(string crate) => $"crates/{crate}";

    /// <summary>The Containerfile of the image that rac test builds, such as toolchains/rust-1.100.Containerfile.</summary>
    public string Containerfile => $"toolchains/rust-{Version.Rust}.Containerfile";

    /// <summary>The unit struct of a criterion, such as AcMap001: Clippy wants types in upper camel case.</summary>
    public static string Type(AcceptanceCriterion criterion) => Naming.Pascal(criterion.LocalId);

    /// <summary>The test module of a criterion, such as ac_map_001.</summary>
    public static string Module(AcceptanceCriterion criterion) => Snake(criterion.LocalId);

    private static string Snake(string text) => Naming.Kebab(text).Replace('-', '_');
}

/// <summary>A Rust profile: one Rust version and one test runner.</summary>
public abstract class RustProfile : Profile<RustWorkspace>
{
    public abstract override RustVersion Version { get; }

    protected override RustWorkspace Workspace(ScaffoldModel model) => new(model, Version);
}

/// <summary>A template of Rust files, with the language's escaping at hand.</summary>
public abstract class RustTemplate : FileTemplate<RustWorkspace>
{
    /// <summary>A string literal, with its quotes.</summary>
    protected static Code Literal(string text) => RustLanguage.Instance.Literal(text);

    /// <exception cref="ArgumentException">The text cannot be written as a name.</exception>
    protected static Code Identifier(string text) => RustLanguage.Instance.Identifier(text);

    /// <summary>A crate's Cargo.toml, whose package takes its settings from the workspace.</summary>
    protected static Code PackageSection(string crate) => Code.Of($"""
        [package]
        name = {Toml.String(crate)}
        version.workspace = true
        edition.workspace = true
        rust-version.workspace = true
        publish.workspace = true
        """);
}
