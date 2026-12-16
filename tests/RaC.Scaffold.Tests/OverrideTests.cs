using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;
using RaC.Templates.TypeScript;
using RaC.Templates.TypeScript.Ts7.Vitest;
using RaC.Templates.TypeScript.Ts7.Vitest.Templates;

namespace RaC.Scaffold.Tests;

/// <summary>
/// What a team does in its own C# project, without changing RaC: replace a template, change a part of one, add a
/// file, or add a TypeScript version.
/// </summary>
[TestClass]
public sealed class OverrideTests
{
    private const string Test = "packages/result-tests/tests/ac-map-001.test.ts";
    private const string CataloguePath = "packages/result-requirements/src/ids.g.ts";

    [TestMethod]
    public void ATemplateCanBeReplacedAlone()
    {
        var builtIn = Fixtures.PlanResult();
        var own = Fixtures.PlanResult(pack: new TypeScriptPack([new TeamProfile()]));
        Assert.AreEqual("// Our team's test\nimport { AC_MAP_001 } from \"@rac-local/result-requirements\";\n", own.Content(Test));
        CollectionAssert.AreEqual(builtIn.Files.Select(f => f.Path).Append("README.md").Order(StringComparer.Ordinal).ToArray(), own.Files.Select(f => f.Path).ToArray());
        // The team also changed the catalogue's header and added README.md. Everything else is the built-in output.
        foreach (var file in builtIn.Files.Where(f => !f.Path.EndsWith(".test.ts", StringComparison.Ordinal) && f.Path != CataloguePath))
            Assert.AreEqual(file.Content, own.Content(file.Path), file.Path);
    }

    [TestMethod]
    public void APartOfATemplateCanBeChanged() =>
        StringAssert.StartsWith(Fixtures.PlanResult(pack: new TypeScriptPack([new TeamProfile()])).Content(CataloguePath), "// Ours\n\n/** An acceptance criterion");

    [TestMethod]
    public void AFileCanBeAdded() =>
        Assert.AreEqual("# RESULT\n", Fixtures.PlanResult(pack: new TypeScriptPack([new TeamProfile()])).Content("README.md"));

    [TestMethod]
    public void OnlyAKnownTemplateCanBeReplaced() =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => new MistakenProfile().Templates).Message, "0 templates are a Readme");

    /// <summary>A new TypeScript version: a profile that extends ts7's and changes what differs.</summary>
    [TestMethod]
    public void ANewLanguageVersionExtendsAnother()
    {
        var pack = new TypeScriptPack([new Ts8VitestProfile()]);
        Assert.AreEqual("ts7", pack.DefaultVersion, "Adding a version leaves the default alone.");
        var plan = Fixtures.PlanResult("ts8", pack);
        StringAssert.Contains(plan.Content("tsconfig.json"), "\"target\": \"es2030\"");
        StringAssert.Contains(plan.Content("package.json"), "\"typescript\": \"8.0.0\"");
        Assert.AreEqual("// TypeScript 8: \"RESULT:AC-MAP-001\"\n", plan.Content(Test));
        Assert.AreEqual(Fixtures.PlanResult().Content(CataloguePath), plan.Content(CataloguePath), "Every other template is ts7's.");
        Assert.AreEqual(Fixtures.PlanResult().Content(Test), Fixtures.PlanResult("ts7", pack).Content(Test), "ts7 is unchanged.");
    }

    public sealed class Ts8VitestProfile : Ts7VitestProfile
    {
        public override TypeScriptVersion Version { get; } = TypeScriptPack.Ts7 with { Name = "ts8", Target = "es2030", TypeScript = "8.0.0" };

        public override IReadOnlyList<FileTemplate<TypeScriptWorkspace>> Templates => Replace<ContractTest>(base.Templates, new Ts8ContractTest());

        private sealed class Ts8ContractTest : ContractTest
        {
            protected override Code Content(TypeScriptWorkspace workspace, AcceptanceCriterion criterion) =>
                Code.Of($"// TypeScript 8: {Literal(workspace.Model.QualifiedId(criterion))}");
        }
    }

    private sealed class TeamProfile : Ts7VitestProfile
    {
        public override IReadOnlyList<FileTemplate<TypeScriptWorkspace>> Templates =>
            [.. Replace<Catalogue>(Replace<ContractTest>(base.Templates, new TeamContractTest()), new TeamCatalogue()), new Readme()];

        private sealed class TeamContractTest : ContractTest
        {
            protected override Code Content(TypeScriptWorkspace workspace, AcceptanceCriterion criterion) => Code.Of($$"""
                // Our team's test
                import { {{Identifier(criterion.LocalId)}} } from {{Literal(workspace.RequirementsPackage)}};
                """);
        }

        private sealed class TeamCatalogue : Catalogue
        {
            protected override Code Header => Code.Of($"// Ours");
        }
    }

    private sealed class MistakenProfile : Ts7VitestProfile
    {
        public override IReadOnlyList<FileTemplate<TypeScriptWorkspace>> Templates => Replace<Readme>(base.Templates, new Readme());
    }

    private sealed class Readme : TypeScriptTemplate
    {
        // A RaC ID holds letters, digits and dashes only, so Markdown needs no escaping for it.
        public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) =>
            [File("README.md", Code.Of($"# {Code.Escaped(workspace.Model.Id)}"))];
    }
}
