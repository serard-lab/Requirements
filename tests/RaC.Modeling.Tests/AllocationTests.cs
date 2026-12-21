using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Modeling.Transformations;

namespace RaC.Modeling.Tests;

/// <summary>M1: the manifest groups the allocated usages into plans, and a missing or a competing owner blocks generation.</summary>
[TestClass]
public sealed class AllocationTests
{
    private const string Inventory = "external: [part-inventory]";

    private static ModelDiagnostic Single(SystemAllocation allocation, string code) =>
        allocation.Diagnostics.Count(diagnostic => diagnostic.Code == code) == 1 ? allocation.Diagnostics.Single(diagnostic => diagnostic.Code == code)
            : throw new AssertFailedException($"One {code} was expected:\n{string.Join("\n", allocation.Diagnostics)}");

    // ---- The manifest ----

    [TestMethod]
    public void TheManifestOfSagaNamesTwoPlansAndOneSharedPackage()
    {
        var manifest = Fixtures.SagaManifest();
        Assert.AreEqual("system/Saga.sysml", manifest.System);
        CollectionAssert.AreEqual(new[] { "orders", "payments" }, manifest.Plans.Select(plan => plan.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "csharp", "rust", "typescript" }, manifest.Plans[0].Targets.ToArray());
        CollectionAssert.AreEqual(new[] { "part-payments" }, manifest.Plans[1].Usages.Select(usage => usage.Id).ToArray());
        Assert.AreEqual(PlanManifest.RealizedByComponent, manifest.Plans[0].Realization);
        CollectionAssert.AreEqual(new[] { "item-request-payment", "item-payment-rejected" }, manifest.Packages.Single().Items.Select(item => item.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "part-inventory" }, manifest.External.Select(entry => entry.Id).ToArray());
        Assert.AreEqual("lib/Rac.sysml", manifest.Libraries.Single().Path);
        Assert.AreEqual("models/plans.yaml(15,5)", manifest.Plans[0].Location);
    }

    [TestMethod]
    public void WhatIsWrongInTheManifestIsSaidWhereItIs()
    {
        var (manifest, problems) = PlanManifest.Parse("models/plans.yaml", """
            schema: 2
            system: ../Saga.sysml
            plans:
              - id: Orders
                name: Orders
                usage: part-orders
                target: [csharp]
              - id: payments
                name: Payments
                usage: part-payments
                targets: [cobol]
            """);
        Assert.IsNull(manifest);
        CollectionAssert.AreEqual(new[]
        {
            "models/plans.yaml(1,9): This RaC reads schema 1 of the manifest, not 2.",
            "models/plans.yaml(2,9): 'system' must be a .sysml file under the folder of the manifest, with / between folders, such as system/Saga.sysml.",
            "models/plans.yaml(7,5): 'target' is not a key that RaC knows here.",
            "models/plans.yaml(4,9): 'Orders' cannot be the id of a plan or a package: use lower case words with - between them, such as orders.",
            "models/plans.yaml(11,15): 'cobol' is not a language that RaC writes."
        }, problems.Select(problem => $"{problem.Location}: {problem.Message}").ToArray());
        Assert.IsTrue(problems.All(problem => problem.Code == "manifest" && problem.Severity == DiagnosticSeverity.Error));

        (manifest, problems) = PlanManifest.Parse("models/plans.yaml", "schema: [1\n");
        Assert.IsNull(manifest);
        StringAssert.StartsWith(problems.Single().Message, "The manifest is not YAML:");
    }

    [TestMethod]
    public void TwoUnitsCannotShareAnIdOrAFile()
    {
        var (_, problems) = PlanManifest.Parse("models/plans.yaml", Fixtures.SagaText(Fixtures.SagaPlans).ReplaceOnce("id: payments\n    name: Payments", "id: orders\n    name: Contracts"));
        CollectionAssert.AreEqual(new[]
        {
            "The ID 'orders' names 2 plans or packages.",
            "The name 'Contracts' names 2 plans or packages, which would be one file."
        }, problems.Select(problem => problem.Message).ToArray());
    }

    // ---- The split ----

    [TestMethod]
    public void SagaIsTwoPlansOneSharedPackageAndOneExternalBoundary()
    {
        var allocation = Fixtures.SagaAllocation();
        Assert.AreEqual("", string.Join("\n", allocation.Diagnostics));
        Assert.IsFalse(allocation.IsBlocked);

        CollectionAssert.AreEqual(new[] { "orders", "payments" }, allocation.Plans.Select(plan => plan.Plan.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "contracts" }, allocation.Packages.Select(package => package.Package.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "part-orders=Software", "part-payments=Software", "part-inventory=External" }, allocation.Dispositions.Select(pair => $"{pair.Key.Id}={pair.Value}").ToArray());
        CollectionAssert.AreEqual(new[] { "contracts", "orders", "payments" }, allocation.BuildOrder.ToArray());

        // The allocations of the system decide who does what: the manifest only groups their targets.
        var (orders, payments) = (allocation.Plans[0], allocation.Plans[1]);
        var handle = orders.Obligations.Single();
        Assert.AreEqual("action-handle-payment-rejection", handle.Action.Id);
        Assert.AreEqual("SAGA:OP-HANDLE", handle.Operation);
        Assert.IsNull(handle.Flow);
        var process = payments.Obligations.Single();
        Assert.AreEqual("action-process-payment", process.Action.Id);
        Assert.AreEqual("flow-request-payment", process.Flow!.Id);
        Assert.IsNull(process.Operation);

        // What two plans exchange has one owner, and what only one plan uses is its own.
        Assert.AreEqual("contracts", allocation.Owners[allocation.Model.Ids["item-request-payment"]]);
        Assert.AreEqual("contracts", allocation.Owners[allocation.Model.Ids["item-payment-rejected"]]);
        CollectionAssert.AreEqual(new[] { "enum-rejection-outcome", "item-release-stock" }, orders.Types.Select(type => type.Id).ToArray());
        Assert.AreEqual(0, payments.Types.Count);

        // Nothing is left out without a reason.
        var excluded = allocation.Exclusions.Single();
        Assert.AreEqual("action-release-reserved-stock", excluded.Element);
        Assert.AreEqual("allocated to part-inventory, which is external", excluded.Reason);
        CollectionAssert.AreEqual(new[] { "flow-request-payment", "flow-payment-rejected", "flow-release-stock" }, allocation.Flows.Select(flow => flow.Flow.Id).ToArray());
    }

    [TestMethod]
    public void TwoUsagesOfOneDefinitionStayDistinct()
    {
        // A second coordinator of the same definition, left for later: only the first one is the software of Orders.
        var allocation = Fixtures.SagaAllocation(Fixtures.SagaSystem,
            text => text.ReplaceOnce("        part payments :", "        part standby : OrderCoordinator { @Id { id = \"part-standby\"; } }\n        part payments :"),
            text => text.ReplaceOnce(Inventory, Inventory + "\ndeferred: [part-standby]"));
        Assert.AreEqual("", string.Join("\n", allocation.Diagnostics));
        var (orders, standby) = (allocation.Model.Ids["part-orders"], allocation.Model.Ids["part-standby"]);
        Assert.AreSame(orders.Type, standby.Type);
        Assert.AreEqual(Disposition.Software, allocation.Dispositions[orders]);
        Assert.AreEqual(Disposition.Deferred, allocation.Dispositions[standby]);
        Assert.AreSame(allocation.Plans[0], allocation.PlanOf(orders));
        Assert.IsNull(allocation.PlanOf(standby));
        Assert.AreSame(orders, allocation.Plans[0].Usages.Single());

        // Both in one plan: each is a component of its own, with its own ports.
        var designs = Fixtures.SagaDesigns(Fixtures.SagaSystem,
            text => text.ReplaceOnce("        part payments :", "        part standby : OrderCoordinator { @Id { id = \"part-standby\"; } }\n        part payments :")
                .ReplaceOnce("        action handlePaymentRejection :", "        flow standbyRejected of PaymentRejected from payments.orders.rejected to standby.payment.rejected { @Id { id = \"flow-standby-rejected\"; } }\n        action handlePaymentRejection :"),
            text => text.ReplaceOnce("usage: part-orders", "usages: [part-orders, part-standby]"));
        var model = designs.Resource("orders")!.Elements();
        Assert.AreEqual("Orders", model["orders.component.part-orders"].Name);
        Assert.AreEqual("Standby", model["orders.component.part-standby"].Name);
        Assert.AreEqual("orders.provided.part-orders.order-coordinator-payment", model["orders.port.part-orders.order-coordinator-payment"].Targets("type").Single().Id);
        Assert.AreEqual("orders.provided.part-standby.order-coordinator-payment", model["orders.port.part-standby.order-coordinator-payment"].Targets("type").Single().Id);
        Assert.AreEqual("StandbyPaymentInput", model["orders.provided.part-standby.order-coordinator-payment"].Name);
        // What the second one sends goes nowhere yet, which is said and blocks nothing.
        CollectionAssert.AreEqual(new[] { "unconsumed-output", "unconsumed-output" }, designs.Diagnostics.Select(diagnostic => diagnostic.Code).ToArray());
    }

    // ---- What blocks ----

    [TestMethod]
    public void ASharedDefinitionWithoutAnOwnerBlocksGeneration()
    {
        var allocation = Fixtures.SagaAllocation(manifest: text => text.ReplaceOnce("items: [item-request-payment, item-payment-rejected]", "items: [item-request-payment]"));
        var missing = Single(allocation, "missing-owner");
        Assert.AreEqual("SagaMessages::PaymentRejected is used by orders and payments, and no shared package owns it.", missing.Message);
        Assert.AreEqual("models/system/SagaMessages.sysml(17,14)", missing.Location);
        CollectionAssert.AreEqual(new[] { "orders", "payments" }, missing.Plans.ToArray());
        StringAssert.Contains(missing.Resolution, "'item-payment-rejected'");
        Assert.IsTrue(allocation.IsBlocked);

        var designs = SysmlToUml.Derive(allocation);
        Assert.IsTrue(designs.IsBlocked);
        Assert.AreEqual(0, designs.Resources.Count);
    }

    [TestMethod]
    public void CompetingOwnersBlockGeneration()
    {
        // Two packages for one message.
        var allocation = Fixtures.SagaAllocation(manifest: text => text.ReplaceOnce("plans:\n", "  - id: billing\n    name: Billing\n    items: [item-request-payment]\nplans:\n"));
        var competing = Single(allocation, "competing-owners");
        Assert.AreEqual("SagaMessages::RequestPayment is an item of both contracts and billing. A shared definition has one owner.", competing.Message);
        Assert.AreEqual("models/plans.yaml(16,13)", competing.Location);
        Assert.IsTrue(allocation.IsBlocked);

        // Two plans for one usage.
        allocation = Fixtures.SagaAllocation(manifest: text => text.ReplaceOnce("usage: part-payments", "usage: part-orders"));
        Assert.AreEqual("Saga::OrderSystem::orders is the software of plan orders and the software of plan payments. A usage is one or the other.", allocation.Diagnostics.First(diagnostic => diagnostic.Code == "competing-owners").Message);

        // A usage that is software and outside.
        allocation = Fixtures.SagaAllocation(manifest: text => text.ReplaceOnce(Inventory, "external: [part-inventory, part-orders]"));
        Assert.AreEqual("Saga::OrderSystem::orders is the software of plan orders and external. A usage is one or the other.", Single(allocation, "competing-owners").Message);

        // Two parts for one responsibility.
        allocation = Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce("allocate processPayment to payments;", "allocate processPayment to payments;\n        allocate handlePaymentRejection to payments;"));
        competing = Single(allocation, "competing-owners");
        StringAssert.StartsWith(competing.Message, "The action Saga::OrderSystem::handlePaymentRejection is allocated to orders and payments.");
        CollectionAssert.AreEqual(new[] { "orders", "payments" }, competing.Plans.ToArray());
    }

    [TestMethod]
    public void APartOrAResponsibilityWithoutADispositionBlocks()
    {
        var allocation = Fixtures.SagaAllocation(manifest: text => text.ReplaceOnce(Inventory, "external: []"));
        var part = Single(allocation, "no-disposition");
        Assert.AreEqual("Saga::OrderSystem::inventory is a part of the system, and the manifest says nothing of it.", part.Message);
        Assert.AreEqual("models/system/Saga.sysml(78,14)", part.Location);
        StringAssert.Contains(part.Resolution, "'part-inventory'");

        allocation = Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce("        allocate handlePaymentRejection to orders;\n", ""));
        var action = Single(allocation, "unallocated");
        Assert.AreEqual("The action Saga::OrderSystem::handlePaymentRejection is allocated to no part, so nothing is responsible for it.", action.Message);
        Assert.AreEqual("models/system/Saga.sysml(90,16)", action.Location);

        allocation = Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce("            @Call { operation = \"SAGA:OP-HANDLE\"; }\n", ""));
        StringAssert.StartsWith(Single(allocation, "no-binding").Message, "The action Saga::OrderSystem::handlePaymentRejection is allocated to software, and the model does not say how");
    }

    [TestMethod]
    public void TheManifestNamesPersistentIdsNeverNames()
    {
        var allocation = Fixtures.SagaAllocation(manifest: text => text.ReplaceOnce("usage: part-orders", "usage: orders"));
        var unknown = Single(allocation, "manifest-unknown-id");
        Assert.AreEqual("'orders', the usage of plan orders, is not the persistent ID of an element of the system.", unknown.Message);
        Assert.AreEqual("Saga::OrderSystem::orders has this name: give it a Rac::Id, and name that ID here.", unknown.Resolution);
        Assert.AreEqual("models/plans.yaml(17,12)", unknown.Location);

        allocation = Fixtures.SagaAllocation(manifest: text => text.ReplaceOnce("usage: part-orders", "usage: def-order-coordinator"));
        StringAssert.Contains(Single(allocation, "manifest-wrong-kind").Message, "is Saga::OrderCoordinator, a part def. A part of the system is expected.");
    }

    [TestMethod]
    public void AFlowIsCheckedAtBothEnds()
    {
        // The ends the wrong way round.
        var allocation = Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce("from orders.payment.request to payments.orders.request", "from payments.orders.request to orders.payment.request"));
        var directions = allocation.Diagnostics.Where(diagnostic => diagnostic.Code == "flow-direction").ToArray();
        Assert.AreEqual(2, directions.Length);
        Assert.AreEqual("The flow requestPayment starts from payments.orders.request, which payments receives: it is 'in' there.", directions[0].Message);
        Assert.AreEqual("flow-ends@1.2.0", directions[0].Rule);
        CollectionAssert.AreEqual(new[] { "payments", "orders" }, directions[0].Plans.ToArray());

        // Another message than the one that the port takes.
        allocation = Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce("flow requestPayment of RequestPayment", "flow requestPayment of ReleaseStock"));
        Assert.AreEqual("The flow requestPayment carries SagaMessages::ReleaseStock, but orders.payment.request sends SagaMessages::RequestPayment.", allocation.Diagnostics.First(diagnostic => diagnostic.Code == "flow-type").Message);

        // A message that software waits for, and that nothing sends.
        allocation = Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce(
            "        flow paymentRejected of PaymentRejected from payments.orders.rejected to orders.payment.rejected {\n            @Id { id = \"flow-payment-rejected\"; }\n        }\n", ""));
        var provider = Single(allocation, "missing-provider");
        Assert.AreEqual("Nothing sends PaymentRejected to orders.payment.rejected: plan orders waits for a message that no part provides.", provider.Message);
        CollectionAssert.AreEqual(new[] { "orders" }, provider.Plans.ToArray());
        Assert.AreEqual("unconsumed-output", allocation.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning).Code);
    }

    [TestMethod]
    public void WhatIsSentMustFitInWhatIsReceived()
    {
        var model = Fixtures.Read("""
                item def Reading { @Id { id = "item-reading"; } }
                port def Readings { out item reading : Reading [0..*]; }
                port def Display { in item reading : Reading; }
                part def Sensor { port readings : Readings; }
                part def Screen { port display : Display; }
                part def Station {
                    part sensor : Sensor { @Id { id = "part-sensor"; } }
                    part screen : Screen { @Id { id = "part-screen"; } }
                    flow show of Reading from sensor.readings.reading to screen.display.reading;
                }
            """);
        Assert.AreEqual("", string.Join("\n", model.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        var (manifest, problems) = PlanManifest.Parse("plans.yaml", "schema: 1\nsystem: Test.sysml\nexternal: [part-screen]\nplans:\n  - { id: sensor, name: Sensor, usage: part-sensor }\n");
        Assert.AreEqual("", string.Join("\n", problems));
        var allocation = Allocator.Allocate(model, manifest!);
        Assert.AreEqual("The flow show sends [0..*] of Reading, and screen.display.reading receives [1].", Single(allocation, "flow-multiplicity").Message);
        CollectionAssert.AreEqual(new[] { "sensor" }, Single(allocation, "flow-multiplicity").Plans.ToArray());
    }

    [TestMethod]
    public void AHandlerBelongsToThePartThatReceivesTheMessage()
    {
        var allocation = Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce("@Message { flowId = \"flow-request-payment\"; }", "@Message { flowId = \"flow-payment-rejected\"; }"));
        Assert.AreEqual("The action Saga::OrderSystem::processPayment is allocated to payments, but the flow paymentRejected that it handles ends at orders.", Single(allocation, "binding-mismatch").Message);

        allocation = Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce("@Message { flowId = \"flow-request-payment\"; }", "@Message { flowId = \"part-orders\"; }"));
        Assert.AreEqual("The action Saga::OrderSystem::processPayment handles the flow 'part-orders', which is Saga::OrderSystem::orders, a part.", Single(allocation, "binding-mismatch").Message);
    }

    [TestMethod]
    public void SharedPackagesThatImportEachOtherBlockWithThePath()
    {
        var model = Fixtures.Read("""
                item def Order { @Id { id = "item-order"; } attribute invoice : Invoice [0..1]; }
                item def Invoice { @Id { id = "item-invoice"; } attribute order : Order [0..1]; }
                port def Billing { out item order : Order; }
                part def Shop { port billing : Billing; }
                part def Ledger { port shop : ~Billing; }
                part def Company {
                    part shop : Shop { @Id { id = "part-shop"; } }
                    part ledger : Ledger { @Id { id = "part-ledger"; } }
                    flow of Order from shop.billing.order to ledger.shop.order;
                }
            """);
        Assert.AreEqual("", string.Join("\n", model.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        var (manifest, problems) = PlanManifest.Parse("plans.yaml", """
            schema: 1
            system: Test.sysml
            external: [part-ledger]
            packages:
              - { id: orders, name: Orders, items: [item-order] }
              - { id: invoices, name: Invoices, items: [item-invoice] }
            plans:
              - { id: shop, name: Shop, usage: part-shop, imports: [orders] }
            """);
        Assert.AreEqual("", string.Join("\n", problems));
        var allocation = Allocator.Allocate(model, manifest!);
        var cycle = Single(allocation, "build-cycle");
        Assert.AreEqual("The shared packages import each other in a circle: invoices -> orders -> invoices. No order builds them.", cycle.Message);
        CollectionAssert.AreEqual(new[] { "invoices", "orders" }, cycle.Plans.ToArray());
        // The shop needs the invoices too, through the order that it sends.
        Assert.AreEqual("Plan shop uses Invoice of the shared package invoices, which it does not import.", Single(allocation, "missing-import").Message);
    }
}
