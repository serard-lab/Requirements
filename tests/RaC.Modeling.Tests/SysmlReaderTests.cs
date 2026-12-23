using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;

namespace RaC.Modeling.Tests;

/// <summary>M0: the Saga system is read from text alone, and what is wrong in a text is said where it is.</summary>
[TestClass]
public sealed class SysmlReaderTests
{
    private static string Messages(SysmlModel model) => string.Join("\n", model.Diagnostics);

    private static SysmlDiagnostic Single(SysmlModel model, string code) =>
        model.Diagnostics.Count(diagnostic => diagnostic.Code == code) == 1 ? model.Diagnostics.Single(diagnostic => diagnostic.Code == code)
            : throw new AssertFailedException($"One {code} was expected:\n{Messages(model)}");

    [TestMethod]
    public void TheSagaSystemResolvesWithoutAProductProject()
    {
        var model = SysmlReader.Read(Fixtures.SagaFiles());
        Assert.AreEqual("", Messages(model));

        var orders = model.Ids["part-orders"];
        Assert.AreEqual("Saga::OrderSystem::orders", orders.QualifiedName);
        Assert.AreEqual("def-order-coordinator", orders.Type!.Id);
        Assert.AreEqual("part def", orders.Type.Keyword);

        // An import that the package publishes: Saga gives the messages their short names.
        Assert.AreEqual("SagaMessages::RequestPayment", model.Find("Saga::PaymentPort::request")!.Type!.QualifiedName);
        Assert.AreEqual("ScalarValues::Integer", model.Ids["request-payment-attempt"].Type!.QualifiedName);
        Assert.IsTrue(model.Ids["request-payment-attempt"].Type!.IsLibrary);
        Assert.AreEqual("1 for the first request of an order, 2 for its retry.", model.Ids["request-payment-attempt"].Documentation);
    }

    [TestMethod]
    public void AFlowKeepsThePathOfEachEnd()
    {
        var model = SysmlReader.Read(Fixtures.SagaFiles());
        var flow = model.Ids["flow-request-payment"];
        Assert.AreEqual("item-request-payment", flow.Payload!.Id);
        Assert.AreEqual("orders.payment.request", flow.Source!.ToString());
        Assert.AreEqual("payments.orders.request", flow.Target!.ToString());
        CollectionAssert.AreEqual(new[] { "part-orders", "order-coordinator-payment", "payment-port-request" }, flow.Source.Steps.Select(step => step.Id).ToArray());
        // Both ends are the same feature of the port definition. The port of the adapter is conjugated, which reverses it.
        Assert.AreSame(flow.Source.Last, flow.Target.Last);
        Assert.AreEqual("out", flow.Source.Last.Direction);
        Assert.IsFalse(flow.Source.Steps[1].IsConjugated);
        Assert.IsTrue(flow.Target.Steps[1].IsConjugated);
    }

    [TestMethod]
    public void AllocationSatisfactionAndVerificationAreDistinctLinks()
    {
        var model = SysmlReader.Read(Fixtures.SagaFiles());
        var facts = SysmlFacts.Of(model);
        CollectionAssert.Contains(facts.ToArray(), "allocate Saga::OrderSystem::handlePaymentRejection Saga::OrderSystem::orders");
        CollectionAssert.Contains(facts.ToArray(), "allocate Saga::OrderSystem::releaseReservedStock Saga::OrderSystem::inventory");
        CollectionAssert.Contains(facts.ToArray(), "satisfy Saga::retryRejectedPaymentOnce Saga::OrderSystem::handlePaymentRejection");
        CollectionAssert.Contains(facts.ToArray(), "verify Saga::retryOnlyOnce Saga::retryRejectedPaymentOnce");
        CollectionAssert.Contains(facts.ToArray(), "metadata Saga::OrderSystem::handlePaymentRejection Rac::Call operation=SAGA:OP-HANDLE");

        var requirement = model.Ids["SAGA:REQ-006"];
        Assert.AreEqual("REQ-006", requirement.ShortName);
        Assert.AreEqual("Where payment retry is enabled, the system shall retry once before treating rejection as final.", requirement.Documentation);
        Assert.AreEqual("def-order-system", requirement.Members.Single(member => member.Keyword == "subject").Type!.Id);
    }

    [TestMethod]
    public void AnUnresolvedTypeIsAnErrorAtItsName()
    {
        var model = SysmlReader.Read(Fixtures.SagaFiles(Fixtures.SagaSystem, text => text.ReplaceOnce("part payments : PaymentAdapter {", "part payments : PaymentGateway {")));
        var error = Single(model, "sysml-unresolved");
        Assert.AreEqual(DiagnosticSeverity.Error, error.Severity);
        StringAssert.Contains(error.Message, "'PaymentGateway' cannot be resolved in Saga::OrderSystem");
        Assert.AreEqual(Fixtures.SagaSystem, error.Span.File);
        var lines = Fixtures.SagaText(Fixtures.SagaSystem).Split('\n');
        var line = Array.FindIndex(lines, text => text.Contains("part payments :", StringComparison.Ordinal));
        Assert.AreEqual((line + 1, lines[line].IndexOf("PaymentAdapter", StringComparison.Ordinal) + 1, "PaymentGateway".Length), (error.Span.Line, error.Span.Column, error.Span.Length));
        Assert.AreEqual($"{Fixtures.SagaSystem}({error.Span.Line},{error.Span.Column})", error.Span.ToString());
    }

    [TestMethod]
    public void TwoElementsWithOnePersistentIdAreAnErrorAtTheSecond()
    {
        var model = SysmlReader.Read(Fixtures.SagaFiles(Fixtures.SagaSystem, text => text.ReplaceOnce("\"part-payments\"", "\"part-orders\"")));
        var error = Single(model, "sysml-duplicate-id");
        StringAssert.Contains(error.Message, "'part-orders' is already bound to Saga::OrderSystem::orders, at models/system/Saga.sysml(");
        var text = Fixtures.SagaText(Fixtures.SagaSystem);
        Assert.AreEqual(text.IndexOf("\"part-payments\"", StringComparison.Ordinal), error.Span.Start);
        // The first element keeps the ID, and the second one has none.
        Assert.AreEqual("Saga::OrderSystem::orders", model.Ids["part-orders"].QualifiedName);
        Assert.IsNull(model.Find("Saga::OrderSystem::payments")!.Id);
    }

    [TestMethod]
    public void ARequirementIsClassifiedWithTheLiteralsOfRacSdk()
    {
        var model = Fixtures.Read("""
                requirement good { @Requirement { kind = Kind::Quality; quality = Quality::Reliability; priority = Priority::Must; version = "1.2"; } }
                requirement wrongEnumeration { @Requirement { priority = Level::Software; } }
                requirement notALiteral { @Requirement { priority = "Must"; } }
                requirement notAString { @Requirement { version = Priority::Must; } }
                requirement unknown { @Requirement { priority = Priority::Maybe; } }
                part def NotARequirement { @Requirement { priority = Priority::Must; } }
            """);
        CollectionAssert.AreEqual(new[] { "sysml-metadata", "sysml-metadata", "sysml-metadata", "sysml-unresolved", "sysml-metadata" },
            model.Diagnostics.Select(diagnostic => diagnostic.Code).ToArray(), Messages(model));
        var good = model.Find("Test::good")!;
        var priority = good.MetadataValue(SysmlReader.RequirementMetadata, "priority")!;
        Assert.AreEqual(SysmlValueKind.Reference, priority.Kind);
        Assert.AreEqual("Priority::Must", priority.Text);
        Assert.AreEqual("Rac::Priority::Must", priority.Target!.QualifiedName);
        Assert.AreEqual("1.2", good.MetadataValue(SysmlReader.RequirementMetadata, "version")!.Text);
    }

    [TestMethod]
    public void AnIdMustBeWrittenAsOne()
    {
        var model = Fixtures.Read("""
                part def A { @Id { id = "has a space"; } }
                part def B { @Id { id = 3; } }
                part def C { @Id; }
                part def D { @Id { id = "d-1"; } @Id { id = "d-2"; } }
            """);
        CollectionAssert.AreEqual(new[] { "sysml-invalid-id", "sysml-metadata", "sysml-metadata", "sysml-duplicate-id" }, model.Diagnostics.Select(diagnostic => diagnostic.Code).ToArray(), Messages(model));
        Assert.AreEqual("Test::A", model.Find("Test::A")!.Identity);
        Assert.AreEqual("d-1", model.Find("Test::D")!.Identity);
    }

    [TestMethod]
    public void AKeywordIsNotAName()
    {
        var model = Fixtures.Read("    metadata def Message { attribute flow : String; }\n    part def After;");
        var error = Single(model, "sysml-syntax");
        StringAssert.Contains(error.Message, "'flow' is a keyword of SysML");
        Assert.AreEqual((4, 38), (error.Span.Line, error.Span.Column));
        // The rest of the file is still read.
        Assert.IsNotNull(model.Find("Test::After"));
    }

    [TestMethod]
    public void WhatIsOutsideTheSubsetStaysAtTheSource()
    {
        var model = Fixtures.Read("""
                part def Engine {
                    state def Running { entry action start; do action run; }
                    exhibit state running : Running;
                    part cylinder : Cylinder [4..6] ordered;
                }
                part def Cylinder;
                connection def Link { end part a : Engine; end part b : Cylinder; }
            """);
        Assert.IsFalse(model.HasErrors, Messages(model));
        CollectionAssert.AreEqual(new[] { "entry action", "do action", "connection def" }, model.Elements().Select(element => element.Skipped).OfType<string>().ToArray());
        Assert.IsTrue(model.Diagnostics.All(diagnostic => diagnostic is { Code: "sysml-unsupported", Severity: DiagnosticSeverity.Information }));
        Assert.AreEqual(new SysmlMultiplicity(4, 6, true, true, true), model.Find("Test::Engine::cylinder")!.Multiplicity);
        Assert.AreEqual(SysmlMultiplicity.One, model.Find("Test::Engine")!.Multiplicity);
    }

    [TestMethod]
    public void TwoUsagesOfOneDefinitionStayDistinct()
    {
        var model = Fixtures.Read("""
                port def Feed { out item reading : Reading; }
                item def Reading;
                part def Sensor { port feed : Feed; }
                part def Station {
                    part indoor : Sensor { @Id { id = "part-indoor"; } }
                    part outdoor : Sensor { @Id { id = "part-outdoor"; } }
                    part display : Display;
                    flow of Reading from indoor.feed.reading to display.indoor.reading;
                    flow of Reading from outdoor.feed.reading to display.outdoor.reading;
                }
                part def Display { port indoor : ~Feed; port outdoor : ~Feed; }
            """);
        Assert.AreEqual("", Messages(model));
        var flows = model.Elements().Where(element => element.Keyword == "flow").ToArray();
        Assert.AreSame(flows[0].Source!.Last, flows[1].Source!.Last);
        Assert.AreSame(flows[0].Source!.Steps[1], flows[1].Source!.Steps[1]);
        CollectionAssert.AreEqual(new[] { "part-indoor", "part-outdoor" }, flows.Select(flow => flow.Source!.Steps[0].Id).ToArray());
        Assert.AreSame(model.Ids["part-indoor"].Type, model.Ids["part-outdoor"].Type);
    }

    [TestMethod]
    public void NamesResolveThroughImportsAliasesAndSpecialization()
    {
        var model = SysmlReader.Read(
        [
            new("A.sysml", """
                package Units {
                    package Inner { attribute def Celsius :> ScalarValues::Real; }
                    private attribute def Hidden;
                    alias Degrees for Inner::Celsius;
                }
                package Base { part def Device { attribute serial : ScalarValues::String; } }
                """),
            new("B.sysml", """
                package Plant {
                    private import Units::**;
                    private import Base::Device;
                    part def Probe :> Device { attribute reading : Celsius; attribute other : Units::Degrees; }
                    part probe : Probe;
                    part def Bad { attribute a : Hidden; attribute b : Units::Hidden; attribute c : Base::Missing; }
                    flow from probe.serial to probe.missing;
                }
                """)
        ]);
        Assert.AreEqual("Units::Inner::Celsius", model.Find("Plant::Probe::reading")!.Type!.QualifiedName);
        Assert.AreEqual("Units::Inner::Celsius", model.Find("Plant::Probe::other")!.Type!.QualifiedName);
        Assert.IsTrue(model.Find("Plant::Probe")!.ConformsTo(model.Find("Base::Device")!));
        CollectionAssert.AreEqual(new[] { "reading", "other", "serial" }, model.Find("Plant::probe")!.Features().Select(feature => feature.Name).ToArray());
        CollectionAssert.AreEqual(new[]
        {
            "B.sysml(6,34): error: sysml-unresolved: 'Hidden' cannot be resolved in Plant::Bad. Declare it, or import the package that declares it.",
            "B.sysml(6,63): error: sysml-unresolved: 'Hidden' is not a member of Units.",
            "B.sysml(6,91): error: sysml-unresolved: 'Missing' is not a member of Base.",
            "B.sysml(7,37): error: sysml-unresolved: 'missing' is not a feature of Plant::probe, which is a Plant::Probe."
        }, model.Diagnostics.Select(diagnostic => diagnostic.ToString()).ToArray(), Messages(model));
    }

    [TestMethod]
    public void ASyntaxErrorDoesNotHideTheRestOfTheFile()
    {
        var model = Fixtures.Read("    part def A { attribute x : String }\n    part def B;\n    part def A;\n}");
        CollectionAssert.AreEqual(new[] { "sysml-syntax", "sysml-duplicate-name", "sysml-syntax" }, model.Diagnostics.Select(diagnostic => diagnostic.Code).ToArray(), Messages(model));
        StringAssert.Contains(model.Diagnostics[0].Message, "';' or '{' is expected here, not '}'");
        StringAssert.Contains(model.Diagnostics[2].Message, "This } closes nothing");
        Assert.IsNotNull(model.Find("Test::B"));
    }

    [TestMethod]
    public void EveryNameThatResolvesIsRecordedWithItsPlace()
    {
        var model = SysmlReader.Read(Fixtures.SagaFiles());
        var attempt = model.Ids["payment-rejected-attempt"];
        var rejected = model.Ids["item-payment-rejected"];
        // The port, the action, the flow, four messages and three transitions name it: what a rename must change with the declaration.
        var uses = model.References.Where(reference => reference.Target == rejected).ToArray();
        Assert.AreEqual(10, uses.Length);
        Assert.IsTrue(uses.All(use => use.Span is { File: Fixtures.SagaSystem, Length: 15 }));
        Assert.AreEqual(0, model.References.Count(reference => reference.Target == attempt));
        Assert.AreEqual("attempt", Fixtures.SagaText(Fixtures.SagaMessages).Substring(attempt.NameSpan.Start, attempt.NameSpan.Length));
    }

    [TestMethod]
    public void TheWorkspaceHoldsTheLibraryThatRacShips()
    {
        Assert.AreEqual(SysmlReader.RacLibrary().Text, Fixtures.SagaText(Fixtures.RacLibrary));
    }
}
