using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Modeling;
using RaC.Scaffold.Model;
using Saga.Rac;

namespace RaC.Scaffold.Tests;

/// <summary>What the specification's criteria become before any language is involved.</summary>
[TestClass]
public sealed class ModelTests
{
    private static readonly ScaffoldModel Saga = ModelBuilder.Model(new SagaSpecification());

    private static AcceptanceCriterion Criterion(string id) => Saga.Criteria.Single(criterion => criterion.LocalId == id);

    [TestMethod]
    public void SagaKeepsItsFormalisms()
    {
        Assert.AreEqual("SAGA", Saga.Id);
        Assert.AreEqual("Process 7, Measure 2, Planned 2",
            string.Join(", ", Saga.Criteria.CountBy(criterion => criterion.Kind).OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} {pair.Value}")));
    }

    [TestMethod]
    public void APlannedCheckSaysWhatItNeeds()
    {
        var recovery = Criterion("AC-COMP-005");
        Assert.AreEqual("Durable stock store, restart and broker redelivery harness", recovery.Missing);
        StringAssert.EndsWith(Saga.Failure(recovery), " Missing: Durable stock store, restart and broker redelivery harness.");
        Assert.AreEqual("Latency measurements in the reference environment", Criterion("AC-COMP-003").Missing);
        Assert.IsNull(Criterion("AC-RES-001").Missing);
    }

    [TestMethod]
    public void AToggleGuardsItsCriteria()
    {
        Assert.AreEqual(new ToggleGuard("payment-retry", false), Criterion("AC-COMP-001").Guards.Single());
        Assert.AreEqual(new ToggleGuard("payment-retry", true), Criterion("AC-COMP-002").Guards.Single());
        Assert.IsEmpty(Criterion("AC-RES-001").Guards);
        Assert.AreEqual("FEAT-COMPENSATION", Criterion("AC-COMP-001").Feature);
    }

    [TestMethod]
    public void EveryPackWritesEveryExample()
    {
        // Builder's criteria only: the transformers of the other languages do not project the constructs of the library yet.
        foreach (var model in new[] { Saga, ModelBuilder.Criteria(new Builder.Rac.BuilderSpecification()) })
            foreach (var pack in Fixtures.BuiltIn.Packs)
                foreach (var profile in pack.Profiles)
                    CollectionAssert.AreEqual(model.Criteria.Select(model.QualifiedId).ToArray(),
                        profile.Plan(model).Files.Select(file => file.SourceId).OfType<string>().Order(StringComparer.Ordinal).ToArray(), $"{pack.Name}/{profile}");
    }

    [TestMethod]
    public void ASpecificationIsFoundInItsOutput()
    {
        using var directory = new TestDirectory();
        var project = Path.Combine(directory.Write("X.Rac/X.Rac.csproj", "<Project />").Write("X.Rac/X.cs", "").Root, "X.Rac", "X.Rac.csproj");
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => SpecLoader.FindAssembly(project)).Message, "is not built for Release. Run: dotnet build");

        foreach (var framework in new[] { "net9.0", "net10.0", "net99.0" }) directory.Write($"X.Rac/bin/Release/{framework}/X.Rac.dll", "");
        StringAssert.EndsWith(SpecLoader.FindAssembly(project), Path.Combine("net10.0", "X.Rac.dll"), "The latest one that this process can load.");
        StringAssert.EndsWith(SpecLoader.FindAssembly(project, framework: "net9.0"), Path.Combine("net9.0", "X.Rac.dll"));

        Assert.AreEqual(SpecLoader.FindAssembly(project), SpecLoader.FindAssembly(Path.GetDirectoryName(project)!), "The folder of the project.");
        StringAssert.Contains(Assert.ThrowsExactly<FileNotFoundException>(() => SpecLoader.FindAssembly(directory.Root)).Message, "holds no project");
        directory.Write("X.Rac/Y.Rac.csproj", "<Project />");
        StringAssert.Contains(Assert.ThrowsExactly<FileNotFoundException>(() => SpecLoader.FindAssembly(Path.GetDirectoryName(project)!)).Message,
            "holds several projects. Give one of them: X.Rac.csproj, Y.Rac.csproj.");
        File.Delete(Path.Combine(directory.Root, "X.Rac", "Y.Rac.csproj"));

        File.SetLastWriteTimeUtc(Path.Combine(directory.Root, "X.Rac", "X.cs"), DateTime.UtcNow.AddMinutes(1));
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => SpecLoader.FindAssembly(project)).Message, "X.cs is newer than X.Rac.dll");
    }

    [TestMethod]
    public void ABuiltSpecificationIsLoadedOnItsOwn()
    {
        var loaded = SpecLoader.Load(typeof(SagaSpecification).Assembly.Location);
        Assert.AreNotEqual(typeof(SagaSpecification), loaded.GetType(), "It has its own load context.");
        Assert.AreEqual("SAGA", ModelBuilder.Criteria(loaded).Id);
        Assert.AreEqual(ModelBuilder.Product(new SagaSpecification()).Describe(), ModelBuilder.Product(loaded).Describe());
        // Its names, and the product that it uses with them, come from its own load context too.
        Assert.AreEqual(ModelBuilder.Product(new Builder.Rac.BuilderSpecification()).Describe(),
            ModelBuilder.Product(SpecLoader.Load(typeof(Builder.Rac.BuilderSpecification).Assembly.Location)).Describe());
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => SpecLoader.Load(typeof(ModelTests).Assembly.Location)).Message, "has 0 specifications");
    }
}
