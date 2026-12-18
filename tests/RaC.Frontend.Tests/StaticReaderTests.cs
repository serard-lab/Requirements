using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RaC.Frontend.Tests;

[TestClass]
public sealed class StaticReaderTests
{
    private const string Specification = Fixture.Usings + """
        namespace Fixture.Rac;

        [Spec("0.1.0", Style.Simple, Assurance.Standard)]
        public sealed class FixtureSpecification : Specification
        {
            public override Type Subject => typeof(Product);
            public override IReadOnlyList<Operation> Operations => [Operation.Bind((Product p) => p.Run()).For<FEAT_RUN>()];
        }

        public sealed class Product { public int Run() => 1; }

        public sealed class Flag : Toggle
        {
            public override string Key => "flag";
            public override bool Default => false;
            public override DateOnly Expires => new(2030, 1, 1);
        }

        public sealed class FEAT_RUN : Feature, ISatisfies<REQ_001_Run_When_Enabled>
        {
            public override string Title => "Run";
        }

        public sealed class REQ_001_Run_When_Enabled : FunctionalRequirement
        {
            public override string Statement => "The product shall run when the flag is on.";
            public override Intent Intent => new(Why: "Fixture");
            public override Applicability Applicability => APPLICABILITY;
        }
        """;

    private static Fixture Create(string applicability, string extra = "") =>
        new(("Fixture.Specification.cs", Specification.Replace("APPLICABILITY", applicability) + extra));

    [TestMethod]
    public async Task ReadsConstantApplicability()
    {
        using var fixture = Create("Applicability.When<Flag>(false) with { Environments = [\"ci\"] }");
        var model = await fixture.ReadAsync();
        Assert.IsEmpty(model.Diagnostics, string.Join("\n", model.Diagnostics));
        Assert.IsTrue(model.Graph.Out("FIXTURE:REQ-001").Any(e => e is { Relation: "whenDisabled", To: "FIXTURE:TOGGLE:Flag" }));
        Assert.IsTrue(model.Graph.Out("FIXTURE:FEAT-RUN").Any(e => e is { Relation: "boundTo" } or { Relation: "satisfies", To: "FIXTURE:REQ-001" }));
        Assert.IsTrue(model.Graph.Out("FIXTURE:FEAT-RUN").Any(e => e is { Relation: "boundTo", To: "FIXTURE:OP-RUN" }));
    }

    [TestMethod]
    public async Task ReportsApplicabilityThatOnlyRunningCouldRead()
    {
        using var fixture = Create("Rules.When()",
            "\npublic static class Rules { public static Applicability When() => Applicability.When<Flag>(); }\n");
        var model = await fixture.ReadAsync();
        var diagnostic = model.Diagnostics.Single();
        Assert.AreEqual("RAC307", diagnostic.Id);
        Assert.AreEqual("examples/Fixture/Fixture.Rac/Fixture.Specification.cs", diagnostic.File);
        var line = File.ReadAllLines(fixture.PathOf("Fixture.Specification.cs"))[diagnostic.Line];
        Assert.AreEqual("Rules.When()", line.Substring(diagnostic.Column, diagnostic.Length));
        Assert.IsFalse(model.Graph.Out("FIXTURE:REQ-001").Any(e => e.Relation is "whenEnabled" or "whenDisabled"), "A guessed toggle edge");
    }

    [TestMethod]
    public async Task DigestsIgnoreTrivia()
    {
        using var fixture = Create("Applicability.Always");
        var before = (await fixture.ReadAsync()).Digests["FIXTURE:FEAT-RUN"];
        var document = fixture.Workspace.Solution.Projects.Single().Documents.Single();
        var text = await document.GetTextAsync();
        var commented = text.ToString().Replace("public override string Title => \"Run\";", "// A comment.\n    public override string Title =>   \"Run\";");
        Assert.IsTrue(fixture.Workspace.Workspace.TryApplyChanges(document.WithText(Microsoft.CodeAnalysis.Text.SourceText.From(commented)).Project.Solution));
        Assert.AreEqual(before, (await fixture.ReadAsync()).Digests["FIXTURE:FEAT-RUN"]);
        var changed = commented.Replace("\"Run\"", "\"Walk\"");
        document = fixture.Workspace.Solution.Projects.Single().Documents.Single();
        Assert.IsTrue(fixture.Workspace.Workspace.TryApplyChanges(document.WithText(Microsoft.CodeAnalysis.Text.SourceText.From(changed)).Project.Solution));
        Assert.AreNotEqual(before, (await fixture.ReadAsync()).Digests["FIXTURE:FEAT-RUN"]);
    }

    [TestMethod]
    public async Task ReadsTheExamplesWithoutLoadingThem()
    {
        var (snapshot, model) = await StaticTrace.ReadAsync(Fixture.Repository(), Fixture.Configuration, Fixture.Framework, verify: false);
        Assert.IsEmpty(model.Diagnostics, string.Join("\n", model.Diagnostics));
        Assert.IsTrue(snapshot.Edges.Any(e => e is { From: "SAGA:FEAT-PAYMENT-RETRY", Relation: "controlledBy", To: "SAGA:TOGGLE:RetrySwitch" }));
        Assert.IsTrue(snapshot.Edges.Any(e => e is { From: "SAGA:REQ-006", Relation: "whenEnabled", To: "SAGA:TOGGLE:RetrySwitch" }));
        Assert.IsTrue(snapshot.Edges.Any(e => e is { From: "SAGA:AC-COMP-003", Relation: "exercises", To: "SAGA:TEST:AC-COMP-001" }));
        Assert.IsTrue(snapshot.Edges.Any(e => e is { From: "SAGA:CONTEXT:OrderContext.PaymentRetry", Relation: "declaredOn" }));
        string[] examples = ["Result.Rac", "Builder.Rac", "Saga.Rac", "Result.CSharp", "Builder.CSharp", "Saga.CSharp", "Saga.Tests", "RaC.Sdk"];
        var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name!).Intersect(examples).ToArray();
        Assert.IsEmpty(loaded, "Loaded: " + string.Join(", ", loaded));
    }

    // A comment leaves every result current. A change to OrderSaga.Handle makes the Saga tests' results stale, as they
    // call it, and leaves those of the other examples current.
    [TestMethod]
    public async Task EvidenceRestsOnTheDigestsOfWhatItChecksAndCalls()
    {
        var root = Fixture.Repository();
        using var workspace = ManifestWorkspace.Load(root, Manifest.ForSpecifications(Manifest.Discover(root, Fixture.Configuration, Fixture.Framework)), verify: false);
        var before = await StaticReader.ReadAsync(workspace, requireNoErrors: true);
        var saga = before.Sites.Where(s => s.Declaration && s.File.StartsWith("tests/Saga.Tests/", StringComparison.Ordinal)).Select(s => s.Id).Distinct().ToArray();
        Assert.HasCount(3, saga);
        foreach (var test in saga) CollectionAssert.Contains(EvidenceBasis.Of(before.Graph, test).ToArray(), "SAGA:OP-HANDLE");
        var others = before.Graph.Nodes.Where(n => n.Kind == "test" && !n.Id.StartsWith("SAGA:", StringComparison.Ordinal)).Select(n => n.Id).ToArray();
        Assert.IsNotEmpty(others);

        var path = Path.Combine(root, "examples", "Saga", "Saga.CSharp", "OrderSaga.cs");
        var document = workspace.Solution.Projects.SelectMany(p => p.Documents).First(d => string.Equals(d.FilePath, path, StringComparison.OrdinalIgnoreCase));
        var text = (await document.GetTextAsync()).ToString();
        async Task<StaticModel> ReadWithAsync(string changed)
        {
            var solution = workspace.Solution;
            foreach (var id in solution.GetDocumentIdsWithFilePath(document.FilePath))
                solution = solution.WithDocumentText(id, Microsoft.CodeAnalysis.Text.SourceText.From(changed));
            Assert.IsTrue(workspace.Workspace.TryApplyChanges(solution));
            return await StaticReader.ReadAsync(workspace, requireNoErrors: true);
        }
        bool Current(StaticModel model, string test) => EvidenceBasis.Of(before.Graph, test).All(id => model.Digests.GetValueOrDefault(id) == before.Digests.GetValueOrDefault(id));

        var commented = await ReadWithAsync(text.Replace("        switch (message)", "        // A comment.\n        switch (message)"));
        Assert.IsTrue(saga.Concat(others).All(test => Current(commented, test)));
        var changed = await ReadWithAsync(text.Replace("reserved = true;", "reserved = !false;"));
        Assert.IsTrue(saga.All(test => !Current(changed, test)));
        Assert.IsTrue(others.All(test => Current(changed, test)));
    }
}
