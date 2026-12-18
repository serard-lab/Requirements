using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python.Python315.Pytest.Templates;

/// <summary>
/// tests/conftest.py: records the ID of each test's rac marker as the rac_id property of the JUnit report, so that a test
/// needs only its marker.
/// </summary>
public class Conftest : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) => [File("tests/conftest.py", Content(workspace))];

    protected virtual Code Content(PythonWorkspace workspace) => Code.Of($$""""
        from collections.abc import Callable

        import pytest


        @pytest.fixture(autouse=True)
        def _rac_id(
            request: pytest.FixtureRequest, record_property: Callable[[str, object], None]
        ) -> None:
            """Writes the ID of the test's rac marker in its JUnit report, where rac test reads it."""
            marker = request.node.get_closest_marker("rac")
            if marker is not None:
                record_property("rac_id", marker.args[0])
        """");
}

/// <summary>
/// One test per criterion, marked with its qualified ID, which fails with the reason from the catalogue. The developer
/// writes the test, so RaC creates the file once and leaves it alone. pytest and the requirements package are both
/// installed packages, so isort puts them in one block.
/// </summary>
public class ContractTest : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) =>
        workspace.Model.Criteria.Select(criterion => File(
            $"tests/acceptance/{PythonWorkspace.TestName(criterion)}.py",
            Content(workspace, criterion),
            workspace.Model.QualifiedId(criterion)));

    protected virtual Code Content(PythonWorkspace workspace, AcceptanceCriterion criterion)
    {
        var id = Identifier(criterion.LocalId);
        return Code.Of($$"""
            import pytest
            from {{Identifier(workspace.RequirementsModule)}}.ids_g import {{id}}


            @pytest.mark.rac({{id}}.id)
            def {{Identifier(PythonWorkspace.TestName(criterion))}}() -> None:
                pytest.fail({{id}}.failure)
            """);
    }
}
