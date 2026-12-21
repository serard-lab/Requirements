using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.CSharp;
using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Templates.CSharp;
using RaC.Templates.CSharp.CSharp15.Product;

namespace RaC.Modeling.Tests;

/// <summary>
/// The reverse direction, on the Saga system (§4 of PLAN.RAC.MODELING.md): the C# that rac design generate wrote and
/// someone changed, or a UML file that another tool changed, is read back, and each difference goes to the owner of the
/// fact as a proposal, or is named as a finding. Nothing is built: the sources are read as text.
/// </summary>
[TestClass]
public sealed class InspectionTests
{
    private const string Messages = "models/system/SagaMessages.sysml", System = "models/system/Saga.sysml", Baseline = "models/baseline.json";
    private const string RequestPayment = "Contracts.CSharp/Contracts.CSharp/RequestPayment.cs", Coordinator = "Orders.CSharp/Orders.CSharp/OrderCoordinator.cs";
    private const string Refinement = "models/design/Orders.design.uml";
    private const string Attempt = "Contracts.uml#contracts.property.request-payment-attempt";

    // The attribute of RequestPayment: PaymentRejected has one of the same name.
    private const string AttemptInSysml = "attribute attempt : Integer {\n            doc /* 1 for";

    private static CSharpCode Code(string? output = null) => new(product => product + CSharpTransformer.Suffix, CSharpTransformer.Suffix, output);

    private static Generation Generate(SagaCopy copy) =>
        DesignGenerator.Preview(copy.Load(), "Orders", "csharp", new CSharp15ProductProfile(), product => product + CSharpTransformer.Suffix);

    /// <summary>A copy of the Saga workspace whose designs are accepted and whose C# was generated, with its files as they are then.</summary>
    private static (SagaCopy Copy, Dictionary<string, string> Files) Generated(Action<SagaCopy>? before = null)
    {
        var copy = new SagaCopy();
        before?.Invoke(copy);
        copy.Accept();
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(Generate(copy).Token!, Generate(copy)).Status);
        return (copy, copy.Snapshot());
    }

    private static Inspection Inspect(SagaCopy copy, string plan = "Orders", InspectionSource? source = null) => DesignInspector.Preview(copy.Load(), plan, source ?? Code());

    private static ApplyResult Apply(SagaCopy copy, Inspection inspection, InspectionSource? source = null) => DesignInspector.Apply(copy.Manifest, inspection.Token!, source ?? Code());

    private static string Shown(Inspection inspection) =>
        string.Join("\n", inspection.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()).Concat(inspection.Findings.Select(finding => finding.ToString())).Append(inspection.Message));

    private static string Text(SagaCopy copy, string path) => File.ReadAllText(Path.Combine(copy.Root, path)).Replace("\r\n", "\n");

    // ---- An unchanged round trip is empty ----

    [TestMethod]
    public void CodeThatNobodyChangedAsksForNothing()
    {
        var (copy, files) = Generated();
        using var _ = copy;
        // The generation recorded what each workspace agrees with: the fields of the element behind each declaration.
        StringAssert.Contains(Text(copy, "Contracts.CSharp/.rac-design.json"), $"\"{Attempt}\"");
        StringAssert.Contains(Text(copy, "Orders.CSharp/.rac-design.json"), "\"Orders.uml#orders.component.part-orders\"");

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        Assert.IsEmpty(inspection.Findings);
        Assert.IsEmpty(inspection.Files);
        Assert.IsNull(inspection.Token);
        SagaCopy.AssertSame(files, copy.Snapshot());
    }

    [TestMethod]
    public void WhatAProductKeepsToItselfIsNotPartOfItsDesign()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        // A private cache, an internal helper and the body of an operation: none of them is a declaration of the product.
        copy.Edit(Coordinator, text => text
            .ReplaceOnce("    public bool PaymentRetry", "    private readonly Dictionary<string, int> attempts = new();\n    internal int Seen(string order) => attempts.GetValueOrDefault(order);\n    public bool PaymentRetry")
            .ReplaceOnce("""throw new NotImplementedException("Not implemented: SAGA:OP-HANDLE")""", "RejectionOutcome.Ignored"));
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
        Assert.IsNull(inspection.Token);
        // The next generation leaves the file as its author wrote it.
        var generation = Generate(copy);
        Assert.AreEqual(DesignStatus.Clean, generation.Status);
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(generation.Token!, Generate(copy)).Status);
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    // ---- A public operation of the code is a refinement of the plan ----

    [TestMethod]
    public void APublicOperationOfTheCodeBecomesARefinementOfItsPlanOnly()
    {
        var (copy, files) = Generated();
        using var _ = copy;
        copy.Edit(Coordinator, text => text.ReplaceOnce("    public bool PaymentRetry", "    public bool CancelOrder(string orderId, PaymentRejected last) => false;\n    public bool PaymentRetry"));
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual("orders", finding.Unit);
        Assert.AreEqual("OrderCoordinator.CancelOrder", finding.Subject);
        Assert.AreEqual(Refinement, finding.Owner);
        Assert.AreEqual("operation-to-refinement@1.3.0", finding.Rule);
        Assert.AreEqual("Orders.CSharp/Orders.CSharp/OrderCoordinator.cs(8,17)", finding.Location);
        StringAssert.Contains(finding.Message, "Only an explicit binding in the system makes it an obligation.");
        // The operation is local to Orders: nobody else uses it, and no text of the system changes.
        CollectionAssert.AreEqual(new[] { "owner: Orders (csharp, rust, typescript)", "checks to run again: SAGA:AC-RETRY-001 of SAGA:REQ-006, SAGA:AC-RETRY-002 of SAGA:REQ-006" }, finding.Impact.ToArray());
        Assert.IsEmpty(inspection.Edits);
        var planned = inspection.Files.Select(file => $"{file.Action} {file.Path}").ToArray();
        CollectionAssert.Contains(planned, $"create {Refinement}");
        CollectionAssert.Contains(planned, "update .rac/models/Orders.uml");
        CollectionAssert.Contains(planned, $"update {Baseline}");
        CollectionAssert.Contains(planned, "update Orders.CSharp/.rac-design.json");
        Assert.IsFalse(planned.Any(file => file.Contains(".sysml") || file.Contains("Contracts") || file.Contains("Payments")), string.Join("\n", planned));
        // Four elements are added to the design of Orders. No other plan uses them: only the requirements of the system point to the component.
        CollectionAssert.AreEqual(new[] { "Operation cancelOrder", "Parameter last", "Parameter orderId", "Parameter result" },
            inspection.Changes.Select(change => $"{change.Change.Metaclass} {change.Change.Name}").ToArray());
        Assert.IsTrue(inspection.Changes.All(change => change.Change.Kind == UmlChangeKind.Added && change.Unit == "orders" && change.Consumers.SequenceEqual(["system"])));
        StringAssert.Matches(inspection.Token, new(@"\Ainspect:orders@csharp:[0-9a-f]{32}\z"));
        Assert.AreEqual(("orders", "csharp"), DesignInspector.Selection(inspection.Token!));
        Assert.IsTrue(DesignInspector.IsProposal(inspection.Token!));
        // A preview writes nothing.
        SagaCopy.AssertSame(edited, copy.Snapshot());

        var result = Apply(copy, inspection);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        var applied = copy.Snapshot();
        // The system, the shared package and the other plan keep their bytes. So does the code.
        foreach (var path in new[] { Messages, System, "models/plans.yaml", ".rac/models/Contracts.uml", ".rac/models/Payments.uml", Coordinator, RequestPayment }) Assert.AreEqual(edited[path], applied[path], path);
        Assert.AreNotEqual(files[Baseline], applied[Baseline]);

        // The refinement file refines the component by its ID, and types the operation by what the designs have.
        var refinement = Xmi.Read("Orders.design.uml", Text(copy, Refinement));
        var operation = refinement.Root.Descendants().Single(element => element.Metaclass == "Operation");
        Assert.AreEqual("cancelOrder", operation.Name);
        CollectionAssert.AreEqual(new[] { "orderId in PrimitiveTypes#String", "last in Contracts.uml#contracts.type.item-payment-rejected", "result return PrimitiveTypes#Boolean" },
            operation.Owned("ownedParameter").Select(parameter => $"{parameter.Name} {parameter["direction"]} {Short(parameter.Targets("type").Single())}").ToArray());
        Assert.AreEqual("Orders.uml#orders.component.part-orders", refinement.Root.Descendants().Single(element => element.Metaclass == "Abstraction").Targets("supplier").Single().ToString());

        // The effective design has the operation, and nothing of it is an obligation of the system.
        var workspace = copy.Load();
        Assert.AreEqual(DesignStatus.Clean, workspace.Derive().Status);
        var component = workspace.Designs!.Resource("orders")!.Elements()["orders.component.part-orders"];
        CollectionAssert.AreEqual(new[] { "handlePaymentRejection", "cancelOrder" }, component.Owned("ownedOperation").Select(owned => owned.Name).ToArray());
        Assert.IsTrue(workspace.Designs.Requirements.All(requirement => requirement.Realizations.All(realization => !realization.Target.Contains("cancel"))));

        // The round trip is now empty in both directions: the code agrees, and a generation changes nothing.
        var again = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, again.Status, Shown(again));
        Assert.AreEqual(DesignStatus.Clean, Generate(copy).Status);
        SagaCopy.AssertSame(applied, copy.Snapshot());
    }

    private static string Short(UmlReference reference) => $"{(reference.Resource == Uml.PrimitiveTypes ? "PrimitiveTypes" : reference.Resource)}#{reference.Id}";

    // ---- A field of a shared contract goes back to the system ----

    [TestMethod]
    public void ATypeOfASharedFieldGoesBackToTheSystemAndNamesEveryConsumer()
    {
        // The author of the system writes CR LF line ends and a byte order mark: both are theirs to keep.
        var (copy, files) = Generated(workspace => File.WriteAllBytes(Path.Combine(workspace.Root, Messages),
            [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(Fixtures.SagaText(Messages).Replace("\n", "\r\n"))]));
        using var _ = copy;
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "string Attempt"));
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        // The field is in the shared package, whatever plan was selected, and the system owns it.
        Assert.AreEqual("contracts", finding.Unit);
        Assert.AreEqual("RequestPayment.Attempt", finding.Subject);
        Assert.AreEqual(Attempt, finding.Element);
        Assert.AreEqual(Messages, finding.Owner);
        Assert.AreEqual("type-to-type@1.3.0", finding.Rule);
        StringAssert.Contains(finding.Message, "Its type was Integer, and this side has String.");
        // Every consumer is named with its languages, PHP included, and the check to run again.
        CollectionAssert.AreEqual(new[]
        {
            "owner: Contracts (shared package)", "uses it: Orders (csharp, rust, typescript)", "uses it: Payments (php, powershell, python)", "checks to run again: SAGA:AC-RETRY-001 of SAGA:REQ-006, SAGA:AC-RETRY-002 of SAGA:REQ-006, SAGA:AC-REJECT-001 of SAGA:REQ-013"
        }, finding.Impact.ToArray());
        Assert.AreEqual($"{Messages}(11,29): 'Integer' becomes 'String'", inspection.Edits.Single().ToString());
        // The payloads of the message are the system's: the review is told which ones the new type contradicts.
        CollectionAssert.AreEqual(new[]
        {
            "models/payloads/RequestPayment/valid/attempt-with-a-fraction-of-zero.json(1,1)", "models/payloads/RequestPayment/valid/attribute-of-a-later-version.json(1,1)",
            "models/payloads/RequestPayment/valid/first.json(1,1)", "models/payloads/RequestPayment/invalid/attempt-as-text.json(1,1)"
        }, inspection.Diagnostics.Where(diagnostic => diagnostic.Code == "payload").Select(diagnostic => diagnostic.Location).ToArray(), Shown(inspection));
        Assert.IsTrue(inspection.Diagnostics.Where(diagnostic => diagnostic.Code == "payload").All(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning
            && diagnostic.Message.StartsWith("Once this proposal is applied: ", StringComparison.Ordinal)));
        var change = inspection.Changes.Single(change => change.Change.Element == Attempt);
        Assert.AreEqual("type", change.Change.Field);
        Assert.AreEqual("contracts", change.Unit);
        CollectionAssert.AreEqual(new[] { "orders", "payments" }, change.Consumers.ToArray());
        var planned = inspection.Files.Select(file => $"{file.Action} {file.Path}").ToArray();
        CollectionAssert.Contains(planned, $"update {Messages}");
        CollectionAssert.Contains(planned, "update .rac/models/Contracts.uml");
        CollectionAssert.Contains(planned, $"update {Baseline}");
        CollectionAssert.Contains(planned, "update Contracts.CSharp/.rac-design.json");
        SagaCopy.AssertSame(edited, copy.Snapshot());

        var result = Apply(copy, inspection);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        // Seven characters of the system text changed. Every other byte is the author's: the line ends, the mark, the comments.
        var expected = Fixtures.SagaText(Messages).ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("Integer", "String")).Replace("\n", "\r\n");
        CollectionAssert.AreEqual((byte[])[.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(expected)], File.ReadAllBytes(Path.Combine(copy.Root, Messages)));
        var applied = copy.Snapshot();
        foreach (var path in new[] { System, "models/plans.yaml", RequestPayment, Coordinator }) Assert.AreEqual(edited[path], applied[path], path);
        Assert.IsFalse(applied.ContainsKey(Refinement));

        // The system now says what the code says: the design, its baseline and the code agree, and nothing is pending.
        var workspace = copy.Load();
        Assert.AreEqual(DesignStatus.Clean, workspace.Derive().Status);
        Assert.AreEqual($"{Uml.PrimitiveTypes}#String", DesignFacts.Of(workspace.Designs!)[Attempt]["type"]);
        var again = Inspect(copy);
        Assert.AreEqual(DesignStatus.Clean, again.Status, Shown(again));
        // The other plan sees the same contract.
        Assert.AreEqual("field Attempt: text", UmlToProduct.Derive(workspace.Designs!, "contracts").Model!.Product!.Describe().Split('\n').Last(line => line.Contains("Attempt")).Trim());
        SagaCopy.AssertSame(applied, copy.Snapshot());
        Assert.AreNotEqual(files[Baseline], applied[Baseline]);
    }

    [TestMethod]
    public void ANewFieldOfAMessageBecomesAnAttributeOfItsItem()
    {
        var (copy, _) = Generated();
        using var _ = copy;
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "int Attempt, string? Currency"));

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual((FindingKind.Proposal, "contracts", "RequestPayment.Currency", Messages, "field-to-attribute@1.3.0"), (finding.Kind, finding.Unit, finding.Subject, finding.Owner, finding.Rule));
        StringAssert.Contains(finding.Message, "currency : String [0..1], with the ID request-payment-currency.");
        // One line before the } of the item, indented as its members, with an ID of its own.
        var added = "        attribute currency : String [0..1] { @Id { id = \"request-payment-currency\"; } }\n";
        Assert.AreEqual($"{Messages}(15,1): '' becomes '{added}'", inspection.Edits.Single().ToString());
        CollectionAssert.Contains(inspection.Changes.Select(change => (change.Change.Kind, change.Change.Element)).ToArray(), (UmlChangeKind.Added, "Contracts.uml#contracts.property.request-payment-currency"));

        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection).Status);
        var item = "            @Id { id = \"request-payment-attempt\"; }\n        }\n";
        Assert.AreEqual(Fixtures.SagaText(Messages).ReplaceOnce(item, item + added), Text(copy, Messages));
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, Shown(Inspect(copy)));
    }

    [TestMethod]
    public void AnOptionalValueOrAListInCodeBecomesAMultiplicityOfTheAttribute()
    {
        var (copy, _) = Generated();
        using var _ = copy;
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "int? Attempt"));

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual((FindingKind.Proposal, Attempt, Messages, "multiplicity-to-multiplicity@1.3.0"), (finding.Kind, finding.Element, finding.Owner, finding.Rule));
        StringAssert.Contains(finding.Message, "Its multiplicity was 1..1, and this side has 0..1.");
        Assert.AreEqual($"{Messages}(11,36): '' becomes ' [0..1]'", inspection.Edits.Single().ToString());
        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection).Status);
        Assert.AreEqual(Fixtures.SagaText(Messages).ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("Integer", "Integer [0..1]")), Text(copy, Messages));
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, Shown(Inspect(copy)));

        // A list of the same type replaces the multiplicity that the system has now.
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int? Attempt", "IReadOnlyList<int> Attempt"));
        var listed = Inspect(copy);
        Assert.AreEqual($"{Messages}(11,37): '[0..1]' becomes '[*]'", listed.Edits.Single().ToString(), Shown(listed));
        Assert.AreEqual(DesignStatus.Clean, Apply(copy, listed).Status);
        StringAssert.Contains(Text(copy, Messages), "attribute attempt : Integer [*] {");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, Shown(Inspect(copy)));
    }

    [TestMethod]
    public void AFieldThatBothSidesChangedIsOneConflictAndNothingIsWritten()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        // The system narrows the field to a number with a fraction, while the code makes it a text.
        copy.Edit(Messages, text => text.ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("Integer", "Real")));
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "string Attempt"));
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Conflict, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Conflict, finding.Kind);
        Assert.AreEqual("RequestPayment.Attempt", finding.Subject);
        Assert.AreEqual(Attempt, finding.Element);
        StringAssert.Contains(finding.Message, "Both sides changed its type: Integer was accepted, the owner now has Real, and this side has String.");
        Assert.AreEqual("Contracts.CSharp/Contracts.CSharp/RequestPayment.cs(3,60)", finding.Location);
        Assert.IsNull(inspection.Token);
        Assert.IsEmpty(inspection.Files);
        Assert.IsEmpty(inspection.Edits);

        // No token applies it: the baseline and every file stay as they are.
        var result = DesignInspector.Apply(copy.Manifest, $"inspect:orders@csharp:{new string('0', 32)}", Code());
        Assert.AreEqual(DesignStatus.Conflict, result.Status);
        Assert.IsEmpty(result.Written);
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    // ---- The owner moved, and the code did not ----

    [TestMethod]
    public void CodeThatDidNotFollowTheSystemIsOutOfSyncAndIsNeverTakenForAChange()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        // The system renames the attribute, whose ID stays, and gives it another type. Both are accepted.
        copy.Edit(Messages, text => text.ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt : Integer", "tryCount : Real")));
        copy.Accept();
        var accepted = copy.Snapshot();

        // The code still has what it was generated with. RaC has no patcher for a file of its author: it shows the change.
        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.OutOfSync, finding.Kind);
        Assert.AreEqual("RequestPayment.Attempt", finding.Subject);
        StringAssert.Contains(finding.Message, "The system renamed this field to TryCount, and the code still has Attempt.");
        Assert.AreEqual("Rename RequestPayment.Attempt to TryCount in the code.", finding.Resolution);
        Assert.IsNull(inspection.Token);
        Assert.IsEmpty(inspection.Files);

        // Someone renames the field, and leaves its type: the type is still the one that the system had before.
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "int TryCount"));
        inspection = Inspect(copy);
        finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.OutOfSync, finding.Kind);
        Assert.AreEqual("RequestPayment.TryCount", finding.Subject);
        StringAssert.Contains(finding.Message, "The owner changed its type from Integer to Real, and this side still has Integer.");
        Assert.IsEmpty(inspection.Edits);

        // Once the code follows, only the record of what it agrees with is behind. Applying writes that file alone.
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int TryCount", "double TryCount"));
        var followed = copy.Snapshot();
        inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        Assert.IsEmpty(inspection.Findings);
        Assert.AreEqual("update Contracts.CSharp/.rac-design.json", string.Join("\n", inspection.Files.Select(file => $"{file.Action} {file.Path}")));
        var result = Apply(copy, inspection);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        var applied = copy.Snapshot();
        foreach (var path in followed.Keys.Where(path => path != "Contracts.CSharp/.rac-design.json")) Assert.AreEqual(followed[path], applied[path], path);
        Assert.AreEqual(accepted[Baseline], applied[Baseline]);
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status);
    }

    [TestMethod]
    public void AWorkspaceWithoutARecordIsComparedWithTheBaselineAndGetsOne()
    {
        var (copy, files) = Generated();
        using var _ = copy;
        // A workspace that was written before RaC kept the record, or whose record was not committed.
        string[] records = ["Contracts.CSharp/.rac-design.json", "Orders.CSharp/.rac-design.json"];
        foreach (var record in records) File.Delete(Path.Combine(copy.Root, record));

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        Assert.IsEmpty(inspection.Findings);
        CollectionAssert.AreEqual(records.Select(record => $"create {record}").ToArray(), inspection.Files.Select(file => $"{file.Action} {file.Path}").ToArray());
        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection).Status);
        // The code agrees with its design, so the records are those that the generation wrote.
        SagaCopy.AssertSame(files, copy.Snapshot());
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status);

        // A record that cannot be read is an error: guessing what the code agreed with could undo a change of the system.
        File.WriteAllText(Path.Combine(copy.Root, records[0]), "{");
        inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Invalid, inspection.Status);
        CollectionAssert.AreEqual(new[] { "record" }, inspection.Diagnostics.Errors());
    }

    // ---- What no rule takes back names its decision, and writes nothing ----

    [TestMethod]
    public void ARenameInTheCodeIsAmbiguousAndNamesTheDecision()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "int Tries"));
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Ambiguous, finding.Kind);
        Assert.AreEqual("RequestPayment.Tries", finding.Subject);
        StringAssert.Contains(finding.Message, "Attempt of the design is gone, and Tries is new: a rename, or another field? RaC never matches by name.");
        StringAssert.Contains(finding.Resolution, "change the name in the owner of RequestPayment, whose ID stays");
        StringAssert.Contains(finding.Resolution, "--decide RequestPayment.Tries=rename");
        Assert.IsNull(inspection.Token);
        Assert.IsEmpty(inspection.Files);
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    [TestMethod]
    public void ARenameThatSomeoneDecidesRenamesTheAttributeAndKeepsItsId()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "int Tries"));
        var edited = copy.Snapshot();
        var decided = Code() with { Renamed = new HashSet<string>(["RequestPayment.Tries"]) };

        var inspection = Inspect(copy, "Orders", decided);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual((FindingKind.Proposal, Attempt, Messages, "name-to-name@1.3.0"), (finding.Kind, finding.Element, finding.Owner, finding.Rule));
        Assert.AreEqual($"{Messages}(11,19): 'attempt' becomes 'tries'", inspection.Edits.Single().ToString());
        SagaCopy.AssertSame(edited, copy.Snapshot());

        // The token covers the decision: without it, the apply is not the one that was reviewed.
        Assert.AreEqual(DesignStatus.Conflict, Apply(copy, inspection).Status);
        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection, decided).Status);
        Assert.AreEqual(Fixtures.SagaText(Messages).ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt", "tries")), Text(copy, Messages));
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, Shown(Inspect(copy)));

        // A decision that no ambiguous finding asks for decides nothing.
        var wrong = Inspect(copy, "Orders", Code() with { Renamed = new HashSet<string>(["RequestPayment.Nothing"]) });
        Assert.AreEqual(DesignStatus.Invalid, wrong.Status);
        CollectionAssert.Contains(wrong.Diagnostics.Errors(), "decision");
    }

    [TestMethod]
    public void ARenameThatSomeoneDecidesAndANewTypeAreTwoProposals()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "string Tries"));
        var decided = Code() with { Renamed = new HashSet<string>(["RequestPayment.Tries"]) };

        var inspection = Inspect(copy, "Orders", decided);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        CollectionAssert.AreEqual(new[] { "name-to-name@1.3.0", "type-to-type@1.3.0" }, inspection.Findings.Select(finding => finding.Rule).Order(StringComparer.Ordinal).ToArray(), Shown(inspection));
        Assert.IsTrue(inspection.Findings.All(finding => finding.Element == Attempt && finding.Subject == "RequestPayment.Tries"), Shown(inspection));
        CollectionAssert.AreEqual(new[] { $"{Messages}(11,19): 'attempt' becomes 'tries'", $"{Messages}(11,29): 'Integer' becomes 'String'" },
            inspection.Edits.Select(edit => edit.ToString()).Order(StringComparer.Ordinal).ToArray());

        Assert.AreEqual(DesignStatus.Clean, Apply(copy, inspection, decided).Status);
        Assert.AreEqual(Fixtures.SagaText(Messages).ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt : Integer", "tries : String")), Text(copy, Messages));
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, Shown(Inspect(copy)));
    }

    [TestMethod]
    public void WhatNoRuleTakesBackIsReportedWithItsPlace()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(Coordinator, text => text
            // The signature of an operation that an action of the system is allocated to.
            .ReplaceOnce("HandlePaymentRejection(PaymentRejected rejection)", "HandlePaymentRejection(PaymentRejected rejection, bool final)")
            .ReplaceOnce("    public bool PaymentRetry", "    public int Seen;\n    public Task<bool> CancelLater(string orderId) => Task.FromResult(false);\n    public bool PaymentRetry")
            + "\npublic sealed record Receipt(string OrderId) { public int Total() => 0; }\n\npublic struct Money { }\n");
        copy.Edit("Orders.CSharp/Orders.CSharp/PaymentPortInput.cs", text => text.ReplaceOnce("void Rejected(PaymentRejected message);", "void Rejected(PaymentRejected message);\n    void Settled(string orderId);"));
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        Assert.IsTrue(inspection.Findings.All(finding => finding.Kind == FindingKind.Unmapped), Shown(inspection));
        var found = inspection.Findings.ToDictionary(finding => finding.Subject, finding => finding);
        CollectionAssert.AreEquivalent(new[] { "OrderCoordinator.HandlePaymentRejection", "OrderCoordinator.Seen", "OrderCoordinator.CancelLater", "Receipt", "Money", "PaymentPortInput.Settled" }, found.Keys.ToArray());
        StringAssert.Contains(found["OrderCoordinator.HandlePaymentRejection"].Message, "Only the action in the system changes a signature that it is traced to.");
        StringAssert.Contains(found["OrderCoordinator.Seen"].Message, "It is a public field or event.");
        StringAssert.Contains(found["OrderCoordinator.CancelLater"].Message, "Task<bool> has no plain type in UML");
        StringAssert.Contains(found["Receipt"].Message, "no rule takes it to the refinement of the plan: it has public members besides its fields.");
        StringAssert.Contains(found["Money"].Message, "It is a struct.");
        StringAssert.Contains(found["PaymentPortInput.Settled"].Message, "The code adds an operation to the contract of a port");
        Assert.IsTrue(inspection.Findings.All(finding => finding.Location != null && finding.Location.StartsWith("Orders.CSharp/Orders.CSharp/", StringComparison.Ordinal)), Shown(inspection));
        // Nothing of this can be written, so there is nothing to apply.
        Assert.IsNull(inspection.Token);
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    [TestMethod]
    public void CodeThatTheParserRefusesIsNotCompared()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "int Attempt,"));
        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Invalid, inspection.Status);
        CollectionAssert.Contains(inspection.Diagnostics.Errors(), "source");
        Assert.IsNull(inspection.Token);

        // A plan that does not select the language, a plan that the manifest does not have, and code that was never generated.
        CollectionAssert.Contains(Inspect(copy, "Payments").Diagnostics.Errors(), "target-not-selected");
        CollectionAssert.Contains(Inspect(copy, "Billing").Diagnostics.Errors(), "unknown-plan");
        using var empty = new TestDirectory();
        CollectionAssert.Contains(Inspect(copy, "Orders", Code(empty.Root)).Diagnostics.Errors(), "no-workspace");
    }

    // ---- Stale proposals and failures ----

    [TestMethod]
    public void AProposalThatIsNoLongerWhatTheFilesGiveIsRefused()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "string Attempt"));
        var inspection = Inspect(copy);
        // The code moves again after the review.
        copy.Edit(RequestPayment, text => text.ReplaceOnce("string Attempt", "bool Attempt"));
        var edited = copy.Snapshot();
        var result = Apply(copy, inspection);
        Assert.AreEqual(DesignStatus.Conflict, result.Status);
        StringAssert.Contains(result.Message, "is not what the files give now");
        SagaCopy.AssertSame(edited, copy.Snapshot());

        // So does the token of another side.
        Assert.ThrowsExactly<ArgumentException>(() => DesignInspector.Apply(copy.Manifest, Inspect(copy).Token!, new UmlFiles(copy.Root)));
    }

    [TestMethod]
    public void AFailureAfterTheFirstWriteGivesEveryFileItsBytesBack()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Edit(RequestPayment, text => text.ReplaceOnce("int Attempt", "string Attempt"));
        var edited = copy.Snapshot();
        var inspection = Inspect(copy);

        // The disk fails at the third file: the system text and a derived file were written already.
        var writes = new List<string>();
        var result = DesignInspector.Apply(copy.Manifest, inspection.Token!, Code(), path =>
        {
            writes.Add(path);
            if (writes.Count == 3) throw new IOException("The disk is full.");
        });
        Assert.AreEqual(DesignStatus.Conflict, result.Status);
        StringAssert.Contains(result.Message, "The disk is full. 3 files have their bytes back, and the baseline did not move.");
        Assert.AreEqual(Messages, writes[0]);
        SagaCopy.AssertSame(edited, copy.Snapshot());

        // The process dies instead: the journal stays, and the next apply restores the files before it reads them.
        writes.Clear();
        Assert.ThrowsExactly<InvalidOperationException>(() => DesignInspector.Apply(copy.Manifest, inspection.Token!, Code(), path =>
        {
            writes.Add(path);
            if (writes.Count == 3) throw new InvalidOperationException("The process was killed.");
        }));
        Assert.AreNotEqual(edited[Messages], copy.Snapshot()[Messages]);
        result = Apply(copy, inspection);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        StringAssert.Contains(result.Message, "An earlier apply had not ended: 3 files were restored first.");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status);
        Assert.IsFalse(Directory.Exists(Path.Combine(copy.Root, ".rac", "models-journal")));
    }

    [TestMethod]
    public void ChangesOfTheSystemThatNobodyAcceptedBlockAProposal()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        // Another attribute of the system changed, and nobody reviewed it yet.
        copy.Edit(Messages, text => text.ReplaceOnce("attribute eventId : String", "attribute eventId : Integer"));
        copy.Edit(Coordinator, text => text.ReplaceOnce("    public bool PaymentRetry", "    public bool CancelOrder(string orderId) => false;\n    public bool PaymentRetry"));
        var edited = copy.Snapshot();
        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        // Applying the proposal would also accept the other change: the review of one must not carry the other.
        StringAssert.Contains(inspection.Message, "the designs have 1 changes that nobody accepted");
        Assert.IsNull(inspection.Token);
        CollectionAssert.AreEquivalent(new[] { "Proposal OrderCoordinator.CancelOrder", "OutOfSync PaymentRejected.EventId" }, inspection.Findings.Select(finding => $"{finding.Kind} {finding.Subject}").ToArray());
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    // ---- UML files that another tool changed ----

    [TestMethod]
    public void AnExportThatNobodyChangedAsksForNothing()
    {
        using var copy = new SagaCopy();
        var accepted = copy.Accept();
        using var exported = new TestDirectory();
        copy.Load().Export(exported.Root);

        foreach (var plan in new[] { "Orders", "Payments" })
        {
            var inspection = Inspect(copy, plan, new UmlFiles(exported.Root));
            Assert.AreEqual(DesignStatus.Clean, inspection.Status, Shown(inspection));
            Assert.IsEmpty(inspection.Findings);
            Assert.IsNull(inspection.Token);
        }
        SagaCopy.AssertSame(accepted, copy.Snapshot());
        CollectionAssert.Contains(Inspect(copy, "Orders", new UmlFiles(copy.Root)).Diagnostics.Errors(), "no-file");
    }

    [TestMethod]
    public void ANameThatAUmlToolChangedRenamesTheAttributeOfTheSystem()
    {
        using var copy = new SagaCopy();
        var accepted = copy.Accept();
        using var exported = new TestDirectory();
        copy.Load().Export(exported.Root);
        // Another tool renames a property of the shared package, and adds an operation to the component of Payments.
        var contracts = Path.Combine(exported.Root, "Contracts.uml");
        File.WriteAllText(contracts, File.ReadAllText(contracts).ReplaceOnce("""xmi:id="contracts.property.request-payment-attempt" name="attempt""", """xmi:id="contracts.property.request-payment-attempt" name="tryCount"""));
        var source = new UmlFiles(exported.Root);

        // Payments is selected, a plan that has no C#: the property is still the system's, and Orders uses it too.
        var inspection = Inspect(copy, "Payments", source);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Proposal, finding.Kind);
        Assert.AreEqual(Attempt, finding.Element);
        Assert.AreEqual(Messages, finding.Owner);
        Assert.AreEqual("name-to-name@1.3.0", finding.Rule);
        CollectionAssert.Contains(finding.Impact.ToArray(), "uses it: Orders (csharp, rust, typescript)");
        CollectionAssert.Contains(finding.Impact.ToArray(), "uses it: Payments (php, powershell, python)");
        Assert.AreEqual($"{Messages}(11,19): 'attempt' becomes 'tryCount'", inspection.Edits.Single().ToString());
        // One name changes in the designs: nothing is dropped and made again.
        var change = inspection.Changes.Single();
        Assert.AreEqual((UmlChangeKind.Changed, Attempt, "name", "attempt", "tryCount"), (change.Change.Kind, change.Change.Element, change.Change.Field, change.Change.Before, change.Change.After));
        SagaCopy.AssertSame(accepted, copy.Snapshot());

        var result = Apply(copy, inspection, source);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        Assert.AreEqual(Fixtures.SagaText(Messages).ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt", "tryCount")), Text(copy, Messages));
        Assert.AreEqual(accepted[System], copy.Snapshot()[System]);
        // The change survived the regeneration: what RaC derives is now the file that the tool wrote, byte for byte.
        Assert.AreEqual(File.ReadAllText(contracts), File.ReadAllText(Path.Combine(copy.Root, ".rac/models/Contracts.uml")));
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, "Payments", source).Status);
    }

    /// <summary>The name of an element in the record of a folder of UML files, as rac design derive --out wrote it.</summary>
    private static string? Recorded(string folder, string element)
    {
        using var record = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, ".rac-uml.json")));
        Assert.AreEqual("uml", record.RootElement.GetProperty("from").GetString());
        return record.RootElement.GetProperty("agreed").TryGetProperty(element, out var fields) ? fields.GetProperty("name").GetString() : null;
    }

    [TestMethod]
    public void AChangeOfTheSystemSinceTheExportIsOutOfSyncNotAProposalToUndoIt()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        using var exported = new TestDirectory();
        copy.Load().Export(exported.Root);
        Assert.AreEqual("attempt", Recorded(exported.Root, Attempt));
        // The system renames the attribute and accepts it. The tool's files still have the name of the export.
        copy.Edit(Messages, text => text.ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt", "tries")));
        var accepted = copy.Accept();
        var source = new UmlFiles(exported.Root);

        var inspection = Inspect(copy, "Payments", source);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual((FindingKind.OutOfSync, Attempt), (finding.Kind, finding.Element), Shown(inspection));
        Assert.IsEmpty(inspection.Edits);
        Assert.IsNull(inspection.Token);
        SagaCopy.AssertSame(accepted, copy.Snapshot());

        // Without the record, the old name of the file reads as a change of the tool, to take back into the system.
        File.Delete(Path.Combine(exported.Root, ".rac-uml.json"));
        Assert.AreEqual(FindingKind.Proposal, Inspect(copy, "Payments", source).Findings.Single().Kind);
    }

    [TestMethod]
    public void AnAppliedUmlChangeMovesTheRecordOfTheFiles()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        using var exported = new TestDirectory();
        copy.Load().Export(exported.Root);
        var contracts = Path.Combine(exported.Root, "Contracts.uml");
        File.WriteAllText(contracts, File.ReadAllText(contracts).ReplaceOnce("""xmi:id="contracts.property.request-payment-attempt" name="attempt""", """xmi:id="contracts.property.request-payment-attempt" name="tryCount"""));
        var source = new UmlFiles(exported.Root);

        var inspection = Inspect(copy, "Payments", source);
        CollectionAssert.Contains(inspection.Files.Select(file => $"{file.Action} {file.Path}").ToArray(), "update .rac-uml.json");
        var result = Apply(copy, inspection, source);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        Assert.AreEqual("tryCount", Recorded(exported.Root, Attempt));
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, "Payments", source).Status);

        // The files and the system agree on tryCount now: a later change of the system is out of sync, not a conflict.
        copy.Edit(Messages, text => text.ReplaceOnce("attribute tryCount : Integer", "attribute tries : Integer"));
        copy.Accept();
        var later = Inspect(copy, "Payments", source);
        Assert.AreEqual((FindingKind.OutOfSync, Attempt), (later.Findings.Single().Kind, later.Findings.Single().Element), Shown(later));
    }

    [TestMethod]
    public void AnOperationThatAUmlToolAddsToAComponentBecomesARefinementWithItsIds()
    {
        using var copy = new SagaCopy();
        var accepted = copy.Accept();
        using var exported = new TestDirectory();
        copy.Load().Export(exported.Root);
        var orders = Path.Combine(exported.Root, "Orders.uml");
        var resource = Xmi.Read("Orders.uml", File.ReadAllText(orders));
        var operation = Uml.Operation("tool.archive", "archive");
        operation.Add("ownedParameter", Uml.Parameter("tool.archive.order", "orderId", "in", Uml.Primitive("String")));
        operation.Add("ownedParameter", Uml.Parameter("tool.archive.done", "done", "return", Uml.Primitive("Boolean")));
        resource.Elements()["orders.component.part-orders"].Add("ownedOperation", operation);
        File.WriteAllText(orders, Xmi.Write(resource));
        var source = new UmlFiles(exported.Root);

        var inspection = Inspect(copy, "Orders", source);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual((FindingKind.Proposal, "OrderCoordinator.archive", Refinement, "operation-to-refinement@1.3.0"), (finding.Kind, finding.Subject, finding.Owner, finding.Rule));
        Assert.IsEmpty(inspection.Edits);

        var result = Apply(copy, inspection, source);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);
        // The system text did not move. The refinement keeps the IDs of the tool, so the design that RaC derives is the tool's file.
        var applied = copy.Snapshot();
        foreach (var path in new[] { Messages, System, "models/plans.yaml", ".rac/models/Contracts.uml", ".rac/models/Payments.uml" }) Assert.AreEqual(accepted[path], applied[path], path);
        StringAssert.Contains(Text(copy, Refinement), "xmi:id=\"tool.archive.done\"");
        Assert.AreEqual(File.ReadAllText(orders), Text(copy, ".rac/models/Orders.uml"));
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy, "Orders", source).Status);
    }

    [TestMethod]
    public void WhatAUmlToolAddsThatNoRuleTakesBackIsNamed()
    {
        using var copy = new SagaCopy();
        var accepted = copy.Accept();
        using var exported = new TestDirectory();
        copy.Load().Export(exported.Root);
        var orders = Path.Combine(exported.Root, "Orders.uml");
        // The tool makes an attribute optional, which the system decides.
        var resource = Xmi.Read("Orders.uml", File.ReadAllText(orders));
        var retry = resource.Root.Descendants().Single(element => element.Metaclass == "Property" && element.Name == "paymentRetry");
        Uml.Bounds(retry, 0, 1);
        File.WriteAllText(orders, Xmi.Write(resource));

        var inspection = Inspect(copy, "Orders", new UmlFiles(exported.Root));
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        Assert.IsTrue(inspection.Findings.Count > 0 && inspection.Findings.All(finding => finding.Kind == FindingKind.Unmapped), Shown(inspection));
        StringAssert.Contains(inspection.Findings[0].Message, "No rule takes this back to the owner of the element.");
        Assert.IsNull(inspection.Token);
        SagaCopy.AssertSame(accepted, copy.Snapshot());
    }

    // ---- Refinement files ----

    private static RefinedOperation Cancel(string name = "cancelOrder") => new("orders.component.part-orders", name, [new("orderId", "in", Uml.Primitive("String")), new("result", "return", Uml.Primitive("Boolean"))]);

    [TestMethod]
    public void ARefinementAddsToItsComponentAndNeverChangesWhatTheSystemGave()
    {
        using var copy = new SagaCopy();
        var plan = ("orders", "Orders", "Orders.uml");
        var file = Path.Combine(copy.Root, Refinement);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        // The refinement is an input: it is read, digested and derived with the system.
        File.WriteAllText(file, Xmi.Write(Refinements.With(null, plan, "OrderCoordinator", Cancel())));
        var workspace = copy.Load();
        Assert.IsFalse(workspace.IsInvalid, string.Join("\n", workspace.Diagnostics));
        CollectionAssert.Contains(workspace.Sources.Keys, Refinement);
        var model = UmlToProduct.Derive(workspace.Designs!, "orders").Model!.Product!;
        StringAssert.Contains(model.Describe(), "CancelOrder(orderId: text): bool");
        // Adding the operation again replaces it: the IDs stay.
        var twice = Refinements.With(Xmi.Read("Orders.design.uml", File.ReadAllText(file)), plan, "OrderCoordinator", Cancel());
        Assert.AreEqual(File.ReadAllText(file), Xmi.Write(twice));

        // An operation that the system already gives is the system's.
        File.WriteAllText(file, Xmi.Write(Refinements.With(null, plan, "OrderCoordinator", Cancel("handlePaymentRejection"))));
        CollectionAssert.AreEqual(new[] { "refinement-conflict" }, copy.Load().Diagnostics.Errors());
        Assert.AreEqual(DesignStatus.Invalid, copy.Load().Derive().Status);

        // A refinement of a component that the system no longer gives is orphaned, and says so.
        File.WriteAllText(file, Xmi.Write(Refinements.With(null, plan, "OrderCoordinator", Cancel() with { Component = "orders.component.part-gone" })));
        CollectionAssert.AreEqual(new[] { "orphaned-refinement" }, copy.Load().Diagnostics.Errors());
        File.Move(file, Path.Combine(copy.Root, "models/design/Billing.design.uml"));
        CollectionAssert.AreEqual(new[] { "orphaned-refinement" }, copy.Load().Diagnostics.Errors());

        // A file that is not UML of the subset is refused with its place, and nothing is derived from it.
        File.WriteAllText(Path.Combine(copy.Root, "models/design/Billing.design.uml"), "<not-xmi>");
        var refused = copy.Load();
        CollectionAssert.AreEqual(new[] { "refinement" }, refused.Diagnostics.Errors());
        StringAssert.StartsWith(refused.Diagnostics.Single(diagnostic => diagnostic.Code == "refinement").Location, "models/design/Billing.design.uml(");
    }

    [TestMethod]
    public void ARefinementFileThatRaCWouldRewriteIsLeftToItsAuthor()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        // The author keeps a comment in the refinement file, which RaC's writer would not write back.
        var file = Path.Combine(copy.Root, Refinement);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, Xmi.Write(Refinements.With(null, ("orders", "Orders", "Orders.uml"), "OrderCoordinator", Cancel("archive"))).ReplaceOnce("<uml:Package", "<!-- Reviewed by the architects. -->\n<uml:Package"));
        var workspace = copy.Load();
        Assert.AreEqual(DesignStatus.Clean, workspace.Apply(workspace.Derive().Token).Status);
        copy.Edit(Coordinator, text => text.ReplaceOnce("    public bool PaymentRetry", "    public bool Archive(string orderId) => false;\n    public bool CancelOrder(string orderId) => false;\n    public bool PaymentRetry"));
        var edited = copy.Snapshot();

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        var finding = inspection.Findings.Single();
        Assert.AreEqual(FindingKind.Unmapped, finding.Kind);
        Assert.AreEqual("OrderCoordinator.CancelOrder", finding.Subject);
        StringAssert.Contains(finding.Message, "writing it there would rewrite the rest of the file: it is left as it is.");
        Assert.AreEqual($"Add it to {Refinement} yourself.", finding.Resolution);
        Assert.IsFalse(inspection.Files.Any(planned => planned.Path == Refinement));
        SagaCopy.AssertSame(edited, copy.Snapshot());
    }

    // ---- Types of a plan ----

    private const string Note = "Orders.CSharp/Orders.CSharp/OrderNote.cs", Urgency = "Orders.CSharp/Orders.CSharp/Urgency.cs";

    private static RefinedType NoteType(params RefinedAttribute[] more) =>
        new("OrderNote", false, [new("text", Uml.Primitive("String")), new("urgency", new(null, "orders.design.urgency"), 0, 1), .. more], []);

    private static RefinedType UrgencyType() => new("Urgency", true, [], ["Low", "High"]);

    [TestMethod]
    public void ATypeOfARefinementIsATypeOfThePlanAndOfItsProduct()
    {
        using var copy = new SagaCopy();
        var file = Path.Combine(copy.Root, Refinement);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        UmlResource Refined(RefinedType note) => Refinements.With(Refinements.With(Refinements.With(null, ("orders", "Orders"), UrgencyType()), ("orders", "Orders"), note),
            ("orders", "Orders", "Orders.uml"), "OrderCoordinator", new("orders.component.part-orders", "annotate", [new("note", "in", new(null, "orders.design.order-note")), new("result", "return", Uml.Primitive("Boolean"))]));

        // The types get IDs from their names, and so do their members. The operation takes a type of the file.
        var refinement = Refined(NoteType());
        CollectionAssert.AreEqual(new[] { "orders.design.urgency", "orders.design.urgency.low", "orders.design.urgency.high", "orders.design.order-note", "orders.design.order-note.text", "orders.design.order-note.urgency" },
            refinement.Root.Descendants().Where(element => element.Metaclass is "Enumeration" or "EnumerationLiteral" or "DataType" || element is { Metaclass: "Property" }).Select(element => element.Id).ToArray());
        // Giving a type again with another attribute replaces it, and keeps the IDs of what it had.
        var again = Refinements.With(refinement, ("orders", "Orders"), NoteType(new RefinedAttribute("author", Uml.Primitive("String"), 0, 1)));
        CollectionAssert.AreEqual(new[] { "orders.design.order-note.text", "orders.design.order-note.urgency", "orders.design.order-note.author" },
            again.Root.Descendants().Single(element => element.Name == "OrderNote").Owned("ownedAttribute").Select(element => element.Id).ToArray());

        File.WriteAllText(file, Xmi.Write(refinement));
        var workspace = copy.Load();
        Assert.IsFalse(workspace.IsInvalid, string.Join("\n", workspace.Diagnostics));
        Assert.IsFalse(workspace.Diagnostics.Any(diagnostic => diagnostic.Code == "refinement-ignored"), string.Join("\n", workspace.Diagnostics));
        var model = UmlToProduct.Derive(workspace.Designs!, "orders").Model!.Product!;
        var described = model.Describe();
        StringAssert.Contains(described, "Annotate(note: OrderNote): bool");
        var note = model.Types.Single(type => type.Name == "OrderNote");
        CollectionAssert.AreEqual(new[] { "Text: text", "Urgency: Urgency?" }, note.Fields.Select(field => $"{field.Name}: {field.Type}").ToArray());
        CollectionAssert.AreEqual(new[] { "Low", "High" }, model.Types.Single(type => type.Name == "Urgency").Cases.ToArray());
        var correspondence = workspace.Designs!.Correspondences.Single(each => each.Target == "Orders.uml#orders.design.order-note");
        Assert.AreEqual(("refinement", "refinement-type@1.3.0"), (correspondence.Role, correspondence.Rule));

        // A type that the system gives already is the system's.
        File.WriteAllText(file, Xmi.Write(Refinements.With(null, ("orders", "Orders"), new RefinedType("OrderCoordinator", true, [], ["A"]))));
        CollectionAssert.AreEqual(new[] { "refinement-conflict" }, copy.Load().Diagnostics.Errors());
        // A type that points to an element of the file that is not a type is refused.
        File.WriteAllText(file, Xmi.Write(Refinements.With(null, ("orders", "Orders"), NoteType())));
        CollectionAssert.AreEqual(new[] { "refinement" }, copy.Load().Diagnostics.Errors());
    }

    [TestMethod]
    public void GenerationWritesTheTypesOfAPlanAndTheCodeAgrees()
    {
        var (copy, _) = Generated(copy => copy.Write(Refinement, Xmi.Write(Refinements.With(Refinements.With(null, ("orders", "Orders"), UrgencyType()), ("orders", "Orders"), NoteType()))));
        using var _1 = copy;
        StringAssert.Contains(Text(copy, Note), "public sealed record OrderNote(string Text, Urgency? Urgency);");
        StringAssert.Contains(Text(copy, Urgency), "enum Urgency");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, Shown(Inspect(copy)));
    }

    [TestMethod]
    public void ANewRecordOrEnumerationOfAPlanBecomesATypeOfItsRefinement()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        copy.Write(Urgency, "namespace Orders.CSharp;\n\npublic enum Urgency { Low, High }\n");
        copy.Write(Note, "namespace Orders.CSharp;\n\npublic sealed record OrderNote(string Text, Urgency? Urgency, IReadOnlyList<PaymentRejected> Rejections);\n");
        copy.Edit(Coordinator, text => text.ReplaceOnce("    public bool PaymentRetry", "    public bool Annotate(OrderNote note) => true;\n    public bool PaymentRetry"));

        var inspection = Inspect(copy);
        Assert.AreEqual(DesignStatus.Pending, inspection.Status, Shown(inspection));
        CollectionAssert.AreEquivalent(new[] { "OrderCoordinator.Annotate operation-to-refinement@1.3.0", "OrderNote type-to-refinement@1.3.0", "Urgency type-to-refinement@1.3.0" },
            inspection.Findings.Select(finding => $"{finding.Subject} {finding.Rule}").ToArray(), Shown(inspection));
        Assert.IsTrue(inspection.Findings.All(finding => finding.Kind == FindingKind.Proposal && finding.Owner == Refinement));
        var proposed = inspection.Findings.Single(finding => finding.Subject == "OrderNote");
        StringAssert.Contains(proposed.Message, "A type that the system does not have: a value OrderNote of text : String, urgency : orders.design.urgency [0..1], rejections : Contracts.uml#contracts.type.item-payment-rejected [*].");
        Assert.AreEqual($"{Note}(3,22)", proposed.Location);
        var result = Apply(copy, inspection);
        Assert.AreEqual(DesignStatus.Clean, result.Status, result.Message);

        // The refinement file has both types, pointing to each other inside the file, and the operation takes the value.
        var refinement = Xmi.Read("Orders.design.uml", Text(copy, Refinement));
        var note = refinement.Root.Owned("packagedElement").Single(element => element.Name == "OrderNote");
        CollectionAssert.AreEqual(new[] { "text PrimitiveTypes#String 1..1", "urgency #orders.design.urgency 0..1", "rejections Contracts.uml#contracts.type.item-payment-rejected 0..*" },
            note.Owned("ownedAttribute").Select(attribute => $"{attribute.Name} {Short(attribute.Targets("type").Single())} {Uml.BoundsOf(attribute).Lower}..{Uml.BoundsOf(attribute).Upper?.ToString() ?? "*"}").ToArray());
        Assert.AreEqual("#orders.design.order-note", Short(refinement.Root.Descendants().Single(element => element.Name == "note").Targets("type").Single()));
        var after = copy.Snapshot();
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, Shown(Inspect(copy)));
        Assert.AreEqual(DesignStatus.Clean, Generate(copy).Status);

        // A change of a type of the plan gives the type again, whole: what it had keeps its ID.
        copy.Write(Note, "namespace Orders.CSharp;\n\npublic sealed record OrderNote(string Text, Urgency? Urgency, IReadOnlyList<PaymentRejected> Rejections, string? Author);\n");
        var changed = Inspect(copy);
        var finding = changed.Findings.Single();
        Assert.AreEqual(("OrderNote", FindingKind.Proposal, "type-to-refinement@1.3.0", "Orders.uml#orders.design.order-note"), (finding.Subject, finding.Kind, finding.Rule, finding.Element), Shown(changed));
        StringAssert.StartsWith(finding.Message, "The code changed a type of the plan:");
        Assert.AreEqual(DesignStatus.Clean, Apply(copy, changed).Status);
        CollectionAssert.AreEqual(new[] { "orders.design.order-note.text", "orders.design.order-note.urgency", "orders.design.order-note.rejections", "orders.design.order-note.author" },
            Xmi.Read("Orders.design.uml", Text(copy, Refinement)).Root.Owned("packagedElement").Single(element => element.Name == "OrderNote").Owned("ownedAttribute").Select(attribute => attribute.Id).ToArray());
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status);
        Assert.AreNotEqual(after[Refinement], copy.Snapshot()[Refinement]);
    }

    [TestMethod]
    public void ANewTypeThatNoRuleTakesToTheRefinementIsNamed()
    {
        var (copy, _) = Generated();
        using var _1 = copy;
        // A shared package holds the values of the system. A class, or a record with behavior, is not a value of the plan.
        copy.Write("Contracts.CSharp/Contracts.CSharp/Receipt.cs", "namespace Contracts.CSharp;\n\npublic sealed record Receipt(string Number);\n");
        copy.Write("Orders.CSharp/Orders.CSharp/Ledger.cs", "namespace Orders.CSharp;\n\npublic sealed class Ledger { public int Count() => 0; }\n");
        copy.Write(Note, "namespace Orders.CSharp;\n\npublic sealed record OrderNote(string Text) { public int Length() => Text.Length; }\n");
        copy.Write(Urgency, "namespace Orders.CSharp;\n\npublic sealed record Urgency(System.DateTime Since);\n");

        var inspection = Inspect(copy);
        var shared = inspection.Findings.Single(finding => finding.Subject == "Receipt");
        Assert.AreEqual(("contracts", FindingKind.Unmapped), (shared.Unit, shared.Kind));
        StringAssert.Contains(shared.Message, "The system owns the definitions that plans share");
        var findings = inspection.Findings.Where(finding => finding.Subject is "Ledger" or "OrderNote" or "Urgency").OrderBy(finding => finding.Subject).ToArray();
        CollectionAssert.AreEqual(new[] { FindingKind.Unmapped, FindingKind.Unmapped, FindingKind.Unmapped }, findings.Select(finding => finding.Kind).ToArray(), string.Join("\n", findings.Select(finding => finding.ToString())));
        StringAssert.Contains(findings[0].Message, "A plan adds values and enumerations of its own");
        StringAssert.Contains(findings[1].Message, "it has public members besides its fields");
        StringAssert.Contains(findings[2].Message, "has no plain type in UML");
    }

    // ---- The reader of C# sources ----

    [TestMethod]
    public void TheReaderReadsPublicDeclarationsAndSaysWhatItDoesNotRead()
    {
        var others = new Dictionary<string, IReadOnlySet<string>> { ["Contracts"] = new HashSet<string> { "PaymentRejected" } };
        var product = CSharpSourceReader.Read("Orders", "Orders.CSharp",
        [
            new("Orders.CSharp/Types.cs", """
                using Contracts.CSharp;

                namespace Orders.CSharp;

                public enum Outcome { Retried, Released }
                public sealed record Line(string Sku, int Quantity, double? Price, IReadOnlyList<Outcome> History);
                public interface IPort { void Send(PaymentRejected message); Outcome Last(); }
                internal sealed class Hidden { public int Count; }
                public sealed partial class Desk(IPort port) : IPort
                {
                    private int seen;
                    public long Seen => seen;
                    public string? Note { get; private set; }
                    public void Send(Contracts.CSharp.PaymentRejected message) { seen++; }
                    public Outcome Last() => Outcome.Retried;
                    void IDisposable.Dispose() { }
                    public static Desk Open(IPort port) => new(port);
                    public event Action? Changed;
                    public decimal Total(ref int count, int scale = 2) => 0;
                }
                """.ReplaceLineEndings("\n")),
            new("Orders.CSharp/More.cs", """
                namespace Orders.CSharp
                {
                    public sealed partial class Desk { public bool Close() => true; }
                    public class Box<T> { }
                }
                namespace Elsewhere { public class Stray { } }
                """.ReplaceLineEndings("\n"))
        ], others, ".CSharp");

        Assert.IsEmpty(product.Errors);
        Assert.AreEqual("""
            product Orders uses ?, Contracts

            class Desk : IPort
              new(port: IPort)
              read Seen: int64
              read Note: text?
              Close(): bool
              Send(message: PaymentRejected)
              Last(): Outcome
              static Open(port: IPort): Desk
              Total(out count: int32, scale: int32 = default): decimal

            interface IPort
              Send(message: PaymentRejected)
              Last(): Outcome

            record Line
              field Sku: text
              field Quantity: int32
              field Price: float64?
              field History: list<Outcome>

            enum Outcome
              Retried
              Released

            """.ReplaceLineEndings("\n"), product.Model.Describe());
        // A type of no product keeps its text, and is of no component.
        var total = product.Model.Types.Single(type => type.Name == "Desk").Methods.Single(method => method.Name == "Total");
        Assert.AreEqual(new DeclaredRef(CSharpSourceReader.Unknown, "decimal", []), total.Returns);
        Assert.AreEqual("Orders.CSharp/Types.cs(6,22)", product.Locations["Line"]);
        Assert.AreEqual("Orders.CSharp/Types.cs(6,61)", product.Locations["Line.Price"]);
        Assert.AreEqual("Orders.CSharp/More.cs(3,52)", product.Locations["Desk.Close"]);
        CollectionAssert.AreEqual(new[]
        {
            "Orders.CSharp/More.cs(6,23) Stray: It is in the namespace Elsewhere, and the product declares its types in Orders.CSharp.",
            "Orders.CSharp/More.cs(4,18) Box: It has type parameters. No design of RaC has a generic type yet.",
            "Orders.CSharp/Types.cs(18,5) Desk.Changed: It is a public field or event. RaC reads constructors, properties and methods."
        }, product.Unread.Select(unread => $"{unread.Location} {unread.Subject}: {unread.Reason}").ToArray());

        // What the parser refuses is an error with its place, not a guess.
        var broken = CSharpSourceReader.Read("Orders", "Orders.CSharp", [new("Broken.cs", "namespace Orders.CSharp;\npublic enum Outcome { Retried,\n")], others, ".CSharp");
        Assert.IsTrue(broken.Errors.Count > 0);
        StringAssert.StartsWith(broken.Errors[0], "Broken.cs(");
    }

    // ---- Edits of the system text ----

    [TestMethod]
    public void AnEditChangesItsCharactersAndKeepsEveryOtherByte()
    {
        var model = SysmlReader.Read(Fixtures.SagaFiles());
        var attribute = model.Ids["request-payment-attempt"];
        var text = Fixtures.SagaText(Messages);

        // The edits are computed in the text with LF line ends, and applied to the bytes of the author.
        var edits = SysmlEdits.Retype(attribute, "String");
        Assert.AreEqual(text.ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("Integer", "String")), SysmlEdits.Apply(model.Files.Single(file => file.Path == Messages), edits));
        // Bytes that are not UTF-8 are not patched.
        Assert.IsNull(DesignInspector.Patch([0xFF, 0xFE, 0x41, 0x00], edits));
        var patched = DesignInspector.Patch([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text.Replace("\n", "\r\n"))], edits)!.Value;
        CollectionAssert.AreEqual((byte[])[.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text.ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("Integer", "String")).Replace("\n", "\r\n"))], patched.Bytes);
        Assert.IsFalse(patched.Normalized.Contains('\r'));

        // A rename changes the name where it is declared and wherever the system refers to it, and nothing else.
        var renamed = SysmlEdits.Rename(model, model.Ids["item-request-payment"], "PaymentRequest");
        Assert.IsTrue(renamed.Count > 1, "The port definition refers to the item.");
        Assert.IsTrue(renamed.All(edit => edit.Text == "PaymentRequest" && edit.Span.Length == "RequestPayment".Length));
        // A name that would not read back as one name is refused, as is an element of a library.
        Assert.ThrowsExactly<ArgumentException>(() => SysmlEdits.Rename(model, attribute, "try count"));
        Assert.ThrowsExactly<ArgumentException>(() => SysmlEdits.Rename(model, attribute, "attribute"));
    }
}
