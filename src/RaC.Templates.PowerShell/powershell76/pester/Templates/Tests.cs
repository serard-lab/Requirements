using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PowerShell.PowerShell76.Pester.Templates;

/// <summary>
/// One test file per criterion, whose test is named by the qualified ID and fails with the reason from the catalogue.
/// Pester discovers the tests before BeforeAll runs, so the names and the tag are literals. Describe takes the
/// specification's ID. A product's module comes first, with using module: Pester's blocks see the module's PowerShell
/// classes by their names only that way, and its C# types by their full names, such as [Saga.PowerShell.OrderPlaced],
/// since using namespace does not reach them. The developer writes the test, so RaC creates the file once and leaves it
/// alone.
/// </summary>
public class ContractTest : PowerShellTemplate
{
    public override IEnumerable<PlannedFile> Plan(PowerShellWorkspace workspace) =>
        workspace.Model.Criteria.Select(criterion => File(
            PowerShellWorkspace.TestFile(criterion),
            Content(workspace, criterion),
            workspace.Model.QualifiedId(criterion)));

    protected virtual Code Content(PowerShellWorkspace workspace, AcceptanceCriterion criterion)
    {
        var id = Literal(criterion.LocalId);
        // PowerShellTransformer.Module has checked the name: identifiers separated by dots.
        var module = workspace.Product == null ? Code.Empty : Code.Of($"using module {Code.Escaped(workspace.Product.Module)}\n\n");
        return Code.Of($$"""
            {{module}}BeforeAll {
                $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot {{Literal("../" + workspace.Catalogue)}})
            }

            Describe {{Literal(workspace.Model.Id)}} {
                It {{Literal(workspace.Model.QualifiedId(criterion))}} -Tag {{id}} {
                    throw $Criteria[{{id}}].Failure
                }
            }
            """);
    }
}
