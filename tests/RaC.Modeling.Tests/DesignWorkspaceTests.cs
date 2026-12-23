using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Modeling.Design;

namespace RaC.Modeling.Tests;

/// <summary>
/// The files of a system workspace: a preview writes nothing, only a reviewed proposal is applied, and the baseline
/// moves last.
/// </summary>
[TestClass]
public sealed class DesignWorkspaceTests
{
    private const string RenameFrom = "attribute attempt : Integer {\n            doc /* 1 for", RenameTo = "attribute attemptNumber : Integer {\n            doc /* 1 for";

    [TestMethod]
    public void TheWorkspaceIsReadFromItsManifest()
    {
        using var copy = new SagaCopy();
        var workspace = copy.Load();
        Assert.AreEqual("", string.Join("\n", workspace.Diagnostics));
        Assert.IsFalse(workspace.IsInvalid);
        Assert.AreEqual("models/plans.yaml", workspace.ManifestPath);
        CollectionAssert.AreEqual(new[] { "models/lib/Rac.sysml", "models/plans.yaml", "models/system/Saga.sysml", "models/system/SagaMessages.sysml" }, workspace.Sources.Keys.ToArray());
        CollectionAssert.AreEqual(new[] { "Contracts.uml", "Orders.uml", "Payments.uml" }, workspace.Designs!.Resources.Select(resource => resource.Name).ToArray());

        Assert.ThrowsExactly<FileNotFoundException>(() => DesignWorkspace.Load(Path.Combine(copy.Root, "models", "plan.yaml")));
    }

    [TestMethod]
    public void WhatIsWrongInAFileIsSaidWithItsPathInTheWorkspace()
    {
        // A library that is not the one that was pinned.
        using (var copy = new SagaCopy())
        {
            copy.Edit("models/lib/Rac.sysml", text => text + "// A local change.\n");
            var workspace = copy.Load();
            var pin = workspace.Diagnostics.Single();
            Assert.AreEqual("library-pin", pin.Code);
            StringAssert.StartsWith(pin.Message, "models/lib/Rac.sysml is not the library that the manifest pins: its digest is ");
            Assert.AreEqual("models/plans.yaml(6,5)", pin.Location);
            Assert.IsTrue(workspace.IsInvalid);
            Assert.AreEqual(DesignStatus.Invalid, workspace.Derive().Status);
            Assert.IsNull(workspace.Derive().Token);
            Assert.AreEqual(DesignStatus.Invalid, workspace.Apply(null).Status);
        }
        // A type that does not resolve: no allocation is attempted on a system that is not sound.
        using (var copy = new SagaCopy())
        {
            copy.Edit("models/system/Saga.sysml", text => text.ReplaceOnce("part payments : PaymentAdapter", "part payments : PaymentGateway"));
            var workspace = copy.Load();
            var unresolved = workspace.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            Assert.AreEqual("sysml-unresolved", unresolved.Code);
            Assert.AreEqual("models/system/Saga.sysml(77,25)", unresolved.Location);
            Assert.IsNull(workspace.Designs);
        }
        // A blocked allocation.
        using (var copy = new SagaCopy())
        {
            copy.Edit("models/plans.yaml", text => text.ReplaceOnce("external: [part-inventory]", "external: []"));
            var workspace = copy.Load();
            Assert.AreEqual("no-disposition", workspace.Diagnostics.Single().Code);
            Assert.AreEqual(DesignStatus.Invalid, workspace.Derive().Status);
        }
    }

    [TestMethod]
    public void APreviewWritesNothingAndOnlyAReviewedProposalIsApplied()
    {
        using var copy = new SagaCopy();
        var before = copy.Snapshot();
        var workspace = copy.Load();
        var derivation = workspace.Derive();

        // Without a baseline, every element is proposed as the first binding.
        Assert.AreEqual(DesignStatus.Pending, derivation.Status);
        Assert.IsTrue(derivation.IsInitial);
        Assert.IsTrue(derivation.Changes.All(change => change.Change.Kind == UmlChangeKind.Added));
        StringAssert.Matches(derivation.Token, new(@"\Aderive:all:[0-9a-f]{32}\z"));
        CollectionAssert.AreEqual(new[]
        {
            ".rac/models/Contracts.uml", ".rac/models/Orders.uml", ".rac/models/Payments.uml", ".rac/models/trace.json", ".rac/models/trace.md", ".rac/models/views/components.mmd",
            ".rac/models/views/Contracts.classes.mmd", ".rac/models/views/Orders.classes.mmd", ".rac/models/views/Payments.classes.mmd",
            ".rac/models/views/Orders.PaymentRetry.states.mmd", ".rac/models/views/Orders.retryOnlyOnce.sequence.mmd", ".rac/models/views/Orders.releaseWithoutRetry.sequence.mmd",
            ".rac/models/views/Payments.rejectionNamesItsAttempt.sequence.mmd"
        }, derivation.FileChanges.Select(file => file.Path).ToArray());
        Assert.IsTrue(derivation.FileChanges.All(file => file.Action == "create"));
        SagaCopy.AssertSame(before, copy.Snapshot());

        // No token, or the token of something else: nothing is written.
        Assert.AreEqual(DesignStatus.Pending, workspace.Apply(null).Status);
        var stale = workspace.Apply("derive:all:00000000000000000000000000000000");
        Assert.AreEqual(DesignStatus.Conflict, stale.Status);
        StringAssert.Contains(stale.Message, derivation.Token);
        SagaCopy.AssertSame(before, copy.Snapshot());

        // The reviewed proposal: the derived files, then the baseline.
        var applied = workspace.Apply(derivation.Token);
        Assert.AreEqual(DesignStatus.Clean, applied.Status);
        Assert.AreEqual("models/baseline.json", applied.Written[^1].Path);
        Assert.AreEqual(derivation.FileChanges.Count + 1, applied.Written.Count);
        var after = copy.Snapshot();
        Assert.AreEqual(before.Count + 14, after.Count);
        Assert.IsFalse(after.Keys.Any(path => path.Contains("journal", StringComparison.Ordinal)));
        Assert.AreEqual(Xmi.Write(workspace.Designs!.Resource("orders")!), File.ReadAllText(Path.Combine(copy.Root, ".rac", "models", "Orders.uml")));

        // The same inputs again: clean, and no file is written a second time.
        var again = copy.Load();
        var clean = again.Derive();
        Assert.AreEqual(DesignStatus.Clean, clean.Status);
        Assert.AreEqual(0, clean.Changes.Count);
        Assert.IsTrue(clean.FileChanges.All(file => file.Action == "unchanged"));
        var second = again.Apply(null);
        Assert.AreEqual(DesignStatus.Clean, second.Status);
        Assert.AreEqual(0, second.Written.Count);
        SagaCopy.AssertSame(after, copy.Snapshot());
    }

    [TestMethod]
    public void ARenameIsOnePendingChangeUntilItIsApplied()
    {
        using var copy = new SagaCopy();
        var accepted = copy.Accept();
        var old = copy.Load().Derive().Token;
        copy.Edit("models/system/SagaMessages.sysml", text => text.ReplaceOnce(RenameFrom, RenameTo));

        var workspace = copy.Load();
        var derivation = workspace.Derive();
        Assert.AreEqual(DesignStatus.Pending, derivation.Status);
        Assert.IsFalse(derivation.IsInitial);
        var change = derivation.Changes.Single();
        Assert.AreEqual("changed Property Contracts.uml#contracts.property.request-payment-attempt: name attempt -> attemptNumber", change.Change.ToString());
        CollectionAssert.AreEqual(new[] { "orders", "payments" }, change.Consumers.ToArray());
        // Only the shared package and its view change: no file of a consumer does, and the trace names IDs, not names.
        CollectionAssert.AreEqual(new[] { ".rac/models/Contracts.uml", ".rac/models/views/Contracts.classes.mmd" },
            derivation.FileChanges.Where(file => file.Action == "update").Select(file => file.Path).ToArray());

        // The token of the earlier state is refused, and nothing moves.
        Assert.AreEqual(DesignStatus.Conflict, workspace.Apply(old).Status);
        accepted["models/system/SagaMessages.sysml"] = copy.Snapshot()["models/system/SagaMessages.sysml"];
        SagaCopy.AssertSame(accepted, copy.Snapshot());

        Assert.AreEqual(DesignStatus.Clean, workspace.Apply(derivation.Token).Status);
        var baseline = Baseline.Read("baseline.json", File.ReadAllText(Path.Combine(copy.Root, "models", "baseline.json")));
        Assert.AreEqual("attemptNumber", baseline.Facts["Contracts.uml#contracts.property.request-payment-attempt"]["name"]);
        Assert.AreEqual("request-payment-attempt", baseline.Facts["Contracts.uml#contracts.property.request-payment-attempt"]["@source"]);
        Assert.AreEqual("SAGA:OP-HANDLE", baseline.Facts["Orders.uml#orders.operation.action-handle-payment-rejection"]["@binding"]);
        Assert.AreEqual("Orders.uml#orders.operation.action-handle-payment-rejection", baseline.Facts["(system)#SAGA:REQ-006"]["realizedBy"]);
        Assert.AreEqual(0, baseline.Tombstones.Count);
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);

        // The derived files are a cache: deleted, they are made again from what is committed, byte for byte.
        var applied = copy.Snapshot();
        Directory.Delete(Path.Combine(copy.Root, ".rac"), recursive: true);
        var rebuilt = copy.Load();
        Assert.AreEqual(DesignStatus.Clean, rebuilt.Derive().Status);
        Assert.AreEqual(13, rebuilt.Apply(null).Written.Count);
        SagaCopy.AssertSame(applied, copy.Snapshot());
    }

    [TestMethod]
    public void WhatIsRemovedLeavesATombstoneAndAChangeOfTheTraceIsAChange()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        copy.Edit("models/system/SagaMessages.sysml", text => text.ReplaceOnce("        attribute eventId : String { @Id { id = \"payment-rejected-event-id\"; } }\n", ""));
        // The binding to the operation of RaC is in no UML file, and a change of it is still a change of the design.
        copy.Edit("models/system/Saga.sysml", text => text.ReplaceOnce("SAGA:OP-HANDLE", "SAGA:OP-RETRY"));
        var workspace = copy.Load();
        var derivation = workspace.Derive();
        CollectionAssert.AreEqual(new[]
        {
            "removed Property Contracts.uml#contracts.property.payment-rejected-event-id eventId",
            "changed Operation Orders.uml#orders.operation.action-handle-payment-rejection: @binding SAGA:OP-HANDLE -> SAGA:OP-RETRY"
        }, derivation.Changes.Select(change => change.Change.ToString()).ToArray());
        Assert.AreEqual(DesignStatus.Clean, workspace.Apply(derivation.Token).Status);
        var baseline = Baseline.Read("baseline.json", File.ReadAllText(Path.Combine(copy.Root, "models", "baseline.json")));
        CollectionAssert.AreEqual(new[] { "Contracts.uml#contracts.property.payment-rejected-event-id" }, baseline.Tombstones.ToArray());
    }

    [TestMethod]
    public void AFailureAfterTheFirstWriteGivesEveryFileItsBytesBack()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        copy.Edit("models/system/SagaMessages.sysml", text => text.ReplaceOnce(RenameFrom, RenameTo));
        var before = copy.Snapshot();

        var workspace = copy.Load();
        var token = workspace.Derive().Token;
        var writes = 0;
        workspace.BeforeWrite = path =>
        {
            if (++writes == 2) throw new IOException($"The disk is full at {path}.");
        };
        var failed = workspace.Apply(token);
        Assert.AreEqual(DesignStatus.Conflict, failed.Status);
        StringAssert.Contains(failed.Message, "The disk is full at .rac/models/views/Contracts.classes.mmd.");
        Assert.AreEqual(2, writes);
        SagaCopy.AssertSame(before, copy.Snapshot());

        // The proposal is still the same, and it can be applied once the cause is gone.
        workspace.BeforeWrite = null;
        Assert.AreEqual(DesignStatus.Clean, workspace.Apply(token).Status);
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);
    }

    [TestMethod]
    public void AnApplyThatDidNotEndIsUndoneByTheNextOne()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        copy.Edit("models/system/SagaMessages.sysml", text => text.ReplaceOnce(RenameFrom, RenameTo));
        var before = copy.Snapshot();

        // The process dies while the baseline, the third file, is written: the journal stays.
        var workspace = copy.Load();
        var token = workspace.Derive().Token;
        var writes = 0;
        workspace.BeforeWrite = _ =>
        {
            if (++writes == 3) throw new OperationCanceledException("Killed.");
        };
        Assert.ThrowsExactly<OperationCanceledException>(() => workspace.Apply(token));
        Assert.IsTrue(Directory.Exists(Path.Combine(copy.Root, ".rac", "models-journal")));
        Assert.AreNotEqual(before[".rac/models/Contracts.uml"], copy.Snapshot()[".rac/models/Contracts.uml"]);

        var next = copy.Load();
        var applied = next.Apply(token);
        Assert.AreEqual(DesignStatus.Clean, applied.Status);
        StringAssert.Contains(applied.Message, "An earlier apply had not ended: 3 files were restored first.");
        Assert.IsFalse(Directory.Exists(Path.Combine(copy.Root, ".rac", "models-journal")));
        Assert.AreEqual(DesignStatus.Clean, copy.Load().Derive().Status);
    }

    [TestMethod]
    public void AnExportForAnotherToolLeavesTheWorkspaceAlone()
    {
        using var copy = new SagaCopy();
        var before = copy.Snapshot();
        using var elsewhere = new TestDirectory();
        var written = copy.Load().Export(Path.Combine(elsewhere.Root, "export"));
        Assert.AreEqual(14, written.Count);
        Assert.IsTrue(File.Exists(Path.Combine(elsewhere.Root, "export", "Orders.uml")));
        // The record of what the files hold, for an inspection of what another tool changed.
        Assert.AreEqual(".rac-uml.json", written[^1]);
        Assert.IsTrue(File.Exists(Path.Combine(elsewhere.Root, "export", "views", "components.mmd")));
        SagaCopy.AssertSame(before, copy.Snapshot());
    }
}
