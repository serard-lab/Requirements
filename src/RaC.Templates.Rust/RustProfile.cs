using RaC.Scaffold;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Rust;

/// <summary>The names that every Rust template derives from the model, so that they agree with each other.</summary>
public sealed class RustWorkspace(ScaffoldModel model, RustVersion version) : PackWorkspace<RustVersion>(model, version)
{
    public override string Target => "rust";

    /// <summary>The Rust version, with its image.</summary>
    public override IReadOnlyList<Runtime> Runtimes { get; } = [new(version.Rust, version.Image)];

    public override IReadOnlyList<string> Published => Product == null ? [] : [Product.Crate];

    /// <summary>The specification ID in snake case, such as result. It begins each crate's name.</summary>
    public string Name { get; } = Snake(model.Id);

    /// <summary>The product's crate, or null when the model has only criteria.</summary>
    public RustProduct? Product { get; } = model.Product == null ? null : new(model.Product);

    public string RequirementsCrate => $"{Name}_requirements";
    public string AcceptanceCrate => $"{Name}_acceptance";
    public static string CrateFolder(string crate) => $"crates/{crate}";

    /// <summary>The unit struct of a criterion, such as AcMap001: Clippy wants types in upper camel case.</summary>
    public static string Type(AcceptanceCriterion criterion) => Naming.Pascal(criterion.LocalId);

    /// <summary>The test module of a criterion, such as ac_map_001.</summary>
    public static string Module(AcceptanceCriterion criterion) => Snake(criterion.LocalId);

    private static string Snake(string text) => Naming.Kebab(text).Replace('-', '_');
}

/// <summary>The crate of a product, such as result for Result.</summary>
public sealed class RustProduct(ProductModel model)
{
    /// <summary>The name of the local registry in Cargo's files.</summary>
    public const string Registry = "rac-local";

    public ProductModel Model => model;
    public string Crate { get; } = RustTransformer.Crate(model.Name);

    /// <summary>The crates of the other products that this one uses, in the order of their names.</summary>
    public IReadOnlyList<(string Crate, string Version)> Dependencies { get; } = [.. model.Dependencies.Select(component => (RustTransformer.Crate(component),
        model.DependencyVersions.GetValueOrDefault(component) ?? throw new ArgumentException($"{model.Name} uses {component}, whose version is unknown.", nameof(model))))];

    /// <summary>The crates of crates.io that the product's sources use, such as tokio-util for cancellation.</summary>
    public IReadOnlyList<(string Crate, string Version)> ExternalCrates { get; } = RustTransformer.ExternalCrates(model);
}

/// <summary>A Rust profile: one Rust version and one test runner.</summary>
public abstract class RustProfile : Profile<RustWorkspace>
{
    public override bool WritesProduct => true;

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
