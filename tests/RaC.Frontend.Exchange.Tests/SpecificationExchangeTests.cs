using System.Text;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Frontend.Tests;
using RaC.Interchange.ReqIF;

namespace RaC.Frontend.Exchange.Tests;

/// <summary>
/// The requirements of a C# specification go to a requirements tool as ReqIF, and what the tool changed comes back as
/// reviewed proposals: the characters of one value, or a relation as the diagram writes it. The tool is played here by
/// edits of the XML, through LINQ to XML alone. The source is written with CR LF and a byte order mark, which stay.
/// </summary>
[TestClass]
public sealed class SpecificationExchangeTests
{
    private const string SourceFile = "Fixture.Specification.cs";
    private const string Spec = "FIXTURE";
    private const string Record = "examples/Fixture/Fixture.Rac/.rac-reqif.json";
    private const string Run = "FIXTURE:REQ-001", Walk = "FIXTURE:REQ-002";
    private static readonly DateTime AsOf = new(2026, 12, 20, 9, 30, 0, DateTimeKind.Utc);
    private static readonly XNamespace Reqif = "http://www.omg.org/spec/ReqIF/20110401/reqif.xsd";

    private const string Specification = Fixture.Usings + """
        namespace Fixture.Rac;

        [Spec("0.1.0", Style.Simple, Assurance.Standard)]
        public sealed class FixtureSpecification : Specification
        {
            public override Type Subject => typeof(Product);
            public override IReadOnlyList<Operation> Operations => [Operation.Bind((Product p) => p.Run()).For<FEAT_RUN>()];
        }

        public sealed class Product { public int Run() => 1; }

        public sealed class FEAT_RUN : Feature, ISatisfies<REQ_001_Run_When_Asked>
        {
            public override string Title => "Run";
        }

        public sealed class FEAT_WALK : Feature
        {
            public override string Title => "Walk";
        }

        public sealed class REQ_001_Run_When_Asked : FunctionalRequirement
        {
            public override string Title => "Run when asked";
            public override string Statement => "The product shall run when asked.";
            public override Intent Intent => new(Why: "Users ask it to run.");
            public override Classification Classification => new(Level.Software, Priority.Could);
        }

        public sealed class REQ_002_Walk : FunctionalRequirement
        {
            public override string Statement => "The product shall walk.";
            public override Intent Intent => new(Why: "Fixture");
        }

        public sealed record AC_RUN_001_Runs_Once() : AcceptanceId(
            Why: "Run once", When: "Asked twice", Where: "Product", How: "Count the runs.");

        [Id(typeof(AC_RUN_001_Runs_Once))]
        public sealed class RunsOnce : Process<FEAT_RUN>, IVerifies<REQ_001_Run_When_Asked>
        {
            public override void Verify(ExecutionScope scope) => Expect(new Product().Run() == 1);
        }
        """;

    // ---- The specification, the file and the tool ----

    // With CR LF and a byte order mark, as an editor on Windows saves it.
    private static Fixture Create(string text = Specification) => new((SourceFile, "\uFEFF" + text.ReplaceLineEndings("\r\n")));

    // Each command reads the sources as they are on disk, with the references of the build, as rac reqif does.
    private static async Task<T> WithAsync<T>(Fixture fixture, Func<ManifestWorkspace, StaticModel, Task<T>> action)
    {
        var (workspace, model) = await StaticTrace.OpenAsync(fixture.Root, "Release", "net10.0", verify: false);
        using (workspace) return await action(workspace, model);
    }

    private static string Exchange(Fixture fixture) => Path.Combine(fixture.Root, "exchange", "fixture.reqif");

    private static async Task<string> ExportAsync(Fixture fixture)
    {
        var result = await WithAsync(fixture, (workspace, model) => SpecificationExchange.ExportAsync(workspace, model, Spec, Exchange(fixture), AsOf));
        Assert.AreEqual(ExchangeStatus.Clean, result.Status, result.Message);
        return Exchange(fixture);
    }

    private static Task<SpecificationInspection> InspectAsync(Fixture fixture) =>
        WithAsync(fixture, (workspace, model) => SpecificationExchange.PreviewAsync(workspace, model, Spec, Exchange(fixture)));

    private static Task<ExchangeResult> ApplyAsync(Fixture fixture, string token, Action<string>? beforeWrite = null) =>
        WithAsync(fixture, (workspace, model) => SpecificationExchange.ApplyAsync(workspace, model, Spec, Exchange(fixture), token, beforeWrite));

    private static string Shown(SpecificationInspection inspection) =>
        string.Join("\n", inspection.Diagnostics.Select(diagnostic => diagnostic.ToString()).Concat(inspection.Findings.Select(finding => finding.ToString())).Append(inspection.Message ?? ""));

    private static byte[] Bytes(Fixture fixture) => File.ReadAllBytes(fixture.PathOf(SourceFile));

    // The source with one change, its byte order mark and its line ends kept.
    private static byte[] Changed(byte[] bytes, string before, string after)
    {
        var text = Encoding.UTF8.GetString(bytes);
        Assert.AreEqual(1, text.Split(before).Length - 1, $"'{before}' is not once in the source.");
        return Encoding.UTF8.GetBytes(text.Replace(before, after, StringComparison.Ordinal));
    }

    // The author changes the source after the export.
    private static void Author(Fixture fixture, string before, string after) => File.WriteAllBytes(fixture.PathOf(SourceFile), Changed(Bytes(fixture), before, after));

    /// <summary>The tool: it changes the file, and writes it back as XML.</summary>
    private static void Tool(Fixture fixture, Action<XDocument> edit)
    {
        var xml = XDocument.Load(Exchange(fixture));
        edit(xml);
        xml.Save(Exchange(fixture), SaveOptions.DisableFormatting);
    }

    private static string LongName(XDocument xml, string definition) => xml.Descendants()
        .Single(element => element.Name.LocalName.StartsWith("ATTRIBUTE-DEFINITION-", StringComparison.Ordinal) && element.Attribute("IDENTIFIER")?.Value == definition).Attribute("LONG-NAME")!.Value;

    private static string DefinitionOf(XElement value) => value.Element(Reqif + "DEFINITION")!.Elements().Single().Value.Trim();

    private static bool IsForeignId(XDocument xml, XElement value) =>
        value.Name.LocalName == "ATTRIBUTE-VALUE-STRING" && LongName(xml, DefinitionOf(value)) == ReqifProfile.ForeignId;

    // The SPEC-OBJECT that a ForeignID names.
    private static XElement Object(XDocument xml, string id) => xml.Descendants(Reqif + "SPEC-OBJECT")
        .Single(item => item.Element(Reqif + "VALUES")!.Elements().Any(value => IsForeignId(xml, value) && value.Attribute("THE-VALUE")?.Value == id));

    private static XElement? Value(XDocument xml, string id, string attribute) =>
        Object(xml, id).Element(Reqif + "VALUES")!.Elements().SingleOrDefault(value => LongName(xml, DefinitionOf(value)) == attribute);

    private static void Rename(XDocument xml, string id, string name) => Value(xml, id, "ReqIF.Name")!.SetAttributeValue("THE-VALUE", name);

    private static void Retext(XDocument xml, string id, string text) => Value(xml, id, "ReqIF.Text")!.Element(Reqif + "THE-VALUE")!.Elements().Single().Value = text;

    // Gives an enumeration attribute a literal, and adds the value when the object has none, as a tool does.
    private static void Choose(XDocument xml, string id, string attribute, string literal)
    {
        var item = Object(xml, id);
        var typeId = item.Element(Reqif + "TYPE")!.Elements().Single().Value.Trim();
        var type = xml.Descendants(Reqif + "SPEC-OBJECT-TYPE").Single(candidate => candidate.Attribute("IDENTIFIER")!.Value == typeId);
        var definition = type.Descendants(Reqif + "ATTRIBUTE-DEFINITION-ENUMERATION").Single(candidate => candidate.Attribute("LONG-NAME")!.Value == attribute);
        var datatypeId = definition.Element(Reqif + "TYPE")!.Elements().Single().Value.Trim();
        var datatype = xml.Descendants(Reqif + "DATATYPE-DEFINITION-ENUMERATION").Single(candidate => candidate.Attribute("IDENTIFIER")!.Value == datatypeId);
        var literalId = datatype.Descendants(Reqif + "ENUM-VALUE").Single(candidate => candidate.Attribute("LONG-NAME")!.Value == literal).Attribute("IDENTIFIER")!.Value;
        var value = Value(xml, id, attribute);
        if (value == null)
        {
            value = new XElement(Reqif + "ATTRIBUTE-VALUE-ENUMERATION",
                new XElement(Reqif + "DEFINITION", new XElement(Reqif + "ATTRIBUTE-DEFINITION-ENUMERATION-REF", definition.Attribute("IDENTIFIER")!.Value)), new XElement(Reqif + "VALUES"));
            item.Element(Reqif + "VALUES")!.Add(value);
        }
        value.Element(Reqif + "VALUES")!.ReplaceNodes(new XElement(Reqif + "ENUM-VALUE-REF", literalId));
    }

    private static string Identifier(XDocument xml, string id) => Object(xml, id).Attribute("IDENTIFIER")!.Value;

    private static IEnumerable<XElement> Relations(XDocument xml, string relation)
    {
        var type = xml.Descendants(Reqif + "SPEC-RELATION-TYPE").Single(candidate => candidate.Attribute("LONG-NAME")!.Value == relation).Attribute("IDENTIFIER")!.Value;
        return xml.Descendants(Reqif + "SPEC-RELATION").Where(item => item.Element(Reqif + "TYPE")!.Elements().Single().Value.Trim() == type);
    }

    private static string End(XElement relation, string end) => relation.Element(Reqif + end)!.Elements().Single().Value.Trim();

    // Relates two objects as a tool does: a new SPEC-RELATION of the type that the file already has, with its own identifier.
    private static void Relate(XDocument xml, string from, string relation, string to)
    {
        var copy = new XElement(Relations(xml, relation).First());
        copy.SetAttributeValue("IDENTIFIER", "_" + Guid.NewGuid().ToString("N"));
        copy.Element(Reqif + "SOURCE")!.Elements().Single().Value = Identifier(xml, from);
        copy.Element(Reqif + "TARGET")!.Elements().Single().Value = Identifier(xml, to);
        xml.Descendants(Reqif + "SPEC-RELATIONS").Single().Add(copy);
    }

    private static void Unrelate(XDocument xml, string from, string relation, string to) =>
        Relations(xml, relation).Single(item => End(item, "SOURCE") == Identifier(xml, from) && End(item, "TARGET") == Identifier(xml, to)).Remove();

    // ---- Reading the fields ----

    [TestMethod]
    public async Task ReadsTheFieldsOfARequirementWithThePlaceOfEachValue()
    {
        using var fixture = Create();
        var (concepts, notes) = await WithAsync(fixture, (workspace, model) => RequirementFields.ReadAsync(workspace, model, Spec));
        Assert.IsEmpty(notes, string.Join("\n", notes));
        var text = File.ReadAllText(fixture.PathOf(SourceFile));
        string At(ValuePlace place) => text.Substring(place.Start, place.Length);

        var run = concepts.Single(concept => concept.Id == Run).Fields;
        Assert.AreEqual("Run when asked", run[RequirementFields.Name].Value);
        Assert.AreEqual("\"Run when asked\"", At(run[RequirementFields.Name].Place!));
        Assert.AreEqual("The product shall run when asked.", run[RequirementFields.Text].Value);
        Assert.AreEqual(("Functional", false), (run[RequirementFields.Kind].Value, run[RequirementFields.Kind].Declared));
        Assert.AreEqual("Software", At(run[RequirementFields.Level].Place!));
        Assert.AreEqual("Could", At(run[RequirementFields.Priority].Place!));
        Assert.IsFalse(run[RequirementFields.Priority].Place!.IsString);
        Assert.AreEqual(("Active", false), (run[RequirementFields.Status].Value, run[RequirementFields.Status].Declared));
        Assert.AreEqual("\"Users ask it to run.\"", At(run[RequirementFields.Rationale].Place!));

        // What the class does not write is what RaC.Sdk gives, and has no place.
        var walk = concepts.Single(concept => concept.Id == Walk).Fields;
        Assert.AreEqual(("Walk", null), (walk[RequirementFields.Name].Value, walk[RequirementFields.Name].Place));
        Assert.AreEqual(("Component", null), (walk[RequirementFields.Level].Value, walk[RequirementFields.Level].Place));
        Assert.AreEqual(("Must", null), (walk[RequirementFields.Priority].Value, walk[RequirementFields.Priority].Place));

        var criterion = concepts.Single(concept => concept.Id == "FIXTURE:AC-RUN-001").Fields;
        Assert.AreEqual("Runs Once", criterion[RequirementFields.Name].Value);
        Assert.AreEqual("\"Count the runs.\"", At(criterion[RequirementFields.Text].Place!));
        Assert.AreEqual("Walk", concepts.Single(concept => concept.Id == "FIXTURE:FEAT-WALK").Fields[RequirementFields.Name].Value);
    }

    [TestMethod]
    public async Task AValueThatOnlyRunningGivesIsUnknownAndSaysWhy()
    {
        using var fixture = Create(Specification.Replace("\"The product shall walk.\"", "string.Concat(\"The product \", \"shall walk.\")"));
        var (concepts, notes) = await WithAsync(fixture, (workspace, model) => RequirementFields.ReadAsync(workspace, model, Spec));
        var text = concepts.Single(concept => concept.Id == Walk).Fields[RequirementFields.Text];
        Assert.AreEqual((null, null), (text.Value, text.Place));
        Assert.AreEqual("RAC307", notes.Single().Id);
        StringAssert.Contains(notes.Single().Message, "REQ_002_Walk.Statement must be a constant string");
    }

    // ---- Export ----

    [TestMethod]
    public async Task ExportWritesTheRequirementsWithWhatVerifiesAndSatisfiesThem()
    {
        using var fixture = Create();
        var path = await ExportAsync(fixture);
        var content = ReqifReader.Read(File.ReadAllBytes(path), false);
        Assert.IsFalse(content.HasErrors, string.Join("\n", content.Diagnostics));
        var document = content.Document!;
        CollectionAssert.AreEqual(new[] { "FIXTURE:AC-RUN-001", "FIXTURE:FEAT-RUN", "FIXTURE:FEAT-WALK", Run, Walk }, document.Objects.Select(item => item.Id).Order(StringComparer.Ordinal).ToArray());
        var run = document[Run]!;
        Assert.AreEqual(ObjectRole.Requirement, run.Role);
        Assert.AreEqual(("Run when asked", "REQ-001", "Functional", "Software", "Could", "Active"),
            (run[RequirementField.Name], run[RequirementField.ShortName], run[RequirementField.Kind], run[RequirementField.Level], run[RequirementField.Priority], run[RequirementField.Status]));
        Assert.AreEqual(Run, document["FIXTURE:FEAT-RUN"]![RequirementField.Of("satisfies")]);
        Assert.AreEqual(Run, document["FIXTURE:AC-RUN-001"]![RequirementField.Of("verifies")]);
        Assert.AreEqual(ObjectRole.Verification, document["FIXTURE:AC-RUN-001"]!.Role);
        Assert.IsNull(document["FIXTURE:FEAT-WALK"]![RequirementField.Of("satisfies")]);
        Assert.IsTrue(File.Exists(Path.Combine(fixture.Root, Record)));

        // The same requirements give the same bytes.
        var again = await WithAsync(fixture, (workspace, model) => SpecificationExchange.ExportAsync(workspace, model, Spec, path, AsOf));
        CollectionAssert.AreEqual(new[] { "unchanged", "unchanged" }, again.Written.Select(file => file.Action).ToArray());
        Assert.AreEqual(ExchangeStatus.Clean, (await InspectAsync(fixture)).Status);
    }

    [TestMethod]
    public async Task AnUnknownSpecificationIsRefusedWithTheKnownOnes()
    {
        using var fixture = Create();
        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            WithAsync(fixture, (workspace, model) => SpecificationExchange.ExportAsync(workspace, model, "SAGA", Exchange(fixture), AsOf)));
        StringAssert.Contains(error.Message, "The specifications are FIXTURE.");
    }

    // ---- Proposals ----

    [TestMethod]
    public async Task ANewTitleAndStatementOfTheToolChangeTheirLiteralsOnly()
    {
        using var fixture = Create();
        await ExportAsync(fixture);
        var before = Bytes(fixture);
        Tool(fixture, xml =>
        {
            Rename(xml, Run, "Run once when asked");
            Retext(xml, Run, "The product shall run once when asked, and say \"done\".");
        });
        var inspection = await InspectAsync(fixture);
        Assert.AreEqual(ExchangeStatus.Pending, inspection.Status, Shown(inspection));
        CollectionAssert.AreEqual(new[] { $"{Run}.name reqif-name@1.0.0", $"{Run}.text reqif-text@1.0.0" },
            inspection.Findings.Where(finding => finding.Kind == ExchangeFindingKind.Proposal).Select(finding => $"{finding.Subject} {finding.Rule}").ToArray(), Shown(inspection));
        Assert.HasCount(2, inspection.Edits);
        CollectionAssert.AreEqual(new[] { $"update examples/Fixture/Fixture.Rac/{SourceFile}", $"update {Record}" }, inspection.Files.Select(file => $"{file.Action} {file.Path}").ToArray());
        Assert.IsNotNull(inspection.Token);
        StringAssert.StartsWith(inspection.Token, "reqif:FIXTURE:");

        var applied = await ApplyAsync(fixture, inspection.Token!);
        Assert.AreEqual(ExchangeStatus.Clean, applied.Status, applied.Message);
        var expected = Changed(Changed(before, "\"Run when asked\"", "\"Run once when asked\""),
            "\"The product shall run when asked.\"", "\"The product shall run once when asked, and say \\\"done\\\".\"");
        CollectionAssert.AreEqual(expected, Bytes(fixture));
        StringAssert.Contains(File.ReadAllText(Path.Combine(fixture.Root, Record)), "Run once when asked");
        var again = await InspectAsync(fixture);
        Assert.AreEqual(ExchangeStatus.Clean, again.Status, Shown(again));
    }

    [TestMethod]
    public async Task AClassificationOfTheToolChangesTheMemberOfItsArgument()
    {
        using var fixture = Create();
        await ExportAsync(fixture);
        var before = Bytes(fixture);
        Tool(fixture, xml =>
        {
            Choose(xml, Run, "RaC.Priority", "Must");
            Choose(xml, Walk, "RaC.Level", "System");
        });
        var inspection = await InspectAsync(fixture);
        Assert.AreEqual(ExchangeFindingKind.Proposal, inspection.Findings.Single(finding => finding.Subject == $"{Run}.priority").Kind, Shown(inspection));
        var edit = inspection.Edits.Single();
        Assert.AreEqual(("Could", "Must"), (edit.Before, edit.After));

        // A class that does not write its classification takes RaC.Sdk's: the finding says what to write.
        var unmapped = inspection.Findings.Single(finding => finding.Subject == $"{Walk}.level");
        Assert.AreEqual(ExchangeFindingKind.Unmapped, unmapped.Kind);
        StringAssert.Contains(unmapped.Resolution, "Add to REQ_002_Walk: public override Classification Classification => new(Level.System, Priority.Must);");

        Assert.AreEqual(ExchangeStatus.Clean, (await ApplyAsync(fixture, inspection.Token!)).Status);
        CollectionAssert.AreEqual(Changed(before, "Priority.Could", "Priority.Must"), Bytes(fixture));
        // What stays unmapped stays a finding, told the same way.
        var again = await InspectAsync(fixture);
        Assert.AreEqual($"{Walk}.level", again.Findings.Single().Subject, Shown(again));
        Assert.IsNull(again.Token);
    }

    [TestMethod]
    public async Task ATitleThatTheClassDoesNotOverrideIsNotChanged()
    {
        using var fixture = Create();
        await ExportAsync(fixture);
        var before = Bytes(fixture);
        Tool(fixture, xml => Rename(xml, Walk, "Walk slowly"));
        var inspection = await InspectAsync(fixture);
        var finding = inspection.Findings.Single();
        Assert.AreEqual(ExchangeFindingKind.Unmapped, finding.Kind, Shown(inspection));
        StringAssert.Contains(finding.Resolution, "Override Title in REQ_002_Walk: public override string Title => \"Walk slowly\";");
        StringAssert.Contains(finding.Resolution, "the start of its name keeps the ID");
        Assert.AreEqual((ExchangeStatus.Pending, null), (inspection.Status, inspection.Token));
        CollectionAssert.AreEqual(before, Bytes(fixture));
    }

    [TestMethod]
    public async Task ARelationOfTheToolIsWrittenAsTheDiagramWritesIt()
    {
        using var fixture = Create();
        await ExportAsync(fixture);
        Tool(fixture, xml =>
        {
            Relate(xml, "FIXTURE:FEAT-WALK", "satisfies", Walk);
            Unrelate(xml, "FIXTURE:FEAT-RUN", "satisfies", Run);
            Relate(xml, "FIXTURE:AC-RUN-001", "verifies", Walk);
        });
        var inspection = await InspectAsync(fixture);
        Assert.AreEqual(ExchangeStatus.Pending, inspection.Status, Shown(inspection));
        CollectionAssert.AreEquivalent(new[] { "FIXTURE:AC-RUN-001.→verifies", "FIXTURE:FEAT-RUN.→satisfies", "FIXTURE:FEAT-WALK.→satisfies" },
            inspection.Findings.Select(finding => $"{finding.Subject}").ToArray(), Shown(inspection));
        Assert.IsTrue(inspection.Findings.All(finding => finding is { Kind: ExchangeFindingKind.Proposal, Rule: "reqif-relation@1.0.0" }), Shown(inspection));

        Assert.AreEqual(ExchangeStatus.Clean, (await ApplyAsync(fixture, inspection.Token!)).Status);
        var bytes = Bytes(fixture);
        CollectionAssert.AreEqual(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes);
        StringAssert.Contains(text, "public sealed class FEAT_WALK : Feature, ISatisfies<REQ_002_Walk>\r\n");
        StringAssert.Contains(text, "public sealed class FEAT_RUN : Feature\r\n");
        StringAssert.Contains(text, "IVerifies<REQ_002_Walk>");
        Assert.IsFalse(text.Replace("\r\n", "", StringComparison.Ordinal).Contains('\n'), "Every line ends with CR LF.");
        var again = await InspectAsync(fixture);
        Assert.AreEqual(ExchangeStatus.Clean, again.Status, Shown(again));
    }

    // ---- What blocks or stays a finding ----

    [TestMethod]
    public async Task AConflictBlocksEveryWrite()
    {
        using var fixture = Create();
        await ExportAsync(fixture);
        Author(fixture, "\"The product shall run when asked.\"", "\"The product shall run at once when asked.\"");
        var before = Bytes(fixture);
        Tool(fixture, xml =>
        {
            Retext(xml, Run, "The product shall run twice when asked.");
            Choose(xml, Run, "RaC.Priority", "Must");
        });
        var inspection = await InspectAsync(fixture);
        Assert.AreEqual(ExchangeStatus.Conflict, inspection.Status, Shown(inspection));
        var conflict = inspection.Findings.Single(finding => finding.Kind == ExchangeFindingKind.Conflict);
        Assert.AreEqual($"{Run}.text", conflict.Subject);
        StringAssert.Contains(conflict.Message, "'The product shall run at once when asked.'");
        Assert.IsNull(inspection.Token);
        var refused = await ApplyAsync(fixture, "reqif:FIXTURE:0123456789abcdef0123456789abcdef");
        Assert.AreEqual(ExchangeStatus.Conflict, refused.Status);
        CollectionAssert.AreEqual(before, Bytes(fixture));
    }

    [TestMethod]
    public async Task AFileOlderThanTheSourcesIsOutOfSync()
    {
        using var fixture = Create();
        await ExportAsync(fixture);
        Author(fixture, "Priority.Could", "Priority.Should");
        var inspection = await InspectAsync(fixture);
        var finding = inspection.Findings.Single();
        Assert.AreEqual((ExchangeFindingKind.OutOfSync, $"{Run}.priority"), (finding.Kind, finding.Subject), Shown(inspection));
        StringAssert.Contains(finding.Resolution, "rac reqif export --spec FIXTURE");
        Assert.AreEqual((ExchangeStatus.Pending, null), (inspection.Status, inspection.Token));
    }

    [TestMethod]
    public async Task WhatTheToolAddsOrRemovesStaysAFinding()
    {
        using var fixture = Create();
        await ExportAsync(fixture);
        var before = Bytes(fixture);
        Tool(fixture, xml =>
        {
            Object(xml, Walk).Remove();
            foreach (var reference in xml.Descendants(Reqif + "SPEC-HIERARCHY").Where(node => node.Element(Reqif + "OBJECT")?.Value.Trim() is { } target &&
                !xml.Descendants(Reqif + "SPEC-OBJECT").Any(item => item.Attribute("IDENTIFIER")!.Value == target)).ToArray())
                reference.Remove();
            // A requirement that someone wrote in the tool: it has no ForeignID.
            var created = new XElement(Object(xml, Run));
            created.SetAttributeValue("IDENTIFIER", "_jump");
            created.Element(Reqif + "VALUES")!.Elements().Single(value => IsForeignId(xml, value)).Remove();
            created.Element(Reqif + "VALUES")!.Elements().Single(value => LongName(xml, DefinitionOf(value)) == "ReqIF.Name").SetAttributeValue("THE-VALUE", "Jump high");
            xml.Descendants(Reqif + "SPEC-OBJECTS").Single().Add(created);
        });
        var inspection = await InspectAsync(fixture);
        var removed = inspection.Findings.Single(finding => finding.Subject == Walk);
        Assert.AreEqual(ExchangeFindingKind.Unmapped, removed.Kind, Shown(inspection));
        StringAssert.Contains(removed.Message, "RaC never deletes");
        var added = inspection.Findings.Single(finding => finding.Subject == "_jump");
        StringAssert.Contains(added.Message, "without a ForeignID");
        StringAssert.Contains(added.Resolution, "public sealed class REQ_NNN_Jump_High : FunctionalRequirement");
        Assert.IsNull(inspection.Token);
        CollectionAssert.AreEqual(before, Bytes(fixture));
    }

    [TestMethod]
    public async Task AStaleTokenIsRefused()
    {
        using var fixture = Create();
        await ExportAsync(fixture);
        var (before, record) = (Bytes(fixture), File.ReadAllBytes(Path.Combine(fixture.Root, Record)));
        Tool(fixture, xml => Retext(xml, Run, "The product shall run twice when asked."));
        var token = (await InspectAsync(fixture)).Token!;
        Tool(fixture, xml => Retext(xml, Run, "The product shall run three times when asked."));
        var refused = await ApplyAsync(fixture, token);
        Assert.AreEqual(ExchangeStatus.Conflict, refused.Status);
        StringAssert.Contains(refused.Message, "is not what the files give now");
        CollectionAssert.AreEqual(before, Bytes(fixture));
        CollectionAssert.AreEqual(record, File.ReadAllBytes(Path.Combine(fixture.Root, Record)));
    }

    [TestMethod]
    public async Task AFailureAfterTheFirstWriteGivesEveryFileItsBytesBack()
    {
        using var fixture = Create();
        await ExportAsync(fixture);
        var (before, record) = (Bytes(fixture), File.ReadAllBytes(Path.Combine(fixture.Root, Record)));
        Tool(fixture, xml => Retext(xml, Run, "The product shall run twice when asked."));
        var token = (await InspectAsync(fixture)).Token!;
        var writes = 0;
        var failed = await ApplyAsync(fixture, token, _ => { if (++writes == 2) throw new IOException("The disk is full."); });
        Assert.AreEqual(ExchangeStatus.Conflict, failed.Status);
        StringAssert.Contains(failed.Message, "The disk is full.");
        CollectionAssert.AreEqual(before, Bytes(fixture));
        CollectionAssert.AreEqual(record, File.ReadAllBytes(Path.Combine(fixture.Root, Record)));
        Assert.IsFalse(Directory.Exists(Path.Combine(fixture.Root, SpecificationExchange.JournalFolder)));
        Assert.IsEmpty(SpecificationExchange.Recover(fixture.Root));
    }
}
