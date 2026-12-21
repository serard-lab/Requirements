using System.Text.Json.Nodes;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.TypeScript.Ts7.Vitest.Templates;

/// <summary>
/// The product's package.json. In the workspace, the package exports its sources, as the requirements package does. Node
/// loads no TypeScript from node_modules, so rac publish packs the compiled code: prepack compiles it to dist and
/// exports it, and postpack exports the sources again. The version is the one of the C# product.
/// </summary>
public class ProductManifest : TypeScriptTemplate
{
    public const string Sources = "./src/index.ts";
    public const string Compiled = "./dist/index.js";
    public const string WireSources = $"./src/{WireCodec.Module}.ts";
    public const string WireCompiled = $"./dist/{WireCodec.Module}.js";

    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) =>
        workspace.Product == null ? [] : [Json($"{workspace.Product.Folder}/package.json", Content(workspace.Product, WireCodec.Messages(workspace).Count > 0))];

    protected virtual JsonObject Content(TypeScriptProduct product) => Content(product, wire: false);

    /// <param name="wire">Whether the package also exports the codec of its messages, as ./wire.</param>
    protected virtual JsonObject Content(TypeScriptProduct product, bool wire)
    {
        var package = new JsonObject { ["name"] = product.Package, ["version"] = product.Model.Version };
        if (product.Model.Description.Length > 0) package["description"] = product.Model.Description;
        package["type"] = "module";
        package["exports"] = new JsonObject { ["."] = Sources };
        if (wire) package["exports"]![WireCodec.Subpath] = WireSources;
        package["files"] = new JsonArray("dist");
        var compiled = wire ? $" \"exports[.]={Compiled}\" \"exports[{WireCodec.Subpath}]={WireCompiled}\"" : $" \"exports[.]={Compiled}\"";
        var sources = wire ? $" \"exports[.]={Sources}\" \"exports[{WireCodec.Subpath}]={WireSources}\"" : $" \"exports[.]={Sources}\"";
        package["scripts"] = new JsonObject
        {
            ["prepack"] = $"tsc --project tsconfig.build.json && npm pkg set{compiled}",
            ["postpack"] = $"npm pkg set{sources}"
        };
        if (product.Dependencies.Count > 0)
            package["dependencies"] = new JsonObject(product.Dependencies.Select(dependency => KeyValuePair.Create(dependency.Package, (JsonNode?)dependency.Version)));
        return package;
    }
}

/// <summary>
/// tsconfig.build.json: what prepack compiles. The file must stand alone, because rac publish packs a copy of the package
/// outside the workspace. The root tsconfig.json checks the sources with the other packages.
/// </summary>
public class ProductBuildConfig : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) =>
        workspace.Product == null ? [] : [Json($"{workspace.Product.Folder}/tsconfig.build.json", Content(workspace))];

    protected virtual JsonObject Content(TypeScriptWorkspace workspace) => new()
    {
        ["compilerOptions"] = new JsonObject
        {
            ["target"] = workspace.Version.Target,
            ["module"] = "nodenext",
            ["strict"] = true,
            ["exactOptionalPropertyTypes"] = true,
            ["noUncheckedIndexedAccess"] = true,
            ["verbatimModuleSyntax"] = true,
            ["erasableSyntaxOnly"] = true,
            ["allowImportingTsExtensions"] = true,
            ["rewriteRelativeImportExtensions"] = true,
            ["declaration"] = true,
            ["skipLibCheck"] = true,
            ["rootDir"] = "src",
            ["outDir"] = "dist"
        },
        ["include"] = new JsonArray("src")
    };
}

/// <summary>The product's sources, whose functions fail until someone writes them. The developer owns them.</summary>
public class ProductSources : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) => workspace.Product == null ? []
        : new TypeScriptTransformer().Project(workspace.Product.Model).Select(file => file with { Path = $"{workspace.Product.Folder}/{file.Path}" });
}

/// <summary>.npmrc: the packages of other products come from the local registry only. Only a product that uses one needs it.</summary>
public class NpmConfig : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) => workspace.Product is not { Dependencies.Count: > 0 } ? [] : [File(".npmrc", Code.Of($"""
        # The root package.json gives the tarball of each package of another product. This address never exists, so a package
        # that it forgets is an error, and is never taken from npmjs.org, where anyone could publish one under this name.
        @rac-local:registry=https://rac-local.invalid/
        """))];
}
