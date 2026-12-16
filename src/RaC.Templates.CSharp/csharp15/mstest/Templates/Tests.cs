using System.Xml.Linq;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.CSharp.CSharp15.MSTest.Templates;

/// <summary>The tests project, which references the requirements project.</summary>
public class TestsProject : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) =>
        [Xml(CSharpWorkspace.ProjectFile(workspace.TestsProject), Content(workspace))];

    protected virtual IEnumerable<string> Packages => ["Microsoft.NET.Test.Sdk", "MSTest.TestAdapter", "MSTest.TestFramework"];

    protected virtual XElement Content(CSharpWorkspace workspace) => new("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
        new XElement("ItemGroup", Packages.Select(package => new XElement("PackageReference", new XAttribute("Include", package)))),
        new XElement("ItemGroup", new XElement("ProjectReference",
            new XAttribute("Include", "../" + CSharpWorkspace.ProjectFile(workspace.RequirementsProject)))));
}

/// <summary>
/// One test class per criterion, whose test is named by the qualified ID and fails with the reason from the catalogue.
/// The developer writes the test, so RaC creates the file once and leaves it alone.
/// </summary>
public class ContractTest : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) =>
        workspace.Model.Criteria.Select(criterion => File(
            $"{workspace.TestsProject}/{Identifier(criterion.LocalId).Text.TrimStart('@')}.cs",
            Content(workspace, criterion),
            workspace.Model.QualifiedId(criterion)));

    protected virtual Code Content(CSharpWorkspace workspace, AcceptanceCriterion criterion)
    {
        var id = Identifier(criterion.LocalId);
        return Code.Of($$"""
            using Microsoft.VisualStudio.TestTools.UnitTesting;
            using Criterion = {{Namespace(workspace.RequirementsProject)}}.{{id}};

            namespace {{Namespace(workspace.TestsProject)}};

            [TestClass]
            public sealed class {{id}}
            {
                [TestMethod(DisplayName = Criterion.Id)]
                public void Check() => Assert.Fail(Criterion.Failure);
            }
            """);
    }
}
