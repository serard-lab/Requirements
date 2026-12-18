using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Frontend.Edits;
using RaC.Graph;

namespace RaC.Frontend.Tests;

[TestClass]
public sealed class ConceptEditsTests
{
    private const string File = "Fixture.Specification.cs";

    private const string Specification = Fixture.Usings + """
        namespace Fixture.Rac;

        [Spec("0.1.0", Style.Simple, Assurance.Standard)]
        public sealed class FixtureSpecification : Specification
        {
            public override Type Subject => typeof(Product);
            public override IReadOnlyList<Operation> Operations => [Operation.Bind((Product p) => p.Run()).For<FEAT_RUN>()];
        }

        public sealed class Product { public int Run() => 1; }

        public sealed class FEAT_RUN : Feature,
            ISatisfies<REQ_001_Run_When_Enabled>
        {
            public override string Title => "Run";
        }

        public sealed class FEAT_WALK : Feature
        {
            public override string Title => "Walk";
        }

        public sealed class REQ_001_Run_When_Enabled : FunctionalRequirement
        {
            public override string Statement => "The product shall run.";
            public override Intent Intent => new(Why: "Fixture");
        }

        public sealed class REQ_002_Walk : FunctionalRequirement
        {
            public override string Statement => "The product shall walk.";
            public override Intent Intent => new(Why: "Fixture");
        }
        """;

    private static Fixture Create(string text = Specification, params (string, string)[] more) => new([(File, text), .. more]);

    // Applies an operation on the solution of a fresh read, then makes the result the workspace's text.
    private static async Task<EditResult> EditAsync(Fixture fixture, EditOperation operation)
    {
        var solution = fixture.Workspace.Solution;
        var model = await fixture.ReadAsync();
        var result = await ConceptEdits.ApplyAsync(solution, model, operation);
        if (result.Solution != null) Assert.IsTrue(fixture.Workspace.Workspace.TryApplyChanges(result.Solution));
        return result;
    }

    private static async Task<string> TextAsync(Fixture fixture, string name = File) =>
        (await fixture.Workspace.Solution.Projects.Single().Documents.Single(d => d.Name == name).GetTextAsync()).ToString();

    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public async Task AddingThenRemovingGivesBackTheBytes(string eol)
    {
        var original = Specification.ReplaceLineEndings(eol);
        using var fixture = Create(original);
        var walk = new Edge("FIXTURE:FEAT-WALK", "satisfies", "FIXTURE:REQ-002");
        var added = await EditAsync(fixture, EditOperation.Add(walk));
        Assert.IsNull(added.Refusal, added.Refusal);
        StringAssert.Contains(await TextAsync(fixture), "public sealed class FEAT_WALK : Feature, ISatisfies<REQ_002_Walk>" + eol);
        Assert.AreEqual(EditOperation.Remove(walk), added.Inverse);

        // A base list with one entry per line gets one more line, at the same indentation.
        var run = new Edge("FIXTURE:FEAT-RUN", "satisfies", "FIXTURE:REQ-002");
        Assert.IsNull((await EditAsync(fixture, EditOperation.Add(run))).Refusal);
        StringAssert.Contains(await TextAsync(fixture), "    ISatisfies<REQ_001_Run_When_Enabled>," + eol + "    ISatisfies<REQ_002_Walk>" + eol + "{");

        Assert.IsTrue((await fixture.ReadAsync()).Graph.Out("FIXTURE:FEAT-WALK").Contains(walk));
        Assert.IsNull((await EditAsync(fixture, EditOperation.Remove(run))).Refusal);
        Assert.IsNull((await EditAsync(fixture, added.Inverse!)).Refusal);
        Assert.AreEqual(original, await TextAsync(fixture));
    }

    [TestMethod]
    public async Task RemovesAnEntryWhateverItsSpelling()
    {
        var text = Specification.Replace("public sealed class FEAT_WALK : Feature\n",
            "public sealed class FEAT_WALK : Feature, /* walking */ RaC.Sdk.ISatisfies<Fixture.Rac.REQ_002_Walk>\n");
        var fly = "using Run = Fixture.Rac.REQ_001_Run_When_Enabled;\n" + Fixture.Usings +
            "namespace Fixture.Rac;\n\npublic sealed class FEAT_FLY : Feature, ISatisfies<Run> { public override string Title => \"Fly\"; }\n";
        using var fixture = Create(text, ("Fly.cs", fly));
        Assert.IsNull((await EditAsync(fixture, EditOperation.Remove(new("FIXTURE:FEAT-WALK", "satisfies", "FIXTURE:REQ-002")))).Refusal);
        StringAssert.Contains(await TextAsync(fixture), "public sealed class FEAT_WALK : Feature\n");
        Assert.IsNull((await EditAsync(fixture, EditOperation.Remove(new("FIXTURE:FEAT-FLY", "satisfies", "FIXTURE:REQ-001")))).Refusal);
        StringAssert.Contains(await TextAsync(fixture, "Fly.cs"), "public sealed class FEAT_FLY : Feature {");
    }

    [TestMethod]
    public async Task AddsToThePartialDeclarationThatHasABaseList()
    {
        var text = Specification.Replace("public sealed class FEAT_WALK : Feature", "public sealed partial class FEAT_WALK : Feature");
        using var fixture = Create(text, ("Walk.cs", Fixture.Usings + "namespace Fixture.Rac;\n\npublic sealed partial class FEAT_WALK\n{\n}\n"));
        Assert.IsNull((await EditAsync(fixture, EditOperation.Add(new("FIXTURE:FEAT-WALK", "satisfies", "FIXTURE:REQ-002")))).Refusal);
        StringAssert.Contains(await TextAsync(fixture), "partial class FEAT_WALK : Feature, ISatisfies<REQ_002_Walk>");
        StringAssert.Contains(await TextAsync(fixture, "Walk.cs"), "partial class FEAT_WALK\n{");
    }

    [TestMethod]
    public async Task MovesARelationInPlace()
    {
        using var fixture = Create();
        var before = new Edge("FIXTURE:FEAT-RUN", "satisfies", "FIXTURE:REQ-001");
        var after = new Edge("FIXTURE:FEAT-RUN", "satisfies", "FIXTURE:REQ-002");
        var moved = await EditAsync(fixture, new("moveRelation", Before: before, After: after));
        Assert.IsNull(moved.Refusal, moved.Refusal);
        StringAssert.Contains(await TextAsync(fixture), "FEAT_RUN : Feature,\n    ISatisfies<REQ_002_Walk>\n{");
        Assert.IsNull((await EditAsync(fixture, moved.Inverse!)).Refusal);
        Assert.AreEqual(Specification, await TextAsync(fixture));
    }

    [TestMethod]
    public async Task RefusesWhatTheRulesDoNotAllow()
    {
        using var fixture = Create();
        StringAssert.Contains((await EditAsync(fixture, EditOperation.Add(new("FIXTURE:REQ-001", "satisfies", "FIXTURE:FEAT-RUN")))).Refusal, "cannot declare");
        StringAssert.Contains((await EditAsync(fixture, EditOperation.Add(new("FIXTURE:FEAT-RUN", "satisfies", "FIXTURE:REQ-001")))).Refusal, "already declared");
        StringAssert.Contains((await EditAsync(fixture, EditOperation.Add(new("FIXTURE:FEAT-RUN", "boundTo", "FIXTURE:OP-RUN")))).Refusal, "derived from the code");
        Assert.AreEqual(Specification, await TextAsync(fixture));
    }

    [TestMethod]
    public async Task CreatesAConceptWithItsRealId()
    {
        using var fixture = Create();
        var created = await EditAsync(fixture, new("newConcept", Spec: "FIXTURE", Kind: "requirement", Name: "REQ_003_Jump", Text: "The product shall \"jump\"."));
        Assert.IsNull(created.Refusal, created.Refusal);
        Assert.AreEqual("FIXTURE:REQ-003", created.Id);
        var text = await TextAsync(fixture);
        StringAssert.Contains(text, "}\n\npublic sealed class REQ_003_Jump : FunctionalRequirement\n{\n    public override string Statement => \"The product shall \\\"jump\\\".\";");
        Assert.IsTrue(text.EndsWith("}\n\npublic sealed class REQ_003_Jump : FunctionalRequirement\n{\n    public override string Statement => \"The product shall \\\"jump\\\".\";\n\n" +
            "    public override Intent Intent => new(Why: \"State why this requirement exists.\");\n}", StringComparison.Ordinal), text);
        Assert.AreEqual("requirement", (await fixture.ReadAsync()).Graph["FIXTURE:REQ-003"].Kind);
        StringAssert.Contains((await EditAsync(fixture, new("newConcept", Spec: "FIXTURE", Kind: "requirement", Name: "REQ_Jump", Text: ""))).Refusal, "numbered ID");
        StringAssert.Contains((await EditAsync(fixture, new("newConcept", Spec: "FIXTURE", Kind: "feature", Name: "FEAT_RUN", Text: ""))).Refusal, "already declared");
    }

    [TestMethod]
    public async Task RenamesAndReportsWhatHappensToTheId()
    {
        using var fixture = Create();
        var kept = await EditAsync(fixture, new("rename", Id: "FIXTURE:REQ-001", Name: "REQ_001_Run"));
        Assert.IsNull(kept.Refusal, kept.Refusal);
        Assert.IsEmpty(kept.Ids!);
        Assert.AreEqual("FIXTURE:REQ-001", kept.Id);
        Assert.AreEqual(File, fixture.Workspace.Solution.Projects.Single().Documents.Single().Name, "Only a file named after the type is renamed.");
        StringAssert.Contains(await TextAsync(fixture), "ISatisfies<REQ_001_Run>");
        StringAssert.Contains(await TextAsync(fixture), "public sealed class REQ_001_Run : FunctionalRequirement");

        var changed = await EditAsync(fixture, new("rename", Id: "FIXTURE:FEAT-RUN", Name: "FEAT_SPRINT"));
        Assert.IsNull(changed.Refusal, changed.Refusal);
        CollectionAssert.AreEqual(new[] { new IdChange("FIXTURE:FEAT-RUN", "FIXTURE:FEAT-SPRINT") }, changed.Ids!.ToArray());
        StringAssert.Contains(await TextAsync(fixture), "For<FEAT_SPRINT>()");
        Assert.AreEqual(new EditOperation("rename", Id: "FIXTURE:FEAT-SPRINT", Name: "FEAT_RUN"), changed.Inverse);

        StringAssert.Contains((await EditAsync(fixture, new("rename", Id: "FIXTURE:FEAT-WALK", Name: "FEAT_SPRINT"))).Refusal, "already exists");
        StringAssert.Contains((await EditAsync(fixture, new("rename", Id: "FIXTURE:REQ-002", Name: "REQ_Walk"))).Refusal, "no valid ID");
        StringAssert.Contains((await EditAsync(fixture, new("rename", Id: "FIXTURE:REQ-002", Name: "class"))).Refusal, "C# identifier");
    }

    [TestMethod]
    public async Task RenamesTheFileNamedAfterTheType()
    {
        using var fixture = Create(Specification.Replace("""
            public sealed class FEAT_WALK : Feature
            {
                public override string Title => "Walk";
            }
            """, ""), ("FEAT_WALK.cs", Fixture.Usings + "namespace Fixture.Rac;\n\npublic sealed class FEAT_WALK : Feature\n{\n    public override string Title => \"Walk\";\n}\n"));
        var solution = fixture.Workspace.Solution;
        var model = await fixture.ReadAsync();
        var result = await ConceptEdits.ApplyAsync(solution, model, new("rename", Id: "FIXTURE:FEAT-WALK", Name: "FEAT_STROLL"));
        Assert.IsNull(result.Refusal, result.Refusal);
        var renamed = result.Solution!.GetChanges(solution).GetProjectChanges().Single().GetChangedDocuments()
            .Select(id => result.Solution.GetDocument(id)!).Single(d => d.Name != solution.GetDocument(d.Id)!.Name);
        Assert.AreEqual("FEAT_STROLL.cs", renamed.Name);
        Assert.AreEqual(fixture.PathOf("FEAT_STROLL.cs"), renamed.FilePath);
    }
}
