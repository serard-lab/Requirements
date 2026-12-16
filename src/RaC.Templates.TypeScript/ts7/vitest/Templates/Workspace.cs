using System.Text.Json.Nodes;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.TypeScript.Ts7.Vitest.Templates;

/// <summary>.gitattributes: LF in every text file, as the generated files have.</summary>
public class GitAttributes : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) => [File(".gitattributes", Code.Of($"* text=auto eol=lf"))];
}

/// <summary>The root package.json: the npm workspaces and the tools.</summary>
public class RootPackage : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) =>
    [
        Json("package.json", new JsonObject
        {
            ["private"] = true,
            ["type"] = "module",
            ["workspaces"] = new JsonArray("packages/*"),
            ["engines"] = new JsonObject { ["node"] = $">={workspace.Version.Node}" },
            ["scripts"] = new JsonObject { ["check"] = "tsc", ["test"] = "vitest run" },
            ["devDependencies"] = new JsonObject { ["typescript"] = workspace.Version.TypeScript, ["vitest"] = workspace.Version.Vitest }
        })
    ];
}

/// <summary>tsconfig.json: strict, type checks only.</summary>
public class TsConfig : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) => [Json("tsconfig.json", Content(workspace))];

    protected virtual JsonObject Content(TypeScriptWorkspace workspace) => new()
    {
        ["compilerOptions"] = new JsonObject
        {
            ["target"] = workspace.Version.Target,
            ["module"] = "nodenext",
            ["strict"] = true,
            ["exactOptionalPropertyTypes"] = true,
            ["noUncheckedIndexedAccess"] = true,
            ["noUnusedLocals"] = true,
            ["noUnusedParameters"] = true,
            ["noEmit"] = true,
            ["allowImportingTsExtensions"] = true,
            ["verbatimModuleSyntax"] = true,
            ["erasableSyntaxOnly"] = true,
            ["skipLibCheck"] = true
        },
        ["include"] = new JsonArray("packages/*/src", "packages/*/tests", "vitest.config.ts")
    };
}

/// <summary>vitest.config.ts: the tests of every package, and a JUnit report where rac test reads it.</summary>
public class VitestConfig : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) =>
    [
        File("vitest.config.ts", Code.Of($$"""
            import { defineConfig } from "vitest/config";

            export default defineConfig({
              test: {
                include: ["packages/*/tests/**/*.test.ts"],
                reporters: ["default", "junit"],
                outputFile: { junit: ".rac/test-results/typescript/junit.xml" },
              },
            });
            """))
    ];
}

/// <summary>rac.toolchain.json: the Containerfile that rac test builds the workspace's image from.</summary>
public class Toolchain : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace)
    {
        var version = workspace.Version;
        return
        [
            Json("rac.toolchain.json", new JsonObject
            {
                ["target"] = "typescript",
                ["default"] = version.Node,
                ["versions"] = new JsonObject { [version.Node] = new JsonObject { ["build"] = workspace.Containerfile } }
            })
        ];
    }
}

/// <summary>The Containerfile of the workspace's image, with its base pinned by digest, so that the workspace needs nothing else to run.</summary>
public class ToolchainImage : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) => [File(workspace.Containerfile, Content(workspace))];

    protected virtual Code Content(TypeScriptWorkspace workspace) => Code.Of($$"""
        # The image that rac test runs this workspace in. rac.toolchain.json names this file.
        FROM {{workspace.Version.Image.Reference}}
        """);
}

/// <summary>The package.json of a workspace package.</summary>
public abstract class PackageManifest : TypeScriptTemplate
{
    protected static PlannedFile Package(string folder, string name, params (string Key, JsonNode Value)[] rest)
    {
        var package = new JsonObject { ["name"] = name, ["version"] = "0.0.0", ["private"] = true, ["type"] = "module" };
        foreach (var (key, value) in rest) package[key] = value;
        return Json($"{folder}/package.json", package);
    }
}
