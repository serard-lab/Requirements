using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Templates.CSharp;
using RaC.Templates.CSharp.CSharp15.Product;

namespace RaC.Modeling.Tests;

/// <summary>
/// rac design patch: a change of the system that the C# of its author did not follow, made in that C#. A rename is
/// Roslyn's own, so that each use in Orders follows a field of Contracts; a new type changes the declaration only.
/// </summary>
[TestClass]
public sealed class PatchTests
{
    private const string Messages = "models/system/SagaMessages.sysml";
    private const string RequestPayment = "Contracts.CSharp/Contracts.CSharp/RequestPayment.cs", Coordinator = "Orders.CSharp/Orders.CSharp/OrderCoordinator.cs";
    private const string Codec = "Contracts.CSharp/Contracts.CSharp/Wire.g.cs";
    private const string AttemptInSysml = "attribute attempt : Integer {\n            doc /* 1 for";

    // Code of the author that uses the field: a private member, which is no part of the design.
    private const string Use = "    private static int NextAttempt(Contracts.CSharp.RequestPayment request) => request.Attempt + 1;\n\n";

    private static CSharpCode Code() => new(product => product + CSharpTransformer.Suffix, CSharpTransformer.Suffix);

    private static Generation Generate(SagaCopy copy) =>
        DesignGenerator.Preview(copy.Load(), "Orders", "csharp", new CSharp15ProductProfile(), product => product + CSharpTransformer.Suffix);

    private static SagaCopy Generated()
    {
        var copy = new SagaCopy();
        copy.Accept();
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(Generate(copy).Token!, Generate(copy)).Status);
        copy.Edit(Coordinator, text => text.ReplaceOnce("    public bool PaymentRetry", Use + "    public bool PaymentRetry"));
        return copy;
    }

    private static Patching Patch(SagaCopy copy) => DesignPatcher.Preview(copy.Load(), "Orders", Code(), CSharpTransformer.Written);

    private static ApplyResult Apply(SagaCopy copy, Patching patching) => DesignPatcher.Apply(copy.Manifest, patching.Token!, Code(), CSharpTransformer.Written);

    private static string Shown(Patching patching) =>
        string.Join("\n", patching.Diagnostics.Select(diagnostic => diagnostic.ToString()).Concat(patching.Patched.Select(finding => $"patched {finding}"))
            .Concat(patching.Left.Select(finding => $"left {finding}")).Concat(patching.Files.Select(file => $"{file.Action} {file.Path}")).Append(patching.Message));

    private static string Text(SagaCopy copy, string path) => File.ReadAllText(Path.Combine(copy.Root, path)).Replace("\r\n", "\n");

    // A snapshot holds the bytes of each file as hex.
    private static string Before(Dictionary<string, string> snapshot, string path) => System.Text.Encoding.UTF8.GetString(Convert.FromHexString(snapshot[path])).Replace("\r\n", "\n");

    private static Inspection Inspect(SagaCopy copy) => DesignInspector.Preview(copy.Load(), "Orders", Code());

    [TestMethod]
    public void CodeThatFollowsItsDesignHasNothingToPatch()
    {
        using var copy = Generated();
        var patching = Patch(copy);
        Assert.AreEqual(DesignStatus.Clean, patching.Status, Shown(patching));
        Assert.IsNull(patching.Token);
        Assert.IsEmpty(patching.Files);
    }

    [TestMethod]
    public void AFieldThatTheSystemRenamedIsRenamedWithEveryUseOfIt()
    {
        using var copy = Generated();
        copy.Edit(Messages, text => text.ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt", "tryCount")));
        copy.Accept();
        var before = copy.Snapshot();

        var patching = Patch(copy);
        Assert.AreEqual(DesignStatus.Pending, patching.Status, Shown(patching));
        var finding = patching.Patched.Single();
        Assert.AreEqual((FindingKind.OutOfSync, "RequestPayment.Attempt"), (finding.Kind, finding.Subject));
        Assert.AreEqual(new CodeRename("RequestPayment", "Attempt", "TryCount"), finding.Fix);
        Assert.IsEmpty(patching.Left, Shown(patching));
        // The record, the field and its use in Orders: the codec is RaC's, and generate writes it again.
        CollectionAssert.AreEqual(new[] { "update Contracts.CSharp/.rac-design.json", $"update {RequestPayment}", $"update {Coordinator}" },
            patching.Files.Select(file => $"{file.Action} {file.Path}").Order(StringComparer.Ordinal).ToArray(), Shown(patching));
        StringAssert.Contains(string.Join("\n", patching.Diagnostics.Select(diagnostic => diagnostic.Message)), Codec);
        StringAssert.Matches(patching.Token, new Regex(@"\Apatch:orders@csharp:[0-9a-f]{32}\z"));
        SagaCopy.AssertSame(before, copy.Snapshot());

        Assert.AreEqual(DesignStatus.Clean, Apply(copy, patching).Status);
        Assert.AreEqual(Before(before, RequestPayment).Replace("int Attempt", "int TryCount"), Text(copy, RequestPayment));
        Assert.AreEqual(Before(before, Coordinator).Replace("request.Attempt + 1", "request.TryCount + 1"), Text(copy, Coordinator));
        Assert.AreEqual(Before(before, Codec), Text(copy, Codec));
        // The code agrees with the system now, and the record says so.
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, string.Join("\n", Inspect(copy).Findings));
        Assert.AreEqual(DesignStatus.Clean, Patch(copy).Status);
        // The token of the patch before is stale now.
        Assert.AreEqual(DesignStatus.Conflict, Apply(copy, patching).Status);
    }

    [TestMethod]
    public void ARenameAndANewTypeArePatchedOneAfterTheOther()
    {
        using var copy = Generated();
        copy.Edit(Messages, text => text.ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt : Integer", "tryCount : Real")));
        copy.Accept();
        var before = copy.Snapshot();

        var patching = Patch(copy);
        Assert.AreEqual(DesignStatus.Pending, patching.Status, Shown(patching));
        CollectionAssert.AreEquivalent(new CodeFix[] { new CodeRename("RequestPayment", "Attempt", "TryCount"), new CodeRetype("RequestPayment", "TryCount", new RaC.Scaffold.Model.BasicRef(RaC.Scaffold.Model.BasicType.Float64)) },
            patching.Patched.Select(finding => finding.Fix!).ToArray(), Shown(patching));
        Assert.IsEmpty(patching.Left, Shown(patching));

        Assert.AreEqual(DesignStatus.Clean, Apply(copy, patching).Status);
        Assert.AreEqual(Before(before, RequestPayment).Replace("int Attempt", "double TryCount"), Text(copy, RequestPayment));
        // A use keeps its text: it is its author's to adapt to the new type.
        StringAssert.Contains(Text(copy, Coordinator), "request.TryCount + 1");
        Assert.AreEqual(DesignStatus.Clean, Inspect(copy).Status, string.Join("\n", Inspect(copy).Findings));
    }

    [TestMethod]
    public void ATypeThatTheSystemRenamedMovesToTheFileOfItsName()
    {
        using var copy = Generated();
        foreach (var file in new[] { Messages, "models/system/Saga.sysml" })
            copy.Edit(file, text => Regex.Replace(text, @"\bRequestPayment\b", "PaymentRequest"));
        Directory.Move(Path.Combine(copy.Root, "models/payloads/RequestPayment"), Path.Combine(copy.Root, "models/payloads/PaymentRequest"));
        copy.Accept();
        var before = copy.Snapshot();

        var patching = Patch(copy);
        Assert.AreEqual(DesignStatus.Pending, patching.Status, Shown(patching));
        Assert.AreEqual(new CodeRename("RequestPayment", null, "PaymentRequest"), patching.Patched.Single().Fix, Shown(patching));
        CollectionAssert.IsSubsetOf(new[] { "create Contracts.CSharp/Contracts.CSharp/PaymentRequest.cs", $"remove {RequestPayment}", $"update {Coordinator}" },
            patching.Files.Select(file => $"{file.Action} {file.Path}").ToArray(), Shown(patching));

        Assert.AreEqual(DesignStatus.Clean, Apply(copy, patching).Status);
        Assert.IsFalse(File.Exists(Path.Combine(copy.Root, RequestPayment)));
        Assert.AreEqual(Before(before, RequestPayment).Replace("record RequestPayment(", "record PaymentRequest("), Text(copy, "Contracts.CSharp/Contracts.CSharp/PaymentRequest.cs"));
        StringAssert.Contains(Text(copy, Coordinator), "NextAttempt(Contracts.CSharp.PaymentRequest request)");
    }

    [TestMethod]
    public void NothingIsPatchedWhileTheSystemHasChangesThatNobodyAccepted()
    {
        using var copy = Generated();
        copy.Edit(Messages, text => text.ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt", "tryCount")));
        var before = copy.Snapshot();
        var patching = Patch(copy);
        Assert.AreEqual(DesignStatus.Invalid, patching.Status);
        StringAssert.Contains(patching.Message, "changes that nobody accepted");
        Assert.IsNull(patching.Token);
        SagaCopy.AssertSame(before, copy.Snapshot());
    }

    [TestMethod]
    public void AFailedReadOfThePatchedCodeGivesEveryFileItsBytesBack()
    {
        using var copy = Generated();
        copy.Edit(Messages, text => text.ReplaceOnce(AttemptInSysml, AttemptInSysml.Replace("attempt", "tryCount")));
        copy.Accept();
        var patching = Patch(copy);
        var before = copy.Snapshot();
        // Someone saves the file between the preview and the apply: the patch is not the one that was reviewed.
        copy.Edit(Coordinator, text => text.ReplaceOnce("request.Attempt + 1", "request.Attempt + 2"));
        var edited = copy.Snapshot();
        Assert.AreEqual(DesignStatus.Conflict, Apply(copy, patching).Status);
        SagaCopy.AssertSame(edited, copy.Snapshot());
        Assert.AreNotEqual(before[Coordinator], edited[Coordinator]);
    }
}
