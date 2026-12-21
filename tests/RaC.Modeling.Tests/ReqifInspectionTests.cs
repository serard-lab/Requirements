using System.Text;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.ReqIF;
using RaC.Interchange.Sysml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;

namespace RaC.Modeling.Tests;

/// <summary>
/// The requirements of a system go to a requirements tool as ReqIF, and what the tool changed comes back as reviewed
/// proposals, as the code and the UML files do. The tool is played here by edits of the XML, through LINQ to XML alone.
/// </summary>
[TestClass]
public sealed class ReqifInspectionTests
{
    private const string System = Fixtures.SagaSystem;
    private const string Exchange = "exchange/Saga.reqif";
    private const string Baseline = "models/baseline.json";
    private const string Requirement = "SAGA:REQ-006", Verification = "SAGA:AC-RETRY-001";
    private const string Doc = "doc /* Where payment retry is enabled, the system shall retry once before treating rejection as final. */";
    private const string Classification = "@Requirement { kind = Kind::Functional; level = Level::Software; priority = Priority::Could; }";
    private static readonly DateTime AsOf = new(2026, 12, 20, 9, 30, 0, DateTimeKind.Utc);
    private static readonly XNamespace Reqif = "http://www.omg.org/spec/ReqIF/20110401/reqif.xsd";

    // ---- The workspace, the file and the tool ----

    private static string Export(SagaCopy copy)
    {
        var result = SystemRequirements.Export(copy.Load(), Path.Combine(copy.Root, Exchange), AsOf);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        return Path.Combine(copy.Root, Exchange);
    }

    private static ReqifFile Source(SagaCopy copy) => new(Path.Combine(copy.Root, Exchange));

    private static Inspection Inspect(SagaCopy copy) => DesignInspector.Preview(copy.Load(), DesignInspector.System, Source(copy));

    private static ApplyResult Apply(SagaCopy copy, Inspection inspection) => DesignInspector.Apply(copy.Manifest, inspection.Token!, Source(copy));

    private static string Shown(Inspection inspection) =>
        string.Join("\n", inspection.Diagnostics.Select(diagnostic => diagnostic.ToString()).Concat(inspection.Findings.Select(finding => finding.ToString())));

    private static string Text(SagaCopy copy, string path) => File.ReadAllText(Path.Combine(copy.Root, path)).Replace("\r\n", "\n");

    /// <summary>The tool: it changes the file, and writes it back as XML.</summary>
    private static void Tool(SagaCopy copy, Action<XDocument> edit)
    {
        var path = Path.Combine(copy.Root, Exchange);
        var xml = XDocument.Load(path);
        edit(xml);
        xml.Save(path, SaveOptions.DisableFormatting);
    }

    private static string LongName(XDocument xml, string definition) => xml.Descendants()
        .Single(element => element.Name.LocalName.StartsWith("ATTRIBUTE-DEFINITION-", StringComparison.Ordinal) && element.Attribute("IDENTIFIER")?.Value == definition).Attribute("LONG-NAME")!.Value;

    private static string DefinitionOf(XElement value) => value.Element(Reqif + "DEFINITION")!.Elements().Single().Value.Trim();

    // The SPEC-OBJECT that a ForeignID names.
    private static XElement Object(XDocument xml, string id) => xml.Descendants(Reqif + "SPEC-OBJECT").Single(item => item.Element(Reqif + "VALUES")!.Elements()
        .Any(value => value.Name.LocalName == "ATTRIBUTE-VALUE-STRING" && LongName(xml, DefinitionOf(value)) == ReqifProfile.ForeignId && value.Attribute("THE-VALUE")?.Value == id));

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

    // Removes an object, the relations that end at it and its place in the hierarchy, as a tool deletes it.
    private static void Delete(XDocument xml, string id)
    {
        var item = Object(xml, id);
        var identifier = item.Attribute("IDENTIFIER")!.Value;
        foreach (var reference in xml.Descendants(Reqif + "SPEC-OBJECT-REF").Where(reference => reference.Value.Trim() == identifier).ToArray())
            reference.Ancestors().First(ancestor => ancestor.Name.LocalName is "SPEC-RELATION" or "SPEC-HIERARCHY").Remove();
        item.Remove();
    }

    // ---- Export ----

    [TestMethod]
    public void OnlyAnAcceptedBaselineIsExported()
    {
        using var copy = new SagaCopy();
        var path = Path.Combine(copy.Root, Exchange);
        var refused = SystemRequirements.Export(copy.Load(), path, AsOf);
        Assert.AreEqual(DesignStatus.Pending, refused.Status);
        StringAssert.Contains(refused.Message, "no accepted baseline yet");
        Assert.IsFalse(File.Exists(path));

        copy.Accept();
        var first = File.ReadAllBytes(Export(copy));
        Assert.IsTrue(File.Exists(Path.Combine(copy.Root, "models", ReqifAgreement.FileName)));
        // The same requirements give the same bytes, and an export that changes nothing writes nothing.
        CollectionAssert.AreEqual(new[] { $"unchanged {path}", "unchanged models/.rac-reqif.json" },
            SystemRequirements.Export(copy.Load(), path, AsOf).Written.Select(file => $"{file.Action} {file.Path}").ToArray());
        CollectionAssert.AreEqual(first, File.ReadAllBytes(path));

        var read = ReqifReader.Read(path);
        Assert.AreEqual("", string.Join("\n", read.Diagnostics));
        var requirement = read.Document![Requirement]!;
        Assert.AreEqual("retryRejectedPaymentOnce", requirement[RequirementField.Name]);
        Assert.AreEqual("REQ-006", requirement[RequirementField.ShortName]);
        Assert.AreEqual("Where payment retry is enabled, the system shall retry once before treating rejection as final.", requirement[RequirementField.Text]);
        Assert.AreEqual("Functional Software Could", $"{requirement[RequirementField.Kind]} {requirement[RequirementField.Level]} {requirement[RequirementField.Priority]}");
        Assert.AreEqual("Saga", requirement.Chapter);
        Assert.AreEqual(Requirement, read.Document[Verification]![RequirementField.Of("verifies")]);
        Assert.AreEqual(Requirement, read.Document["action-handle-payment-rejection"]![RequirementField.Of("satisfies")]);

        // The system and the file agree: nothing to do.
        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        Assert.IsNull(inspection.Token);

        // A change of the system that nobody accepted is not exported.
        copy.Edit(System, text => text.ReplaceOnce("priority = Priority::Could", "priority = Priority::Must"));
        Assert.AreEqual(DesignStatus.Pending, SystemRequirements.Export(copy.Load(), path, AsOf).Status);
        CollectionAssert.AreEqual(first, File.ReadAllBytes(path));
    }

    // ---- What goes back ----

    [TestMethod]
    public void ANewTextOfTheToolChangesTheDocOnly()
    {
        using var copy = new SagaCopy();
        // The author of the system writes CR LF line ends and a byte order mark: both are theirs to keep.
        var original = Fixtures.SagaText(System);
        File.WriteAllBytes(Path.Combine(copy.Root, System), [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(original.Replace("\n", "\r\n"))]);
        copy.Accept();
        Export(copy);
        const string text = "Where payment retry is enabled, the system shall retry a rejected payment once, and only once, before it treats the rejection as final and releases the stock.";
        Tool(copy, xml => Retext(xml, Requirement, text));
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual($"{Requirement}.text", finding.Subject);
        Assert.AreEqual("reqif-text@1.4.0", finding.Rule);
        Assert.AreEqual(System, finding.Owner);
        CollectionAssert.Contains(inspection.Files.Select(file => $"{file.Action} {file.Path}").ToArray(), $"update {Baseline}");
        SagaCopy.AssertSame(edited, copy.Snapshot());

        var result = Apply(copy, inspection);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        // Only the comment changed, wrapped under its /*. Every other byte is the author's.
        var doc = "doc /* Where payment retry is enabled, the system shall retry a rejected payment once, and only once, before it\n" + new string(' ', 13) +
            "* treats the rejection as final and releases the stock. */";
        var expected = original.ReplaceOnce(Doc, doc).Replace("\n", "\r\n");
        CollectionAssert.AreEqual((byte[])[.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(expected)], File.ReadAllBytes(Path.Combine(copy.Root, System)));
        Assert.AreEqual(text, copy.Load().Designs!.Requirements.Single(requirement => requirement.Id == Requirement).Text);

        // The file, the system and its baseline agree now.
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, Shown(Inspect(copy)));
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);
    }

    [TestMethod]
    public void ATitleOfTheToolRenamesTheRequirementWhereverTheSystemNamesIt()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Export(copy);
        Tool(copy, xml => Rename(xml, Requirement, "Retry a rejected payment once"));

        var inspection = Inspect(copy);
        var finding = inspection.Findings.Single();
        Assert.AreEqual("reqif-name@1.4.0", finding.Rule, Shown(inspection));
        // The declaration, the satisfy and the two verify: the persistent ID does not move.
        Assert.AreEqual(4, inspection.Edits.Count);
        Assert.IsTrue(inspection.Edits.All(edit => edit.After == "'Retry a rejected payment once'"));

        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection).Status);
        var text = Text(copy, System);
        StringAssert.Contains(text, "requirement <'REQ-006'> 'Retry a rejected payment once' {");
        StringAssert.Contains(text, "satisfy 'Retry a rejected payment once' by handlePaymentRejection;");
        StringAssert.Contains(text, "verify 'Retry a rejected payment once';");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status);
    }

    [TestMethod]
    public void AClassificationOfTheToolGoesToTheMetadataOfTheRequirement()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Export(copy);
        // A new priority, and a status that the system did not give.
        Tool(copy, xml =>
        {
            Choose(xml, Requirement, "RaC.Priority", "Must");
            Choose(xml, Requirement, "RaC.Status", "Active");
        });

        var inspection = Inspect(copy);
        CollectionAssert.AreEqual(new[] { $"{Requirement}.priority", $"{Requirement}.status" }, inspection.Findings.Select(finding => finding.Subject).ToArray(), Shown(inspection));
        Assert.IsTrue(inspection.Findings.All(finding => finding.Rule == "reqif-classification@1.4.0"));

        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection).Status);
        StringAssert.Contains(Text(copy, System), "@Requirement { kind = Kind::Functional; level = Level::Software; priority = Priority::Must; status = Lifecycle::Active; }");
        var trace = copy.Load().Designs!.Requirements.Single(requirement => requirement.Id == Requirement);
        Assert.AreEqual("Must Active", $"{trace.Classification["priority"]} {trace.Classification["status"]}");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status);
    }

    [TestMethod]
    public void AClassificationIsWrittenOnALineOfItsOwnWhenTheRequirementHasNone()
    {
        using var copy = new SagaCopy();
        copy.Edit(System, text => text.ReplaceOnce($"        {Classification}\n", ""));
        copy.Accept();
        Export(copy);
        Tool(copy, xml => Choose(xml, Requirement, "RaC.Priority", "Should"));

        var inspection = Inspect(copy);
        Assert.AreEqual("reqif-classification@1.4.0", inspection.Findings.Single().Rule, Shown(inspection));
        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection).Status);
        StringAssert.Contains(Text(copy, System), "        @Id { id = \"SAGA:REQ-006\"; }\n        @Requirement { priority = Priority::Should; }\n        subject system : OrderSystem;");
    }

    // ---- What does not go back ----

    [TestMethod]
    public void AConflictBlocksEveryWrite()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Export(copy);
        // The system changes the text, and nobody accepted it yet; the tool changes it too, and the priority.
        copy.Edit(System, text => text.ReplaceOnce("retry once before", "retry exactly once before"));
        Tool(copy, xml =>
        {
            Retext(xml, Requirement, "The system shall never retry.");
            Choose(xml, Requirement, "RaC.Priority", "Must");
        });
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Conflict, inspection.Status, Shown(inspection));
        var conflict = inspection.Findings.Single(finding => finding.Kind == FindingKind.Conflict);
        Assert.AreEqual($"{Requirement}.text", conflict.Subject);
        StringAssert.Contains(conflict.Message, "the system now has 'Where payment retry is enabled, the system shall retry exactly once before treating rejection as final.'");
        Assert.IsNull(inspection.Token);
        StringAssert.Contains(inspection.Message, "a conflict blocks every write");
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    [TestMethod]
    public void AFileOlderThanTheSystemIsOutOfSync()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Export(copy);
        copy.Edit(System, text => text.ReplaceOnce("priority = Priority::Could", "priority = Priority::Should"));
        copy.Accept();

        var inspection = Inspect(copy);
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.OutOfSync, finding.Kind, Shown(inspection));
        StringAssert.Contains(finding.Message, "The system changed it from 'Could' to 'Should' since the file was exported");
        StringAssert.Contains(finding.Resolution, "rac design export models/plans.yaml --reqif");
        Assert.IsNull(inspection.Token);
    }

    [TestMethod]
    public void WhatTheToolAddsOrRemovesStaysAFinding()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Export(copy);
        Tool(copy, xml =>
        {
            // The tool deletes the verification case, and copies the requirement into a new one that has no ForeignID.
            var created = new XElement(Object(xml, Requirement));
            created.SetAttributeValue("IDENTIFIER", "_created");
            created.Element(Reqif + "VALUES")!.Elements().Single(value => value.Attribute("THE-VALUE")?.Value == Requirement).Remove();
            created.Element(Reqif + "VALUES")!.Elements().Single(value => value.Attribute("THE-VALUE")?.Value == "retryRejectedPaymentOnce").SetAttributeValue("THE-VALUE", "Refund a cancelled order");
            xml.Descendants(Reqif + "SPEC-OBJECTS").Single().Add(created);
            Delete(xml, Verification);
        });
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        Assert.IsNull(inspection.Token);
        Assert.IsTrue(inspection.Findings.All(finding => finding.Kind == FindingKind.Unmapped), Shown(inspection));
        var removed = inspection.Findings.Single(finding => finding.Subject == Verification);
        StringAssert.Contains(removed.Message, "RaC never deletes what a requirements tool removed");
        var added = inspection.Findings.Single(finding => finding.Subject == "_created");
        StringAssert.Contains(added.Message, "without a ForeignID");
        StringAssert.Contains(added.Resolution, "requirement <'REQ-006'> 'Refund a cancelled order' { doc /* Where payment retry is enabled,");
        StringAssert.Contains(added.Resolution, "@Id { id = \"<a persistent ID>\"; } @Requirement { kind = Kind::Functional; level = Level::Software; priority = Priority::Could; } }");
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    [TestMethod]
    public void WhatSatisfiesOrVerifiesARequirementIsADecisionOfTheSystem()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Export(copy);
        Tool(copy, xml => xml.Descendants(Reqif + "SPEC-RELATION").Single(relation => relation.Element(Reqif + "SOURCE")!.Value.Trim() == Object(xml, Verification).Attribute("IDENTIFIER")!.Value).Remove());

        var finding = Inspect(copy).Findings.Single();
        Assert.AreEqual(FindingKind.Unmapped, finding.Kind);
        Assert.AreEqual($"{Verification}.→verifies", finding.Subject);
        StringAssert.Contains(finding.Message, $"it removes {Requirement}");
    }

    [TestMethod]
    public void AShortNameOrANameWithoutAPersistentIdIsNotChanged()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Export(copy);
        Tool(copy, xml => Value(xml, Requirement, "RaC.ShortName")!.SetAttributeValue("THE-VALUE", "REQ-106"));

        var finding = Inspect(copy).Findings.Single();
        Assert.AreEqual(FindingKind.Unmapped, finding.Kind);
        StringAssert.Contains(finding.Resolution, "<'REQ-106'>");
    }

    // ---- Apply ----

    [TestMethod]
    public void AStaleTokenIsRefused()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Export(copy);
        Tool(copy, xml => Choose(xml, Requirement, "RaC.Priority", "Must"));
        var inspection = Inspect(copy);
        Tool(copy, xml => Choose(xml, Requirement, "RaC.Priority", "Wont"));
        var edited = copy.Snapshot();

        var result = Apply(copy, inspection);
        Assert.AreEqual(DesignStatus.Conflict, result.Status);
        StringAssert.Contains(result.Message, "is not what the files give now");
        SagaCopy.AssertSame(edited, copy.Snapshot());
        Assert.ThrowsExactly<ArgumentException>(() => DesignInspector.Apply(copy.Manifest, inspection.Token!, new UmlFiles(copy.Root)));
    }

    [TestMethod]
    public void AFailureAfterTheFirstWriteGivesEveryFileItsBytesBack()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Export(copy);
        Tool(copy, xml => Retext(xml, Requirement, "The system shall retry a rejected payment once."));
        var edited = copy.Snapshot();
        var inspection = Inspect(copy);

        var writes = new List<string>();
        var result = DesignInspector.Apply(copy.Manifest, inspection.Token!, Source(copy), path =>
        {
            writes.Add(path);
            if (writes.Count == 2) throw new IOException("The disk is full.");
        });
        Assert.AreEqual(DesignStatus.Conflict, result.Status);
        StringAssert.Contains(result.Message, "The disk is full. 2 files have their bytes back, and the baseline did not move.");
        Assert.AreEqual(System, writes[0]);
        SagaCopy.AssertSame(edited, copy.Snapshot());
        Assert.AreEqual(inspection.Token, Inspect(copy).Token);
    }

    // ---- The edits of the system text ----

    [TestMethod]
    public void ADocIsWrittenSoThatItReadsBackTheSame()
    {
        var model = Fixtures.Read("""
                requirement short { doc /* Short. */ }
                requirement wrapped {
                    doc /* A text
                         * on two lines. */
                }
            """);
        var text = string.Join(' ', Enumerable.Repeat("word", 40));
        foreach (var name in new[] { "short", "wrapped" })
        {
            var written = SysmlEdits.Apply(model.Files.Single(file => file.Path == "Test.sysml"), SysmlEdits.Redoc(model, model.Find($"Test::{name}")!, text));
            Assert.AreEqual(text, SysmlReader.Read([SysmlReader.RacLibrary(), new("Test.sysml", written)]).Find($"Test::{name}")!.Documentation);
            Assert.IsTrue(written.Split('\n').All(line => line.Length <= SysmlEdits.Width), written);
        }
        Assert.AreEqual(0, SysmlEdits.Redoc(model, model.Find("Test::short")!, "Short.").Count);
        Assert.ThrowsExactly<ArgumentException>(() => SysmlEdits.Redoc(model, model.Find("Test::short")!, "Ends */ early."));
        Assert.ThrowsExactly<ArgumentException>(() => SysmlEdits.Redoc(model, model.Find("Test::short")!, "* a margin"));
        Assert.AreEqual("'a title'", SysmlEdits.Name("a title"));
        Assert.AreEqual("\"say \\\"hi\\\"\"", SysmlEdits.String("say \"hi\""));
    }
}
