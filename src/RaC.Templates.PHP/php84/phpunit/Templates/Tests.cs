using System.Text.Json.Nodes;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PHP.Php84.PHPUnit.Templates;

/// <summary>
/// One test class per criterion, whose test fails with the reason from the catalogue. Its TestDox is the qualified ID.
/// The developer writes the test, so RaC creates the file once and leaves it alone.
/// </summary>
public class ContractTest : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) =>
        workspace.Model.Criteria.Select(criterion => File(
            $"tests/Acceptance/{PhpWorkspace.TestClass(criterion)}.php",
            Content(workspace, criterion),
            workspace.Model.QualifiedId(criterion)));

    protected virtual Code Content(PhpWorkspace workspace, AcceptanceCriterion criterion)
    {
        var id = Identifier(criterion.LocalId);
        return Code.Of($$"""
            <?php

            declare(strict_types=1);

            namespace {{Namespace(workspace.AcceptanceNamespace)}};

            use PHPUnit\Framework\Attributes\Test;
            use PHPUnit\Framework\Attributes\TestDox;
            use PHPUnit\Framework\TestCase;
            use {{Namespace(workspace.RequirementsNamespace)}}\Ids;

            final class {{Identifier(PhpWorkspace.TestClass(criterion))}} extends TestCase
            {
                #[Test]
                #[TestDox(Ids::{{id}}->value)]
                public function check(): void
                {
                    self::fail(Ids::{{id}}->failure());
                }
            }
            """);
    }
}

/// <summary>
/// rac.test-index.g.json: the qualified ID of each test, by the name that PHPUnit's JUnit report gives it, class::method.
/// RaC rewrites it.
/// </summary>
public class TestIndex : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace)
    {
        var tests = new JsonObject();
        foreach (var criterion in workspace.Model.Criteria)
            tests[$@"{workspace.AcceptanceNamespace}\{PhpWorkspace.TestClass(criterion)}::check"] = workspace.Model.QualifiedId(criterion);
        return [Json("rac.test-index.g.json", tests, FileOwnership.Generated)];
    }
}
