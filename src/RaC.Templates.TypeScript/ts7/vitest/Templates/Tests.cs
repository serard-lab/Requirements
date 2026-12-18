using System.Text.Json.Nodes;
using RaC.Scaffold.Files;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.TypeScript.Ts7.Vitest.Templates;

/// <summary>The tests package, which depends on the product and on the requirements package, in the order of their names.</summary>
public class TestsPackage : PackageManifest
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace)
    {
        var dependencies = new SortedDictionary<string, string>(StringComparer.Ordinal) { [workspace.RequirementsPackage] = "0.0.0" };
        if (workspace.Product != null) dependencies[workspace.Product.Package] = workspace.Product.Model.Version;
        return [Package(workspace.TestsFolder, workspace.TestsPackage, ("dependencies", new JsonObject(dependencies.Select(pair => KeyValuePair.Create(pair.Key, (JsonNode?)pair.Value)))))];
    }
}

/// <summary>
/// One test per criterion, named by its qualified ID, which fails with the reason from the catalogue. The developer
/// writes the test, so RaC creates the file once and leaves it alone.
/// </summary>
public class ContractTest : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) =>
        workspace.Model.Criteria.Select(criterion => File(
            $"{workspace.TestsFolder}/tests/{Naming.Kebab(criterion.LocalId)}.test.ts",
            Content(workspace, criterion),
            workspace.Model.QualifiedId(criterion)));

    protected virtual Code Content(TypeScriptWorkspace workspace, AcceptanceCriterion criterion)
    {
        var id = Identifier(criterion.LocalId);
        return Code.Of($$"""
            import { test } from "vitest";
            import { {{id}} } from {{Literal(workspace.RequirementsPackage)}};

            test({{id}}.id, () => {
              throw new Error({{id}}.failure);
            });
            """);
    }
}
