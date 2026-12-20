using System.Text;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.ReqIF;

namespace RaC.Modeling.Tests;

/// <summary>
/// RaC.Interchange.ReqIF on its own: what it writes, checked with ReqIFSharp against the ReqIF schema and with
/// System.Xml.Linq, which shares no code with it; what it reads back; and the three-way comparison.
/// </summary>
[TestClass]
public sealed class ReqifTests
{
    private static readonly XNamespace Reqif = "http://www.omg.org/spec/ReqIF/20110401/reqif.xsd";
    private static readonly DateTime AsOf = new(2026, 12, 20, 9, 30, 0, DateTimeKind.Utc);

    private static RequirementObject Requirement(string id, string name, string text, string? priority = "Could", params (string Relation, string Target)[] relations) =>
        new(ObjectRole.Requirement, id, RequirementObject.FieldsOf(new Dictionary<string, string?>
        {
            [RequirementField.Name] = name, [RequirementField.Text] = text, [RequirementField.ShortName] = id.Split(':')[^1],
            [RequirementField.Kind] = "Functional", [RequirementField.Level] = "Software", [RequirementField.Priority] = priority
        }, relations)) { Chapter = "Saga", Location = "models/system/Saga.sysml(116,31)" };

    private static RequirementDocument Saga(string text = "Where payment retry is enabled, the system shall retry once before treating rejection as final.",
        string verification = "verifies", string? priority = "Could") => new()
    {
        Title = "Saga", Origin = "sysml",
        Objects =
        [
            Requirement("SAGA:REQ-006", "retryRejectedPaymentOnce", text, priority),
            Requirement("SAGA:REQ-007", "reserve stock", "When an order is placed, the system shall reserve stock & keep it.", "Must", ("refines", "SAGA:REQ-006")),
            new(ObjectRole.Verification, "SAGA:AC-RETRY-001", RequirementObject.FieldsOf(new Dictionary<string, string?>
            {
                [RequirementField.Name] = "retryOnlyOnce", [RequirementField.Text] = "The first rejection is delivered twice.", [RequirementField.ShortName] = "AC-RETRY-001"
            }, [(verification, "SAGA:REQ-006")])) { Chapter = "Saga" },
            new(ObjectRole.Element, "action-handle-payment-rejection", RequirementObject.FieldsOf(new Dictionary<string, string?>
            {
                [RequirementField.Name] = "handlePaymentRejection"
            }, [("satisfies", "SAGA:REQ-006")])) { Chapter = "Saga" }
        ]
    };

    private static ReqifContent RoundTrip(RequirementDocument document, Func<XDocument, XDocument>? edit = null)
    {
        var bytes = ReqifWriter.Write(document, AsOf);
        if (edit == null) return ReqifReader.Read(bytes, archive: false);
        var edited = edit(Xml(bytes));
        return ReqifReader.Read(Encoding.UTF8.GetBytes(edited.ToString(SaveOptions.DisableFormatting)), archive: false);
    }

    private static XDocument Xml(byte[] bytes) => XDocument.Load(new MemoryStream(bytes));

    // The value element of an attribute of the object that has a ForeignID, found through the XML alone.
    private static XElement Value(XDocument xml, string foreignId, string attribute)
    {
        var definitions = xml.Descendants().Where(element => element.Name.LocalName.StartsWith("ATTRIBUTE-DEFINITION-", StringComparison.Ordinal) && element.Attribute("LONG-NAME") != null)
            .ToDictionary(element => element.Attribute("IDENTIFIER")!.Value, element => element.Attribute("LONG-NAME")!.Value);
        string? Of(XElement value) => definitions.GetValueOrDefault(value.Element(Reqif + "DEFINITION")!.Elements().Single().Value);
        var specObject = xml.Descendants(Reqif + "SPEC-OBJECT").Single(item => item.Descendants().Any(value => value.Name.LocalName == "ATTRIBUTE-VALUE-STRING"
            && Of(value) == ReqifProfile.ForeignId && value.Attribute("THE-VALUE")?.Value == foreignId));
        return specObject.Element(Reqif + "VALUES")!.Elements().Single(value => Of(value) == attribute);
    }

    [TestMethod]
    public void TheSameDocumentGivesTheSameBytes()
    {
        var first = ReqifWriter.Write(Saga(), AsOf);
        CollectionAssert.AreEqual(first, ReqifWriter.Write(Saga(), AsOf));
        Assert.IsFalse(Encoding.UTF8.GetString(first).Contains('\r'), "LF line ends");
        CollectionAssert.AreEqual(ReqifWriter.Write(Saga(), AsOf, archive: true), ReqifWriter.Write(Saga(), AsOf, archive: true));
    }

    [TestMethod]
    public void WhatIsWrittenIsValidAndReadsBackTheSame()
    {
        foreach (var archive in new[] { false, true })
        {
            var read = ReqifReader.Read(ReqifWriter.Write(Saga(), AsOf, archive), archive);
            Assert.AreEqual("", string.Join("\n", read.Diagnostics), archive ? "reqifz" : "reqif");
            Assert.AreEqual(ReqifProfile.ToolId, read.ToolId);
            var expected = Saga();
            Assert.AreEqual(expected.Objects.Count, read.Document!.Objects.Count);
            foreach (var item in expected.Objects)
            {
                var back = read.Document[item.Id]!;
                Assert.AreEqual(item.Role, back.Role, item.Id);
                Assert.AreEqual(item.Chapter, back.Chapter, item.Id);
                CollectionAssert.AreEquivalent(item.Fields.ToArray(), back.Fields.ToArray(), item.Id);
            }
            Assert.AreEqual(0, ReqifComparison.Compare(expected, expected, read).Count);
        }
    }

    [TestMethod]
    public void AnotherXmlReaderFindsTheIdsTheTextAndTheRelations()
    {
        var xml = Xml(ReqifWriter.Write(Saga(), AsOf));
        var header = xml.Descendants(Reqif + "REQ-IF-HEADER").Single();
        Assert.AreEqual("2026-12-20T09:30:00Z", header.Element(Reqif + "CREATION-TIME")!.Value);
        Assert.AreEqual(ReqifProfile.ToolId, header.Element(Reqif + "REQ-IF-TOOL-ID")!.Value);
        Assert.IsTrue(xml.Descendants().Where(element => element.Attribute("LAST-CHANGE") != null).All(element => element.Attribute("LAST-CHANGE")!.Value == "2026-12-20T09:30:00Z"));

        // Every identifier is an xsd:ID, and unique.
        var identifiers = xml.Descendants().Select(element => element.Attribute("IDENTIFIER")?.Value).OfType<string>().ToArray();
        Assert.AreEqual(identifiers.Length, identifiers.Distinct().Count());
        foreach (var identifier in identifiers) Assert.IsTrue(System.Xml.XmlConvert.VerifyNCName(identifier) == identifier, identifier);
        Assert.IsTrue(identifiers.Contains("rac-object-SAGA.REQ-006"));

        // The text is XHTML, with the ampersand escaped once.
        var text = Value(xml, "SAGA:REQ-007", "ReqIF.Text").Element(Reqif + "THE-VALUE")!.Elements().Single();
        Assert.AreEqual(XName.Get("div", "http://www.w3.org/1999/xhtml"), text.Name);
        Assert.AreEqual("When an order is placed, the system shall reserve stock & keep it.", text.Value);
        Assert.AreEqual("retryRejectedPaymentOnce", Value(xml, "SAGA:REQ-006", "ReqIF.Name").Attribute("THE-VALUE")!.Value);

        // A relation goes from what declares it to its target, and its type has RaC's name.
        var objects = xml.Descendants(Reqif + "SPEC-OBJECT").ToDictionary(item => item.Attribute("IDENTIFIER")!.Value);
        var types = xml.Descendants(Reqif + "SPEC-RELATION-TYPE").ToDictionary(type => type.Attribute("IDENTIFIER")!.Value, type => type.Attribute("LONG-NAME")!.Value);
        var relations = xml.Descendants(Reqif + "SPEC-RELATION").Select(relation => (
            Source: relation.Element(Reqif + "SOURCE")!.Value.Trim(), Type: types[relation.Element(Reqif + "TYPE")!.Value.Trim()], Target: relation.Element(Reqif + "TARGET")!.Value.Trim())).ToArray();
        CollectionAssert.AreEquivalent(new[]
        {
            ("rac-object-action-handle-payment-rejection", "satisfies", "rac-object-SAGA.REQ-006"),
            ("rac-object-SAGA.AC-RETRY-001", "verifies", "rac-object-SAGA.REQ-006"),
            ("rac-object-SAGA.REQ-007", "refines", "rac-object-SAGA.REQ-006")
        }, relations);
        foreach (var (source, _, target) in relations) Assert.IsTrue(objects.ContainsKey(source) && objects.ContainsKey(target));
    }

    [TestMethod]
    public void ATypeOfObjectIsFoundByItsNameAndAnObjectByItsForeignId()
    {
        // A tool that saves the file again may give every element a new identifier.
        var read = RoundTrip(Saga(), xml =>
        {
            var renamed = xml.Descendants().Select(element => element.Attribute("IDENTIFIER")?.Value).OfType<string>().ToDictionary(id => id, id => "_" + Guid.NewGuid().ToString("N"));
            foreach (var element in xml.Descendants())
            {
                if (element.Attribute("IDENTIFIER") is { } identifier) identifier.Value = renamed[identifier.Value];
                if (element.Name.LocalName.EndsWith("-REF", StringComparison.Ordinal)) element.Value = renamed[element.Value.Trim()];
            }
            return xml;
        });
        Assert.AreEqual("", string.Join("\n", read.Diagnostics));
        Assert.AreEqual(0, ReqifComparison.Compare(Saga(), Saga(), read).Count);
    }

    [TestMethod]
    public void WhatATextToolChangesIsTold()
    {
        var read = RoundTrip(Saga(), xml =>
        {
            var text = Value(xml, "SAGA:REQ-006", "ReqIF.Text").Element(Reqif + "THE-VALUE")!.Elements().Single();
            text.ReplaceNodes("Where payment retry is enabled, the system shall retry ", new XElement(XName.Get("b", "http://www.w3.org/1999/xhtml"), "twice"), "\n   before treating rejection as final.");
            return xml;
        });
        Assert.AreEqual("reqif-formatting", read.Diagnostics.Single().Code);
        var difference = ReqifComparison.Compare(Saga(), Saga(), read).Single();
        Assert.AreEqual(DifferenceKind.Proposal, difference.Kind);
        Assert.AreEqual(RequirementField.Text, difference.Field);
        Assert.AreEqual("Where payment retry is enabled, the system shall retry twice before treating rejection as final.", difference.Observed);

        // A line break that a tool adds is no change.
        var wrapped = RoundTrip(Saga(), xml =>
        {
            var text = Value(xml, "SAGA:REQ-006", "ReqIF.Text").Element(Reqif + "THE-VALUE")!.Elements().Single();
            text.Value = text.Value.Replace("retry once ", "retry once\n  ");
            return xml;
        });
        Assert.AreEqual(0, ReqifComparison.Compare(Saga(), Saga(), wrapped).Count);
    }

    [TestMethod]
    public void TheComparisonTellsWhoChangedWhat()
    {
        var agreed = Saga();
        var changedInRaC = Saga(text: "The system shall retry once.");
        var changedInFile = RoundTrip(Saga(priority: "Should", verification: "checks"));

        // Only the file changed: proposals, a relation among them.
        var proposals = ReqifComparison.Compare(agreed, agreed, changedInFile);
        CollectionAssert.AreEquivalent(new[] { "proposal SAGA:AC-RETRY-001.→checks: '' -> 'SAGA:REQ-006'", "proposal SAGA:AC-RETRY-001.→verifies: 'SAGA:REQ-006' -> ''", "proposal SAGA:REQ-006.priority: 'Could' -> 'Should'" },
            proposals.Select(difference => difference.ToString()).ToArray());

        // Only RaC changed: the file is older.
        var older = ReqifComparison.Compare(agreed, changedInRaC, RoundTrip(agreed)).Single();
        Assert.AreEqual(DifferenceKind.OutOfSync, older.Kind);
        Assert.AreEqual("out-of-sync", older.KindName);

        // Both changed the same field, each its own way.
        var conflict = ReqifComparison.Compare(agreed, changedInRaC, RoundTrip(Saga(text: "The system shall never retry."))).Single();
        Assert.AreEqual(DifferenceKind.Conflict, conflict.Kind);

        // Both made the same change: nothing to do.
        Assert.AreEqual(0, ReqifComparison.Compare(agreed, changedInRaC, RoundTrip(changedInRaC)).Count);

        // Without an agreement, RaC is taken as agreed.
        Assert.AreEqual(3, ReqifComparison.Compare(null, agreed, changedInFile).Count(difference => difference.Kind == DifferenceKind.Proposal));
    }

    [TestMethod]
    public void AnObjectThatIsAddedOrRemovedIsTold()
    {
        var read = RoundTrip(Saga(), xml =>
        {
            // The tool deletes REQ-007 and copies REQ-006 into a new object, which has no ForeignID.
            var deleted = Value(xml, "SAGA:REQ-007", "ReqIF.Name").Parent!.Parent!;
            foreach (var reference in xml.Descendants().Where(element => element.Value.Trim() == deleted.Attribute("IDENTIFIER")!.Value && element.Name.LocalName == "SPEC-OBJECT-REF").ToArray())
                reference.Ancestors().First(ancestor => ancestor.Name.LocalName is "SPEC-RELATION" or "SPEC-HIERARCHY").Remove();
            deleted.Remove();
            var copy = new XElement(Value(xml, "SAGA:REQ-006", "ReqIF.Name").Parent!.Parent!);
            copy.SetAttributeValue("IDENTIFIER", "_new");
            var foreignId = copy.Descendants(Reqif + "ATTRIBUTE-VALUE-STRING").Single(value => value.Attribute("THE-VALUE")!.Value == "SAGA:REQ-006");
            foreignId.Remove();
            xml.Descendants(Reqif + "SPEC-OBJECTS").Single().Add(copy);
            return xml;
        });
        var differences = ReqifComparison.Compare(Saga(), Saga(), read);
        CollectionAssert.AreEquivalent(new[] { "removed SAGA:REQ-007", "added _new" }, differences.Select(difference => difference.ToString()).ToArray());
        Assert.AreEqual("retryRejectedPaymentOnce", differences.Single(difference => difference.Kind == DifferenceKind.Added).Object![RequirementField.Name]);
    }

    [TestMethod]
    public void WhatTheReaderCannotReadIsReported()
    {
        // A value outside RaC's vocabulary, and an attribute of the tool.
        var read = RoundTrip(Saga(), xml =>
        {
            var priority = xml.Descendants(Reqif + "ENUM-VALUE").Single(value => value.Attribute("LONG-NAME")!.Value == "Could");
            priority.SetAttributeValue("LONG-NAME", "Nice to have");
            var type = xml.Descendants(Reqif + "SPEC-OBJECT-TYPE").Single(item => item.Attribute("LONG-NAME")!.Value == ReqifProfile.RequirementType);
            type.SetAttributeValue("LONG-NAME", "Tool Requirement");
            return xml;
        });
        // The relations to the requirements that are not read are not read either.
        CollectionAssert.AreEquivalent(new[] { "reqif-type", "reqif-relation" }, read.Diagnostics.Select(diagnostic => diagnostic.Code).Distinct().ToArray());
        Assert.IsFalse(read.Document!.Objects.Any(item => item.Role == ObjectRole.Requirement));

        var value = RoundTrip(Saga(), xml =>
        {
            xml.Descendants(Reqif + "ENUM-VALUE").Single(item => item.Attribute("LONG-NAME")!.Value == "Could").SetAttributeValue("LONG-NAME", "Nice to have");
            return xml;
        });
        Assert.AreEqual("reqif-value", value.Diagnostics.Single().Code);
        Assert.AreEqual(0, ReqifComparison.Compare(Saga(), Saga(), value).Count, "a value that is not read is no change");

        // Not ReqIF, and ReqIF that the schema refuses.
        var html = ReqifReader.Read(Encoding.UTF8.GetBytes("<html/>"), archive: false);
        Assert.IsTrue(html.HasErrors && html.Document == null, string.Join("\n", html.Diagnostics));
        var invalid = RoundTrip(Saga(), xml =>
        {
            xml.Descendants(Reqif + "REQ-IF-HEADER").Single().Element(Reqif + "CREATION-TIME")!.Value = "yesterday";
            return xml;
        });
        Assert.IsTrue(invalid.HasErrors);
        Assert.IsNull(invalid.Document);
        Assert.IsTrue(invalid.Diagnostics.All(diagnostic => diagnostic.Code is "reqif-schema" or "reqif-read"), string.Join("\n", invalid.Diagnostics));

        // Two objects with one ForeignID.
        var twice = RoundTrip(Saga(), xml =>
        {
            Value(xml, "SAGA:REQ-007", ReqifProfile.ForeignId).SetAttributeValue("THE-VALUE", "SAGA:REQ-006");
            return xml;
        });
        Assert.AreEqual("reqif-duplicate-id", twice.Diagnostics.Single(diagnostic => diagnostic.Severity == ReqifSeverity.Error).Code);
    }

    [TestMethod]
    public void AnAgreementGivesTheSameBytesAndReadsBack()
    {
        var agreement = new ReqifAgreement(Saga(), AsOf);
        var text = agreement.Write();
        Assert.AreEqual(text, new ReqifAgreement(Saga(), AsOf).Write());
        var back = ReqifAgreement.Read(ReqifAgreement.FileName, text);
        Assert.AreEqual(AsOf, back.AsOf);
        Assert.AreEqual(text, back.Write());
        Assert.ThrowsExactly<InvalidDataException>(() => ReqifAgreement.Read(ReqifAgreement.FileName, "{\"schema\": 9}"));
    }

    [TestMethod]
    public void AnIdentifierIsAnXsdIdForEveryRacId()
    {
        foreach (var id in new[] { "SAGA:REQ-006", "part-orders", "SAGA:TEST:Saga.Tests:Saga.Tests.OrderSagaRetryTests.RetryFirstRejection", "a b" })
            Assert.AreEqual(ReqifProfile.Identifier("object", id), System.Xml.XmlConvert.VerifyNCName(ReqifProfile.Identifier("object", id)));
        Assert.AreEqual("Saga.reqif", ReqifWriter.Entry("Saga"));
        Assert.AreEqual("Order-System.reqif", ReqifWriter.Entry("Order System"));
    }
}
