using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;

namespace RaC.Modeling.Tests;

/// <summary>
/// What the reverse rules write in the system, whatever language the code was read from: the readers of every language give the
/// same model, so a new field, an optional value or a list, and a rename that someone decides change the same characters of
/// SagaMessages.sysml. Each language's tests change its own code, then call these.
/// </summary>
internal static class ReverseRules
{
    public const string Messages = "models/system/SagaMessages.sysml";
    public const string Attempt = "Contracts.uml#contracts.property.request-payment-attempt";
    private const string AttemptInSysml = "attribute attempt : Integer {\n            doc /* 1 for";

    private static Inspection Inspect(SagaCopy copy, string plan, InspectionSource code) => DesignInspector.Preview(copy.Load(), plan, code);

    private static ApplyResult Apply(SagaCopy copy, Inspection inspection, InspectionSource code) => DesignInspector.Apply(copy.Manifest, inspection.Token!, code);

    private static string Shown(Inspection inspection) =>
        string.Join("\n", inspection.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()).Concat(inspection.Findings.Select(finding => finding.ToString()))
            .Concat(inspection.Files.Select(file => $"writes {file.Path}")).Append(inspection.Message));

    private static string Text(SagaCopy copy) => File.ReadAllText(Path.Combine(copy.Root, Messages)).Replace("\r\n", "\n");

    private static void AssertCleanAfterwards(SagaCopy copy, string plan, InspectionSource code)
    {
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);
        var again = Inspect(copy, plan, code);
        Assert.AreEqual(DesignStatus.Clean, again.Status, Shown(again));
    }

    /// <summary>RequestPayment of <paramref name="code"/> has a new optional text field Currency.</summary>
    public static void NewFieldBecomesAnAttribute(SagaCopy copy, string plan, InspectionSource code, string location)
    {
        var inspection = Inspect(copy, plan, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual((FindingKind.Proposal, "contracts", "RequestPayment.Currency", Messages, "field-to-attribute@1.3.0", location),
            (finding.Kind, finding.Unit, finding.Subject, finding.Owner, finding.Rule, finding.Location));
        StringAssert.Contains(finding.Message, "currency : String [0..1], with the ID request-payment-currency.");
        var added = "        attribute currency : String [0..1] { @Id { id = \"request-payment-currency\"; } }\n";
        Assert.AreEqual($"{Messages}(15,1): '' becomes '{added}'", inspection.Edits.Single().ToString());

        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection, code).Status);
        var item = "            @Id { id = \"request-payment-attempt\"; }\n        }\n";
        Assert.AreEqual(Fixtures.SagaText(Messages).ReplaceOnce(item, item + added), Text(copy));
        AssertCleanAfterwards(copy, plan, code);
    }

    /// <summary><paramref name="optional"/> makes Attempt an optional integer, then <paramref name="listed"/> a list of integers.</summary>
    public static void OptionalOrListBecomesAMultiplicity(SagaCopy copy, string plan, InspectionSource optional, Action listing, InspectionSource listed)
    {
        var inspection = Inspect(copy, plan, optional);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual((FindingKind.Proposal, Attempt, Messages, "multiplicity-to-multiplicity@1.3.0"), (finding.Kind, finding.Element, finding.Owner, finding.Rule));
        StringAssert.Contains(finding.Message, "Its multiplicity was 1..1, and this side has 0..1.");
        Assert.AreEqual($"{Messages}(11,36): '' becomes ' [0..1]'", inspection.Edits.Single().ToString());
        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection, optional).Status);
        Assert.AreEqual(Fixtures.SagaText(Messages).ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("Integer", "Integer [0..1]")), Text(copy));
        AssertCleanAfterwards(copy, plan, optional);

        // A list of the same type replaces the multiplicity that the system has now.
        listing();
        var list = Inspect(copy, plan, listed);
        Assert.AreEqual($"{Messages}(11,37): '[0..1]' becomes '[*]'", string.Join("\n", list.Edits), Shown(list));
        Assert.AreEqual(DesignStatus.Clean, Apply(copy, list, listed).Status);
        StringAssert.Contains(Text(copy), "attribute attempt : Integer [*] {");
        AssertCleanAfterwards(copy, plan, listed);
    }

    /// <summary>
    /// The code of <paramref name="plan"/> has a public value PaymentNote, made as RequestPayment is: an order ID and an
    /// attempt. It becomes a type of the plan's refinement, and no text of the system changes.
    /// </summary>
    /// <param name="attempt">The primitive that the attempt is read as: Integer, or Real from a language whose numbers are not told apart without a design.</param>
    public static void NewValueBecomesATypeOfThePlan(SagaCopy copy, string plan, InspectionSource code, string location, string attempt = "Integer")
    {
        var refinement = $"models/design/{plan}.design.uml";
        var inspection = Inspect(copy, plan, code);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual((FindingKind.Proposal, plan.ToLowerInvariant(), "PaymentNote", refinement, "type-to-refinement@1.3.0", location),
            (finding.Kind, finding.Unit, finding.Subject, finding.Owner, finding.Rule, finding.Location), Shown(inspection));
        StringAssert.Contains(finding.Message, $"A type that the system does not have: a value PaymentNote of orderId : String, attempt : {attempt}.");
        Assert.IsEmpty(inspection.Edits);
        var system = File.ReadAllText(Path.Combine(copy.Root, Messages));

        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection, code).Status);
        var note = Interchange.Uml.Xmi.Read($"{plan}.design.uml", File.ReadAllText(Path.Combine(copy.Root, refinement))).Root.Owned("packagedElement").Single(element => element.Name == "PaymentNote");
        var id = $"{plan.ToLowerInvariant()}.design.payment-note";
        Assert.AreEqual(("DataType", id), (note.Metaclass, note.Id));
        CollectionAssert.AreEqual(new[] { $"{id}.order-id orderId String", $"{id}.attempt attempt {attempt}" },
            note.Owned("ownedAttribute").Select(attribute => $"{attribute.Id} {attribute.Name} {attribute.Targets("type").Single().Id}").ToArray());
        Assert.AreEqual(system, File.ReadAllText(Path.Combine(copy.Root, Messages)));
        AssertCleanAfterwards(copy, plan, code);
    }

    /// <summary><paramref name="code"/> renames Attempt to Tries; the inspection without a decision finds it ambiguous.</summary>
    public static void DecidedRenameRenamesTheAttribute(SagaCopy copy, string plan, InspectionSource code)
    {
        var edited = copy.Snapshot();
        var ambiguous = Inspect(copy, plan, code);
        Assert.AreEqual((FindingKind.Ambiguous, "RequestPayment.Tries"), (ambiguous.Findings.Single().Kind, ambiguous.Findings.Single().Subject), Shown(ambiguous));
        StringAssert.Contains(ambiguous.Findings.Single().Resolution, "--decide RequestPayment.Tries=rename");

        var decided = code with { Renamed = new HashSet<string>(["RequestPayment.Tries"]) };
        var inspection = Inspect(copy, plan, decided);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual((FindingKind.Proposal, Attempt, Messages, "name-to-name@1.3.0"), (finding.Kind, finding.Element, finding.Owner, finding.Rule));
        Assert.AreEqual($"{Messages}(11,19): 'attempt' becomes 'tries'", inspection.Edits.Single().ToString());
        SagaCopy.AssertSame(edited, copy.Snapshot());

        // The token covers the decision: without it, the apply is not the one that was reviewed.
        Assert.AreEqual(DesignStatus.Conflict, Apply(copy, inspection, code).Status);
        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection, decided).Status);
        Assert.AreEqual(Fixtures.SagaText(Messages).ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt", "tries")), Text(copy));
        AssertCleanAfterwards(copy, plan, code);
    }
}
