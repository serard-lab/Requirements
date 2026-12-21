using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Modeling.Transformations;
using uml4net.Actions;
using uml4net.Activities;
using uml4net.CommonBehavior;
using uml4net.StateMachines;
using uml4net.xmi;

namespace RaC.Modeling.Tests;

/// <summary>
/// N12: what a state performs, and the activity of an action definition whose actions successions order. Nothing of
/// them reaches the code: what the code gets of an activity is decided once a test says what it must do.
/// </summary>
[TestClass]
public sealed class ActivityTests
{
    private const string Machine = "orders.machine.part-orders.order-coordinator-retry";
    private const string Retrying = $"{Machine}.state.payment-retry-retrying";
    private const string Activity = "orders.activity.ask-again";

    // The retry of the Saga, where retrying asks for the payment again in two ordered steps, and notes when it leaves.
    internal static string Performing(string text) => text
        .ReplaceOnce("        state retrying { @Id { id = \"payment-retry-retrying\"; } }\n", """
                    state retrying {
                        @Id { id = "payment-retry-retrying"; }
                        entry action askAgain : AskAgain { @Id { id = "payment-retry-ask-again"; } }
                        exit action note { @Id { id = "payment-retry-note"; } }
                    }

            """)
        .ReplaceOnce("    state def PaymentRetry {\n", """
                action def AskAgain {
                    doc /* Asks the payment adapter once more, for the next attempt. */
                    @Id { id = "ask-again"; }
                    action countAttempt { @Id { id = "ask-again-count-attempt"; } }
                    action requestPayment { @Id { id = "ask-again-request-payment"; } }
                    first countAttempt then requestPayment;
                }

                state def PaymentRetry {

            """);

    private static DesignSet Designs(Func<string, string>? more = null) => Fixtures.SagaDesigns(Fixtures.SagaSystem, text => (more ?? (each => each))(Performing(text)));

    [TestMethod]
    public void TheReaderReadsWhatAStatePerformsAndTheOrderOfTheActionsOfADefinition()
    {
        var model = SysmlReader.Read(Fixtures.SagaFiles(Fixtures.SagaSystem, Performing));
        Assert.AreEqual(0, model.Diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error), string.Join("\n", model.Diagnostics));
        var ask = model.Ids["payment-retry-ask-again"];
        Assert.AreEqual(("entry", "action", "AskAgain"), (ask.Behavior, ask.Keyword, ask.Type?.Name));
        Assert.AreEqual("exit", model.Ids["payment-retry-note"].Behavior);
        var facts = SysmlFacts.Of(model);
        CollectionAssert.IsSubsetOf(new[]
        {
            "behavior Saga::PaymentRetry::retrying::askAgain entry",
            "behavior Saga::PaymentRetry::retrying::note exit",
            "succession Saga::AskAgain Saga::AskAgain::countAttempt Saga::AskAgain::requestPayment"
        }, facts.ToArray(), string.Join("\n", facts));
    }

    [TestMethod]
    public void WhatTheReaderRefusesIsSaidWhereItIsWritten()
    {
        // An action of a state outside a state, two entry actions of one state, a succession to an action of another element.
        var model = Fixtures.Read("""
                action def Step { action a; action b; }
                action def Outside { entry action early; }
                state def Machine {
                    entry; then waiting;
                    state waiting { entry action one; entry action two; }
                }
                action def Crossing { action c; first c then Step::a; }
            """);
        var errors = model.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Message).ToArray();
        Assert.AreEqual(3, errors.Length, string.Join("\n", errors));
        StringAssert.Contains(errors[0], "'entry action' is read in a state, not in an action def");
        Assert.IsTrue(errors.Any(error => error.Contains("2 entry actions: a state performs one", StringComparison.Ordinal)), string.Join("\n", errors));
        Assert.IsTrue(errors.Any(error => error.Contains("'a' is an action of another element", StringComparison.Ordinal)), string.Join("\n", errors));
    }

    [TestMethod]
    public void AStatePerformsActivitiesAndTheDefinitionIsAnActivityOfThePlan()
    {
        var designs = Designs();
        var orders = designs.Resources.Single(resource => resource.Name == "Orders.uml");
        var elements = orders.Elements();
        var retrying = elements[Retrying];

        // The entry of retrying calls the activity of AskAgain; its exit is an activity of its own, which calls nothing.
        var entry = retrying.Owned("entry").Single();
        Assert.AreEqual(("Activity", $"{Retrying}.entry", "askAgain"), (entry.Metaclass, entry.Id, entry.Name));
        var call = entry.Owned("node").Single();
        Assert.AreEqual(("CallBehaviorAction", Activity), (call.Metaclass, call.Targets("behavior").Single().Id));
        var exit = retrying.Owned("exit").Single();
        Assert.AreEqual(("Activity", "note", 0), (exit.Metaclass, exit.Name, exit.Owned("node").Count()));
        Assert.IsFalse(retrying.Owned("doActivity").Any());

        // The activity: from its initial node to the first action, through the succession, to its final node.
        var activity = elements[Activity];
        Assert.AreEqual(("Activity", "AskAgain", orders.Root.Id), (activity.Metaclass, activity.Name, activity.Owner!.Id));
        CollectionAssert.AreEqual(new[] { "InitialNode initial", "OpaqueAction action.ask-again-count-attempt countAttempt", "OpaqueAction action.ask-again-request-payment requestPayment", "ActivityFinalNode final" },
            activity.Owned("node").Select(node => $"{node.Metaclass} {node.Id[(Activity.Length + 1)..]}{(node.Name == null ? "" : " " + node.Name)}".TrimEnd()).ToArray());
        CollectionAssert.AreEqual(new[] { "initial -> action.ask-again-count-attempt", "action.ask-again-count-attempt -> action.ask-again-request-payment", "action.ask-again-request-payment -> final" },
            activity.Owned("edge").Select(flow => $"{flow.Targets("source").Single().Id[(Activity.Length + 1)..]} -> {flow.Targets("target").Single().Id[(Activity.Length + 1)..]}").ToArray());
        Assert.IsTrue(activity.Owned("edge").All(flow => flow.Metaclass == "ControlFlow"));

        // Each element of the system names what it became, by its rule.
        var correspondences = designs.Correspondences.Where(correspondence => correspondence.Target?.StartsWith("Orders.uml#", StringComparison.Ordinal) == true).ToArray();
        Assert.AreEqual($"Orders.uml#{Retrying}.entry", correspondences.Single(correspondence => correspondence.Source == "payment-retry-ask-again").Target);
        Assert.AreEqual($"action-to-behavior@{Rules.Version}", correspondences.Single(correspondence => correspondence.Source == "payment-retry-ask-again").Rule);
        Assert.AreEqual($"action-to-activity@{Rules.Version}", correspondences.Single(correspondence => correspondence.Source == "ask-again").Rule);
        Assert.AreEqual($"Orders.uml#{Activity}.action.ask-again-request-payment", correspondences.Single(correspondence => correspondence.Source == "ask-again-request-payment").Target);

        // The file reads back as it was written.
        var text = Xmi.Write(orders);
        Assert.AreEqual(text, Xmi.Write(Xmi.Read(orders.Name, text)));
    }

    [TestMethod]
    public void ActionsWithoutASuccessionHaveNoOrderAndAWarningSaysSo()
    {
        var designs = Designs(text => text.ReplaceOnce("        first countAttempt then requestPayment;\n", ""));
        var activity = designs.Resources.Single(resource => resource.Name == "Orders.uml").Elements()[Activity];
        CollectionAssert.AreEqual(new[] { "OpaqueAction", "OpaqueAction" }, activity.Owned("node").Select(node => node.Metaclass).ToArray());
        Assert.IsFalse(activity.Owned("edge").Any());
        var warning = designs.Diagnostics.Single(diagnostic => diagnostic.Code == "unordered-actions");
        Assert.AreEqual(DiagnosticSeverity.Warning, warning.Severity);
        StringAssert.Contains(warning.Message, "Saga::AskAgain has 2 actions and no succession between them");
    }

    [TestMethod]
    public void TheViewsShowWhatAStatePerformsAndEachActivity()
    {
        var views = Design.Server.DesignServer.Views(Designs());
        var states = views.Single(view => view.Name == "Orders.PaymentRetry.states");
        StringAssert.Contains(states.Text, $" : entry / askAgain\n");
        StringAssert.Contains(states.Text, $" : exit / note\n");
        CollectionAssert.AreEqual(new[] { "entry / askAgain", "exit / note" }, states.Graph!.Nodes.Single(node => node.Id == Retrying).Rows.ToArray());

        var activity = views.Single(view => view.Name == "Orders.AskAgain.activity");
        Assert.AreEqual("activity", activity.Kind);
        Assert.AreEqual("""
            flowchart TD
                orders_activity_ask_again_initial(("start"))
                orders_activity_ask_again_action_ask_again_count_attempt["countAttempt"]
                orders_activity_ask_again_action_ask_again_request_payment["requestPayment"]
                orders_activity_ask_again_final(("end"))
                orders_activity_ask_again_initial --> orders_activity_ask_again_action_ask_again_count_attempt
                orders_activity_ask_again_action_ask_again_count_attempt --> orders_activity_ask_again_action_ask_again_request_payment
                orders_activity_ask_again_action_ask_again_request_payment --> orders_activity_ask_again_final

            """, activity.Text);
        CollectionAssert.AreEqual(new[] { "initial", "action", "action", "final" }, activity.Graph!.Nodes.Select(node => node.Kind).ToArray());
        Assert.AreEqual(3, activity.Graph.Edges.Count);
    }

    [TestMethod]
    public void TheCodeOfThePlanIsTheSameWithTheActivities()
    {
        // What a state performs gives no code yet: the products of the plans are those without it.
        foreach (var unit in new[] { "orders", "payments" })
        {
            var (plain, _) = UmlToProduct.Derive(Fixtures.SagaDesigns(), unit);
            var (performing, problems) = UmlToProduct.Derive(Designs(), unit);
            Assert.AreEqual(0, problems.Count, string.Join("\n", problems));
            Assert.IsNotNull(plain);
            Assert.IsNotNull(performing);
            var transformer = new Templates.CSharp.CSharpTransformer();
            CollectionAssert.AreEqual(transformer.Project(plain.Product!).Select(file => $"{file.Path}\n{file.Content}").ToArray(),
                transformer.Project(performing.Product!).Select(file => $"{file.Path}\n{file.Content}").ToArray(), unit);
        }
    }

    [TestMethod]
    public void AnotherReaderReadsWhatAStatePerformsAndTheActivity()
    {
        using var directory = new TestDirectory();
        var designs = Designs();
        foreach (var resource in designs.Resources) directory.Write(resource.Name, Xmi.Write(resource));
        var reader = XmiReaderBuilder.Create().WithLogger(NullLoggerFactory.Instance).UsingSettings(settings =>
        {
            settings.LocalReferenceBasePath = directory.Root;
            settings.ThrowOnUnresolvedReferences = true;
            settings.UseStrictReading = true;
        }).Build();
        var orders = reader.Read(Path.Combine(directory.Root, "Orders.uml")).Packages.Single(package => package.XmiId == "orders");
        var coordinator = orders.PackagedElement.OfType<uml4net.StructuredClassifiers.IComponent>().Single(component => component.XmiId == "orders.component.part-orders");
        var state = coordinator.OwnedBehavior.OfType<IStateMachine>().Single().Region.Single().Subvertex.OfType<IState>().Single(each => each.XmiId == Retrying);
        var entry = (IActivity)state.Entry.Single();
        Assert.AreEqual(Activity, entry.Node.OfType<ICallBehaviorAction>().Single().Behavior.XmiId);
        Assert.AreEqual("note", state.Exit.Single().Name);
        var activity = orders.PackagedElement.OfType<IActivity>().Single(each => each.XmiId == Activity);
        Assert.AreEqual(4, activity.Node.Count);
        var flows = activity.Edge.OfType<IControlFlow>().ToArray();
        CollectionAssert.AreEqual(new[] { " -> countAttempt", "countAttempt -> requestPayment", "requestPayment -> " },
            flows.Select(flow => $"{flow.Source.Name} -> {flow.Target.Name}").ToArray());
        Assert.IsInstanceOfType<IInitialNode>(flows[0].Source);
        Assert.IsInstanceOfType<IActivityFinalNode>(flows[2].Target);
    }
}
