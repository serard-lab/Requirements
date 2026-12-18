using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Rust.Rust1100.Nextest.Templates;

/// <summary>
/// The product crate's Cargo.toml. rac publish puts the crate in the local registry, which is also where the crates of
/// other products come from. The version is the one of the C# product.
/// </summary>
public class ProductManifest : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace) =>
        workspace.Product == null ? [] : [File($"{RustWorkspace.CrateFolder(workspace.Product.Crate)}/Cargo.toml", Content(workspace.Product))];

    protected virtual Code Content(RustProduct product)
    {
        var description = product.Model.Description.Length == 0 ? Code.Empty : Code.Of($"description = {Toml.String(product.Model.Description)}\n");
        Code[] all = [.. product.Dependencies.Select(Dependency), .. product.ExternalCrates.Select(External)];
        var dependencies = all.Length == 0 ? Code.Empty : Code.Of($"\n\n[dependencies]\n{Code.Join(Code.Of($"\n"), all)}");
        return Code.Of($"""
            [package]
            name = {Toml.String(product.Crate)}
            {description}version = {Toml.String(product.Model.Version)}
            edition.workspace = true
            rust-version.workspace = true
            publish = {Toml.Strings([RustProduct.Registry])}{dependencies}
            """);
    }

    /// <summary>A crate of crates.io, which cargo fetches.</summary>
    protected virtual Code External((string Crate, string Version) crate) => Code.Of($"{Toml.Key(crate.Crate)} = {Toml.String(crate.Version)}");

    protected virtual Code Dependency((string Crate, string Version) dependency) =>
        Code.Of($$"""{{Toml.Key(dependency.Crate)}} = { version = {{Toml.String(dependency.Version)}}, registry = {{Toml.String(RustProduct.Registry)}} }""");
}

/// <summary>The product's sources, whose functions fail until someone writes them. The developer owns them.</summary>
public class ProductSources : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace) => workspace.Product == null ? []
        : new RustTransformer().Project(workspace.Product.Model).Select(file => file with { Path = $"{RustWorkspace.CrateFolder(workspace.Product.Crate)}/{file.Path}" });
}

/// <summary>.cargo/config.toml: where cargo finds the crates of other products. Only a product that uses one needs it.</summary>
public class CargoConfig : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace) => workspace.Product is not { Dependencies.Count: > 0 } ? [] : [File(".cargo/config.toml", Code.Of($$"""
        # rac copies the local registry to .rac/registry before each run. The address below is never contacted: cargo needs
        # one to tell the local registry from crates.io, and .invalid names never exist.
        [registries.{{Toml.Key(RustProduct.Registry)}}]
        index = "sparse+https://rac-local.invalid/"

        [source.{{Toml.Key(RustProduct.Registry)}}]
        registry = "sparse+https://rac-local.invalid/"
        replace-with = "rac-folder"

        [source.rac-folder]
        directory = ".rac/registry"
        """))];
}
