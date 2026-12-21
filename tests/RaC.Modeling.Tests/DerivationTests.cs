using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Modeling.Transformations;

namespace RaC.Modeling.Tests;

/// <summary>M2: the Saga system gives three UML resources, and every fact of the acceptance example can be read in them.</summary>
[TestClass]
public sealed class DerivationTests
{
    private const string RequestPayment = "Contracts.uml#contracts.type.item-request-payment", PaymentRejected = "Contracts.uml#contracts.type.item-payment-rejected";

    private static string Target(UmlElement element, string property) => element.Targets(property).Single().ToString();

    /// <summary>The same rename as the plan asks for: the attempt of a payment request takes another name, and keeps its ID.</summary>
    public static DesignSet Renamed() => Fixtures.SagaDesigns(Fixtures.SagaMessages, text => text.ReplaceOnce("attribute attempt : Integer {\n            doc /* 1 for", "attribute attemptNumber : Integer {\n            doc /* 1 for"));

    [TestMethod]
    public void SagaGivesThreeResourcesInBuildOrder()
    {
        var designs = Fixtures.SagaDesigns();
        Assert.AreEqual("", string.Join("\n", designs.Diagnostics));
        CollectionAssert.AreEqual(new[] { "Contracts.uml", "Orders.uml", "Payments.uml" }, designs.Resources.Select(resource => resource.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "Package contracts Contracts", "Model orders Orders", "Model payments Payments" }, designs.Resources.Select(resource => resource.Root.ToString()).ToArray());
        Assert.AreEqual(0, UmlFacts.Problems(designs.Resources).Count);

        foreach (var plan in designs.Resources.Skip(1))
            Assert.AreEqual("Contracts.uml#contracts", Target(plan.Root.Owned("packageImport").Single(), "importedPackage"));
        // A design never needs the design of a peer to be read: only what it imports.
        Assert.IsFalse(UmlFacts.Lines(UmlFacts.Of(designs.Resources)).Any(line => line.StartsWith("Orders.uml#", StringComparison.Ordinal) && line.Contains("Payments.uml#", StringComparison.Ordinal)));
        Assert.IsFalse(UmlFacts.Lines(UmlFacts.Of(designs.Resources)).Any(line => line.StartsWith("Payments.uml#", StringComparison.Ordinal) && line.Contains("Orders.uml#", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ContractsOwnsBothMessagesOnceAndBothPlansPointToThem()
    {
        var designs = Fixtures.SagaDesigns();
        var contracts = designs.Resource("contracts")!;
        CollectionAssert.AreEqual(new[] { "DataType contracts.type.item-request-payment RequestPayment", "DataType contracts.type.item-payment-rejected PaymentRejected" },
            contracts.Root.Owned("packagedElement").Select(element => element.ToString()).ToArray());
        var request = contracts.Elements()["contracts.type.item-request-payment"];
        CollectionAssert.AreEqual(new[] { "contracts.property.request-payment-order-id orderId String", "contracts.property.request-payment-attempt attempt Integer" },
            request.Owned("ownedAttribute").Select(property => $"{property.Id} {property.Name} {property.Targets("type").Single().Id}").ToArray());
        Assert.AreEqual(Uml.PrimitiveTypes, request.Owned("ownedAttribute").First().Targets("type").Single().Resource);
        Assert.AreEqual("Asks the payment provider to charge an order.", request.Owned("ownedComment").Single()["body"]);

        // No plan holds a copy: each points to the two IDs of the shared package.
        var facts = UmlFacts.Of(designs.Resources);
        foreach (var plan in new[] { "Orders.uml", "Payments.uml" })
        {
            Assert.IsFalse(facts.Any(element => element.Key.StartsWith(plan, StringComparison.Ordinal) && element.Value["@metaclass"] == "DataType" && element.Value.GetValueOrDefault("name") is "RequestPayment" or "PaymentRejected"));
            foreach (var message in new[] { RequestPayment, PaymentRejected })
                Assert.IsTrue(facts.Any(element => element.Key.StartsWith(plan, StringComparison.Ordinal) && element.Value.GetValueOrDefault("type") == message), $"{plan} does not point to {message}.");
        }
        // What only Orders uses is its own.
        Assert.AreEqual("DataType", designs.Resource("orders")!.Elements()["orders.type.item-release-stock"].Metaclass);
        CollectionAssert.AreEqual(new[] { "retried", "released", "ignored" }, designs.Resource("orders")!.Elements()["orders.type.enum-rejection-outcome"].Owned("ownedLiteral").Select(literal => literal.Name).ToArray());
    }

    [TestMethod]
    public void EachEndOfAFlowKeepsItsDirection()
    {
        var designs = Fixtures.SagaDesigns();
        var (orders, payments) = (designs.Resource("orders")!.Elements(), designs.Resource("payments")!.Elements());

        // Orders sends the request and receives the rejection, through one port.
        var request = orders["orders.flow.flow-request-payment"];
        Assert.AreEqual(RequestPayment, Target(request, "conveyed"));
        Assert.AreEqual("orders.port.part-orders.order-coordinator-payment", Target(request, "informationSource"));
        Assert.AreEqual("orders.context.part-payments", Target(request, "informationTarget"));
        var rejected = orders["orders.flow.flow-payment-rejected"];
        Assert.AreEqual(PaymentRejected, Target(rejected, "conveyed"));
        Assert.AreEqual("orders.context.part-payments", Target(rejected, "informationSource"));
        Assert.AreEqual("orders.port.part-orders.order-coordinator-payment", Target(rejected, "informationTarget"));

        // The same two flows, seen from Payments: the ends are the other way round.
        Assert.AreEqual("payments.context.part-orders", Target(payments["payments.flow.flow-request-payment"], "informationSource"));
        Assert.AreEqual("payments.port.part-payments.payment-adapter-orders", Target(payments["payments.flow.flow-request-payment"], "informationTarget"));
        Assert.AreEqual("payments.port.part-payments.payment-adapter-orders", Target(payments["payments.flow.flow-payment-rejected"], "informationSource"));
        Assert.AreEqual("payments.context.part-orders", Target(payments["payments.flow.flow-payment-rejected"], "informationTarget"));

        // The port of Orders provides what it receives and requires what it sends.
        var port = orders["orders.port.part-orders.order-coordinator-payment"];
        Assert.AreEqual("payment", port.Name);
        Assert.IsNull(port["isConjugated"]);
        var provided = orders[Target(port, "type")];
        Assert.AreEqual("Interface orders.provided.part-orders.order-coordinator-payment PaymentPortInput", provided.ToString());
        Assert.AreEqual("rejected(in message: " + PaymentRejected + ")", Signature(provided.Owned("ownedOperation").Single()));
        var usage = orders["orders.requires.part-orders.order-coordinator-payment"];
        Assert.AreEqual(provided.Id, Target(usage, "client"));
        var required = orders[Target(usage, "supplier")];
        Assert.AreEqual("PaymentPortOutput", required.Name);
        Assert.AreEqual("request(in message: " + RequestPayment + ")", Signature(required.Owned("ownedOperation").Single()));

        // A port that only sends is conjugated: its type is what it requires.
        var stock = orders["orders.port.part-orders.order-coordinator-stock"];
        Assert.AreEqual("true", stock["isConjugated"]);
        Assert.AreEqual("StockPortOutput", orders[Target(stock, "type")].Name);
        Assert.AreEqual("release(in message: orders.type.item-release-stock)", Signature(orders[Target(stock, "type")].Owned("ownedOperation").Single()));
    }

    private static string Signature(UmlElement operation) =>
        $"{operation.Name}({string.Join(", ", operation.Owned("ownedParameter").Select(parameter => $"{parameter["direction"]} {parameter.Name}: {Target(parameter, "type")}"))})";

    [TestMethod]
    public void PaymentsOwnsItsAdapterItsReceivingInterfaceAndNoRetryPolicy()
    {
        var designs = Fixtures.SagaDesigns();
        var payments = designs.Resource("payments")!;
        var adapter = payments.Elements()["payments.component.part-payments"];
        Assert.AreEqual("PaymentAdapter", adapter.Name);
        var receiving = payments.Elements()[Target(adapter.Owned("ownedAttribute").Single(), "type")];
        Assert.AreEqual("Interface payments.provided.part-payments.payment-adapter-orders PaymentPortInput", receiving.ToString());
        // The allocated action is the designed handler of the message: it names the operation and its parameter.
        Assert.AreEqual("processPayment(in request: " + RequestPayment + ")", Signature(receiving.Owned("ownedOperation").Single()));
        Assert.AreEqual("Charges the order, and reports a rejection with the attempt that it is about.", receiving.Owned("ownedOperation").Single().Owned("ownedComment").Single()["body"]);
        var handler = designs.Correspondences.Single(correspondence => correspondence.Source == "action-process-payment");
        Assert.AreEqual("Payments.uml#payments.handler.part-payments.payment-adapter-orders.payment-port-request", handler.Target);
        Assert.AreEqual("message-to-handler@1.4.0", handler.Rule);
        Assert.AreEqual(Outcome.Convention, handler.Outcome);

        // The retry decision was allocated to orders: nothing of it is here.
        Assert.AreEqual(0, adapter.Owned("ownedOperation").Count());
        Assert.IsFalse(payments.Root.Descendants().Any(element => element.Name is "paymentRetry" or "handlePaymentRejection" or "RejectionOutcome"));
        Assert.IsNotNull(designs.Resource("orders")!.Elements()["orders.property.part-orders.order-coordinator-payment-retry"]);
    }

    [TestMethod]
    public void TheInventoryIsABoundaryWithoutADesign()
    {
        var designs = Fixtures.SagaDesigns();
        Assert.IsNull(designs.Resources.FirstOrDefault(resource => resource.Name.Contains("Inventory", StringComparison.Ordinal)));
        var orders = designs.Resource("orders")!.Elements();
        Assert.AreEqual("Actor orders.context.part-inventory Inventory", orders["orders.context.part-inventory"].ToString());
        Assert.AreEqual("Component orders.context.part-payments Payments", orders["orders.context.part-payments"].ToString());
        Assert.AreEqual("Context", orders["orders.context.part-inventory"].Owner!.Name);
        var release = orders["orders.flow.flow-release-stock"];
        Assert.AreEqual("orders.port.part-orders.order-coordinator-stock", Target(release, "informationSource"));
        Assert.AreEqual("orders.context.part-inventory", Target(release, "informationTarget"));
        Assert.AreEqual("orders.type.item-release-stock", Target(release, "conveyed"));

        var boundary = designs.Correspondences.Single(correspondence => correspondence.Source == "part-inventory" && correspondence.Role == "boundary");
        Assert.AreEqual(Outcome.SourceOnly, boundary.Outcome);
        Assert.AreEqual("external: no design is derived for it", boundary.Note);
        Assert.AreEqual("allocated to part-inventory, which is external", designs.Correspondences.Single(correspondence => correspondence.Source == "action-release-reserved-stock").Note);
    }

    [TestMethod]
    public void TheRequirementIsTracedThroughTheAllocatedActionToItsOperation()
    {
        var designs = Fixtures.SagaDesigns();
        var operation = designs.Resource("orders")!.Elements()["orders.operation.action-handle-payment-rejection"];
        Assert.AreEqual("orders.component.part-orders", operation.Owner!.Id);
        Assert.AreEqual("OrderCoordinator", operation.Owner.Name);
        Assert.AreEqual("handlePaymentRejection(in rejection: " + PaymentRejected + ", return outcome: orders.type.enum-rejection-outcome)", Signature(operation));

        // The binding to the operation of RaC is kept with the correspondence.
        var call = designs.Correspondences.Single(correspondence => correspondence.Source == "action-handle-payment-rejection");
        Assert.AreEqual("Orders.uml#orders.operation.action-handle-payment-rejection", call.Target);
        Assert.AreEqual("SAGA:OP-HANDLE", call.Binding);
        Assert.AreEqual("call-to-operation@1.4.0", call.Rule);
        CollectionAssert.AreEqual(new[] { "part-orders" }, call.Path.ToArray());
        Assert.AreEqual("models/system/Saga.sysml(90,16)", call.Location);

        // The requirement stays in the system, with its statement. The designs hold what realizes it.
        var requirement = designs.Requirements.Single(requirement => requirement.Id == "SAGA:REQ-006");
        Assert.AreEqual("SAGA:REQ-006", requirement.Id);
        Assert.AreEqual("REQ-006", requirement.ShortName);
        Assert.AreEqual("Where payment retry is enabled, the system shall retry once before treating rejection as final.", requirement.Text);
        Assert.AreEqual("Saga::OrderSystem", requirement.Subject);
        Assert.AreEqual(new Realization("action-handle-payment-rejection", "part-orders", "orders", "Orders.uml#orders.operation.action-handle-payment-rejection", "SAGA:OP-HANDLE"), requirement.Realizations.Single());
        Assert.AreEqual(0, requirement.Unrealized.Count);
        Assert.IsFalse(designs.Resources.SelectMany(resource => resource.Root.Descendants()).Any(element => element.Name == "retryRejectedPaymentOnce"));

        // The verification case is kept, without a verdict.
        Assert.HasCount(2, requirement.Verifications);
        var verification = requirement.Verifications[0];
        Assert.AreEqual("SAGA:AC-RETRY-001", verification.Id);
        Assert.AreEqual("retryOnlyOnce", verification.Name);
        using var report = JsonDocument.Parse(TraceReport.Json(designs));
        var traced = report.RootElement.GetProperty("requirements")[0];
        Assert.AreEqual("pending", traced.GetProperty("verifications")[0].GetProperty("verdict").GetString());
        Assert.AreEqual("SAGA:OP-HANDLE", traced.GetProperty("realizations")[0].GetProperty("operation").GetString());
        StringAssert.Contains(TraceReport.Markdown(designs),
            "- Satisfied by `action-handle-payment-rejection`, allocated to `part-orders` of plan orders, realized by `Orders.uml#orders.operation.action-handle-payment-rejection`, bound to `SAGA:OP-HANDLE`.");
        StringAssert.Contains(TraceReport.Markdown(designs), "- Verified by `SAGA:AC-RETRY-001`: **pending**.");

        // Its messages, in the order of the successions, and the interaction that draws them in the plan that realizes the requirement.
        CollectionAssert.AreEqual(new[] { "payments firstRejection orders", "orders retry payments", "payments sameRejectionAgain orders" },
            verification.Scenario.Select(message => $"{message.From} {message.Name} {message.To}").ToArray());
        CollectionAssert.AreEqual(new[] { "Orders.uml#orders.scenario.SAGA.AC-RETRY-001" }, verification.Interactions.ToArray());
        StringAssert.Contains(TraceReport.Markdown(designs), "  1. payments sends firstRejection (PaymentRejected) to orders.\n  2. orders sends retry (RequestPayment) to payments.\n");
        Assert.AreEqual("SagaMessages::RequestPayment", traced.GetProperty("verifications")[0].GetProperty("scenario")[1].GetProperty("payload").GetString());
    }

    [TestMethod]
    public void TheStateMachineOfThePartIsTheBehaviorOfItsComponent()
    {
        var designs = Fixtures.SagaDesigns();
        var orders = designs.Resource("orders")!.Elements();
        var machine = orders["orders.machine.part-orders.order-coordinator-retry"];
        Assert.AreEqual(("StateMachine", "ownedBehavior", "orders.component.part-orders"), (machine.Metaclass, machine.Role, machine.Owner!.Id));
        var retry = orders["orders.machine.part-orders.order-coordinator-retry.transition.payment-retry-retry-once"];
        Assert.AreEqual("orders.machine.part-orders.order-coordinator-retry.state.payment-retry-charging", retry.Targets("source").Single().Id);
        var trigger = retry.Owned("trigger").Single();
        Assert.AreEqual("rejection", trigger.Name);
        var call = orders[trigger.Targets("event").Single().Id];
        Assert.AreEqual(("CallEvent", "orders.handler.part-orders.order-coordinator-payment.payment-port-rejected"), (call.Metaclass, call.Targets("operation").Single().Id));
        Assert.AreEqual("not paymentRetry", orders["orders.machine.part-orders.order-coordinator-retry.transition.payment-retry-release-at-once.guard.expression"]["body"]);
        // The three transitions trigger on one operation: one event.
        Assert.AreEqual(1, orders.Values.Count(element => element.Metaclass == "CallEvent"));
        // Payments exhibits no state, and has the scenario of the requirement that it realizes.
        var payments = designs.Resource("payments")!.Elements();
        Assert.IsFalse(payments.Values.Any(element => element.Metaclass == "StateMachine"));
        CollectionAssert.AreEqual(new[] { "rejectionNamesItsAttempt" }, payments.Values.Where(element => element.Metaclass == "Interaction").Select(element => element.Name).ToArray());
        Assert.AreEqual("transition-to-transition@" + Rules.Version, designs.Correspondences.Single(correspondence => correspondence.Source == "payment-retry-retry-once").Rule);
    }

    [TestMethod]
    public void TheBehaviorIsDrawnAsStatesAndSequences()
    {
        var designs = Fixtures.SagaDesigns();
        var views = designs.Resources.SelectMany(resource => DesignViews.Behaviors(designs.Resources, resource)).ToDictionary(view => view.Name, view => view.Text);
        CollectionAssert.AreEqual(new[] { "Orders.PaymentRetry.states", "Orders.retryOnlyOnce.sequence", "Orders.releaseWithoutRetry.sequence", "Payments.rejectionNamesItsAttempt.sequence" }, views.Keys.ToArray());
        const string Machine = "orders_machine_part_orders_order_coordinator_retry_state_payment_retry_";
        StringAssert.StartsWith(views["Orders.PaymentRetry.states"], $"stateDiagram-v2\n    state \"charging\" as {Machine}charging\n");
        StringAssert.Contains(views["Orders.PaymentRetry.states"], $"    [*] --> {Machine}charging\n");
        StringAssert.Contains(views["Orders.PaymentRetry.states"], $"    {Machine}charging --> {Machine}retrying : retryOnce [paymentRetry and rejection.attempt == 1]\n");
        const string Lifeline = "orders_scenario_SAGA_AC_RETRY_001_lifeline_part_";
        Assert.AreEqual($"""
            sequenceDiagram
                participant {Lifeline}payments as payments
                participant {Lifeline}orders as orders
                {Lifeline}payments-){Lifeline}orders: firstRejection (PaymentRejected)
                {Lifeline}orders-){Lifeline}payments: retry (RequestPayment)
                {Lifeline}payments-){Lifeline}orders: sameRejectionAgain (PaymentRejected)

            """.ReplaceLineEndings("\n"), views["Orders.retryOnlyOnce.sequence"]);
    }

    [TestMethod]
    [DataRow("accept rejection : PaymentRejected\n            if paymentRetry and", "accept rejection : ReleaseStock\n            if paymentRetry and", "unreceived-trigger")]
    [DataRow("first retry then sameRejectionAgain;", "first retry then sameRejectionAgain;\n        first sameRejectionAgain then firstRejection;", "unordered-scenario")]
    [DataRow("entry; then charging;", "entry; then charging;\n        entry; then released;", "multiple-entries")]
    public void ABehaviorThatTheDesignsCannotHoldBlocks(string before, string after, string code)
    {
        var designs = SysmlToUml.Derive(Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce(before, after)));
        CollectionAssert.AreEqual(new[] { code }, designs.Diagnostics.Errors());
        Assert.IsTrue(designs.IsBlocked);
    }

    [TestMethod]
    public void EveryFactHasAnOutcome()
    {
        var designs = Fixtures.SagaDesigns();
        // Each UML element that stands for something of the system is the target of a correspondence, once.
        var targets = designs.Correspondences.Where(correspondence => correspondence.Target != null).Select(correspondence => correspondence.Target!).ToArray();
        string[] made = ["DataType", "Enumeration", "EnumerationLiteral", "Property", "Port", "Component", "Actor", "Operation", "InformationFlow", "StateMachine", "State", "Transition", "Interaction", "Message"];
        foreach (var resource in designs.Resources)
            foreach (var element in resource.Root.Descendants().Where(element => made.Contains(element.Metaclass)))
                Assert.IsTrue(targets.Contains($"{resource.Name}#{element.Id}"), $"{resource.Name}#{element.Id} has no source.");
        foreach (var target in targets) Assert.IsNotNull(designs.Resources.Single(resource => target.StartsWith(resource.Name + "#", StringComparison.Ordinal)).Elements().GetValueOrDefault(target[(target.IndexOf('#') + 1)..]), target);
        Assert.IsTrue(designs.Correspondences.All(correspondence => correspondence.Rule.EndsWith("@" + Rules.Version, StringComparison.Ordinal)));
        Assert.AreEqual(0, designs.Correspondences.Count(correspondence => correspondence.Outcome == Outcome.Blocked));
    }

    [TestMethod]
    public void WritingAndReadingAgainChangesNothing()
    {
        foreach (var designs in new[] { Fixtures.SagaDesigns(), Renamed() })
        {
            var written = designs.Resources.Select(Xmi.Write).ToArray();
            var read = designs.Resources.Select((resource, index) => Xmi.Read(resource.Name, written[index])).ToArray();
            Assert.AreEqual("", string.Join("\n", UmlFacts.Compare(UmlFacts.Of(designs.Resources), UmlFacts.Of(read))));
            Assert.AreEqual(0, UmlFacts.Problems(read).Count);
            // The same model gives the same bytes, whoever built it.
            CollectionAssert.AreEqual(written, read.Select(Xmi.Write).ToArray());
            Assert.IsTrue(written.All(text => !text.Contains('\r') && text.EndsWith("</xmi:XMI>\n", StringComparison.Ordinal)));
        }
        // And the same system gives the same model.
        CollectionAssert.AreEqual(Fixtures.SagaDesigns().Resources.Select(Xmi.Write).ToArray(), Fixtures.SagaDesigns().Resources.Select(Xmi.Write).ToArray());
        Assert.AreEqual(TraceReport.Json(Fixtures.SagaDesigns()), TraceReport.Json(Fixtures.SagaDesigns()));
    }

    [TestMethod]
    public void TheSharedPackageIsWrittenInTheDialectThatRaCPublishes()
    {
        Assert.AreEqual("""
            <?xml version="1.0" encoding="UTF-8"?>
            <xmi:XMI xmlns:xmi="http://www.omg.org/spec/XMI/20131001" xmlns:uml="http://www.omg.org/spec/UML/20161101">
              <uml:Package xmi:id="contracts" name="Contracts">
                <packagedElement xmi:type="uml:DataType" xmi:id="contracts.type.item-request-payment" name="RequestPayment">
                  <ownedComment xmi:type="uml:Comment" xmi:id="contracts.type.item-request-payment.doc">
                    <body>Asks the payment provider to charge an order.</body>
                    <annotatedElement xmi:idref="contracts.type.item-request-payment" />
                  </ownedComment>
                  <ownedAttribute xmi:type="uml:Property" xmi:id="contracts.property.request-payment-order-id" name="orderId">
                    <type href="http://www.omg.org/spec/UML/20161101/PrimitiveTypes.xmi#String" />
                  </ownedAttribute>
                  <ownedAttribute xmi:type="uml:Property" xmi:id="contracts.property.request-payment-attempt" name="attempt">
                    <ownedComment xmi:type="uml:Comment" xmi:id="contracts.property.request-payment-attempt.doc">
                      <body>1 for the first request of an order, 2 for its retry.</body>
                      <annotatedElement xmi:idref="contracts.property.request-payment-attempt" />
                    </ownedComment>
                    <type href="http://www.omg.org/spec/UML/20161101/PrimitiveTypes.xmi#Integer" />
                  </ownedAttribute>
                </packagedElement>
                <packagedElement xmi:type="uml:DataType" xmi:id="contracts.type.item-payment-rejected" name="PaymentRejected">
                  <ownedComment xmi:type="uml:Comment" xmi:id="contracts.type.item-payment-rejected.doc">
                    <body>Reports that the payment provider refused one attempt.</body>
                    <annotatedElement xmi:idref="contracts.type.item-payment-rejected" />
                  </ownedComment>
                  <ownedAttribute xmi:type="uml:Property" xmi:id="contracts.property.payment-rejected-order-id" name="orderId">
                    <type href="http://www.omg.org/spec/UML/20161101/PrimitiveTypes.xmi#String" />
                  </ownedAttribute>
                  <ownedAttribute xmi:type="uml:Property" xmi:id="contracts.property.payment-rejected-event-id" name="eventId">
                    <type href="http://www.omg.org/spec/UML/20161101/PrimitiveTypes.xmi#String" />
                  </ownedAttribute>
                  <ownedAttribute xmi:type="uml:Property" xmi:id="contracts.property.payment-rejected-attempt" name="attempt">
                    <ownedComment xmi:type="uml:Comment" xmi:id="contracts.property.payment-rejected-attempt.doc">
                      <body>The attempt that was refused.</body>
                      <annotatedElement xmi:idref="contracts.property.payment-rejected-attempt" />
                    </ownedComment>
                    <type href="http://www.omg.org/spec/UML/20161101/PrimitiveTypes.xmi#Integer" />
                  </ownedAttribute>
                </packagedElement>
              </uml:Package>
            </xmi:XMI>

            """.Replace("\r\n", "\n"), Xmi.Write(Fixtures.SagaDesigns().Resource("contracts")!));
    }

    [TestMethod]
    public void ARenameInSysmlIsOneRenameInUml()
    {
        var (before, after) = (UmlFacts.Of(Fixtures.SagaDesigns().Resources), UmlFacts.Of(Renamed().Resources));
        var change = ChangeImpact.Of(before, after).Single();
        Assert.AreEqual(new UmlChange(UmlChangeKind.Changed, "Contracts.uml#contracts.property.request-payment-attempt", "Property", "attemptNumber", "name", "attempt", "attemptNumber"), change.Change);
        // The ID did not move, so nothing was removed and added again: both consumers still point to the same type.
        Assert.AreEqual("contracts", change.Unit);
        CollectionAssert.AreEqual(new[] { "orders", "payments" }, change.Consumers.ToArray());

        // Without its ID, the same rename is another element: that is said before it happens.
        var unbound = Fixtures.SagaDesigns(Fixtures.SagaMessages, text => text.ReplaceOnce("            @Id { id = \"request-payment-attempt\"; }\n", ""));
        var warning = unbound.Diagnostics.Single();
        Assert.AreEqual("name-bound-identity", warning.Code);
        Assert.AreEqual(DiagnosticSeverity.Warning, warning.Severity);
        Assert.AreEqual("models/system/SagaMessages.sysml(11,19)", warning.Location);
        Assert.IsNotNull(unbound.Resource("contracts")!.Elements().GetValueOrDefault("contracts.property.SagaMessages.RequestPayment.attempt"));
    }

    [TestMethod]
    public void WhatUmlCannotSayBlocksTheDesign()
    {
        // A natural number has no primitive type of UML that keeps its lower bound.
        var designs = SysmlToUml.Derive(Fixtures.SagaAllocation(Fixtures.SagaMessages, text => text.ReplaceOnce("attribute attempt : Integer {\n            doc /* 1 for", "attribute attempt : Natural {\n            doc /* 1 for")));
        var type = designs.Diagnostics.Single();
        Assert.AreEqual("unsupported-type", type.Code);
        StringAssert.StartsWith(type.Message, "SagaMessages::RequestPayment::attempt is typed by ScalarValues::Natural,");
        CollectionAssert.AreEqual(new[] { "contracts" }, type.Plans.ToArray());
        Assert.IsTrue(designs.IsBlocked);
        Assert.AreEqual(Outcome.Blocked, designs.Correspondences.Single(correspondence => correspondence.Source == "request-payment-attempt").Outcome);

        // An operation returns one value.
        designs = SysmlToUml.Derive(Fixtures.SagaAllocation(Fixtures.SagaSystem, text => text.ReplaceOnce(
            "        out outcome : RejectionOutcome {", "        out retried : Boolean;\n        out outcome : RejectionOutcome {")));
        Assert.AreEqual("The action Saga::OrderSystem::handlePaymentRejection has 2 outputs, and an operation returns one value.", designs.Diagnostics.Single(diagnostic => diagnostic.Code == "multiple-outputs").Message);
        Assert.IsTrue(designs.IsBlocked);
    }

    [TestMethod]
    public void TheViewsShowTheElementsOfTheDesigns()
    {
        var designs = Fixtures.SagaDesigns();
        Assert.AreEqual("""
            flowchart LR
                subgraph orders["Orders"]
                    orders_component_part_orders["OrderCoordinator"]
                end
                subgraph payments["Payments"]
                    payments_component_part_payments["PaymentAdapter"]
                end
                outside_part_inventory(["Inventory"])
                payments_component_part_payments -->|"paymentRejected: PaymentRejected"| orders_component_part_orders
                orders_component_part_orders -->|"releaseStock: ReleaseStock"| outside_part_inventory
                orders_component_part_orders -->|"requestPayment: RequestPayment"| payments_component_part_payments

            """.Replace("\r\n", "\n"), DesignViews.Components(designs.Resources));

        Assert.AreEqual("""
            classDiagram
                class RequestPayment {
                    <<dataType>>
                    +String orderId
                    +Integer attempt
                }
                class PaymentRejected {
                    <<dataType>>
                    +String orderId
                    +String eventId
                    +Integer attempt
                }

            """.Replace("\r\n", "\n"), DesignViews.Classes(designs.Resources, designs.Resource("contracts")!));

        var orders = DesignViews.Classes(designs.Resources, designs.Resource("orders")!);
        StringAssert.Contains(orders, "        +handlePaymentRejection(PaymentRejected rejection) RejectionOutcome\n");
        StringAssert.Contains(orders, "    PaymentPortInput <|.. OrderCoordinator : payment\n    PaymentPortOutput <.. OrderCoordinator : payment\n    StockPortOutput <.. OrderCoordinator : stock\n");
    }
}
