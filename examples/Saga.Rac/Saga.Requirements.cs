using System.Collections.Immutable;
using RaC.Sdk;
using Verify = RaC.Sdk.Verification;

namespace Saga.Rac;

public sealed class RISK_001_Duplicate_Charge : Risk;

public sealed class REQ_001_Release_Stock_After_Final_Rejection : FunctionalRequirement
{
    public override string Statement => "When payment is definitively rejected, the system shall release the reservation.";

    public override Intent Intent => new(
        Why: "Do not retain stock after a final rejection.",
        When: "Payment is definitively rejected",
        Where: "Order fulfilment",
        How: "Observe release of the affected reservation.");

    public override Classification Classification => new(Level.System, Priority.Must);
    public override ImmutableArray<Source> Sources => [new(Origin.Stakeholder, "Inventory operations")];
}

public sealed class REQ_002_Commit_Each_Effect_Once : ReliabilityRequirement
{
    public override string Statement => "When an input message is redelivered, the system shall commit each requested business effect once.";

    public override Intent Intent => new(
        Why: "The broker delivers messages at least once.",
        When: "A message is delivered again",
        Where: "Stock and payment processing",
        How: "Count committed effects per business operation.");

    public override Classification Classification => new(Level.System, Priority.Must);
    public override ImmutableArray<Source> Sources => [new(Origin.Decision, "ADR-007")];
}

public sealed class REQ_003_Release_Stock_Within_30_Seconds : FunctionalRequirement,
    IRefines<REQ_001_Release_Stock_After_Final_Rejection>
{
    public override string Statement => "When payment is definitively rejected, the system shall release stock within 30 seconds.";

    public override Intent Intent => new(
        Why: "Bound the time unavailable stock remains reserved.",
        When: "The final payment attempt is rejected",
        Where: "Stock compensation",
        How: "Check the release deadline with retry enabled and disabled.");

    public override Classification Classification => new(Level.Software, Priority.Must);
}

public sealed class REQ_004_Cancel_Unanswered_Payments : FunctionalRequirement
{
    public override string Statement => "If payment remains unanswered for two minutes, the system shall cancel the order and release stock.";

    public override Intent Intent => new(
        Why: "A silent provider could hold stock indefinitely.",
        When: "The provider remains silent for two minutes",
        Where: "Orders awaiting payment",
        How: "Simulate provider silence and observe cancellation and release.");

    public override Classification Classification => new(Level.Software, Priority.Should);
    public override ImmutableArray<Source> Sources => [new(Origin.Stakeholder, "Inventory operations")];
    public override Lifecycle Lifecycle => Lifecycle.Proposed;
}

public sealed class REQ_005_Request_Payment_Once_Per_Attempt : FunctionalRequirement,
    IDerivedFrom<REQ_002_Commit_Each_Effect_Once>, IAddresses<RISK_001_Duplicate_Charge>
{
    public override string Statement => "The system shall request payment at most once per attempt.";

    public override Intent Intent => new(
        Why: "Prevent duplicate charges.",
        Who: new Actor("Customer"),
        When: "A payment attempt is requested",
        Where: "Initial and retry payment attempts",
        How: "Count committed requests by order and attempt number.");

    public override Classification Classification => new(Level.Software, Priority.Must, Criticality: Severity.Major);
    public override ImmutableArray<Source> Sources => [new(Origin.Incident, "INC-2231")];
    public override RiskAssessment Risk => new(Severity.Major, Likelihood.Occasional,
        Detectability.Difficult, "A customer may be charged twice.");
    public override VerificationStrategy Verification => Verify.AllOf(Verify.Process, Verify.Property);
}

public sealed class REQ_006_Retry_Rejected_Payment_Once : FunctionalRequirement
{
    public override string Statement => "Where payment retry is enabled, the system shall retry once before treating rejection as final.";

    public override Intent Intent => new(
        Why: "Some rejections are transient.",
        When: "The first payment attempt is rejected",
        Where: "Orders with payment retry enabled",
        How: "Check for one retry and no premature cancellation.");

    public override Classification Classification => new(Level.Software, Priority.Could);
    public override ImmutableArray<Source> Sources => [new(Origin.Stakeholder, "Payments product")];
    public override Applicability Applicability => Applicability.When<RetrySwitch>();
}

public sealed class REQ_007_Reserve_Stock_On_Order_Placement : FunctionalRequirement
{
    public override string Statement => "When an order is placed, the system shall reserve stock.";

    public override Intent Intent => new(
        Why: "Only sell available goods.",
        When: "An order is placed",
        Where: "Stock reservation",
        How: "Observe a single reservation for the order.");

    public override Classification Classification => new(Level.Software, Priority.Must);
    public override ImmutableArray<Source> Sources => [new(Origin.Stakeholder, "Order management")];
}

public sealed class REQ_008_Request_Payment_After_Reservation : FunctionalRequirement
{
    public override string Statement => "When stock is reserved, the system shall request payment.";

    public override Intent Intent => new(
        Why: "Only charge for reserved items.",
        When: "Stock is reserved",
        Where: "Order payment",
        How: "Verify the first payment request after reservation.");

    public override Classification Classification => new(Level.Software, Priority.Must);
    public override ImmutableArray<Source> Sources => [new(Origin.Stakeholder, "Order management")];
}

public sealed class REQ_009_Publish_Stock_Release_Within_SLA : LatencyRequirement
{
    public override string Statement =>
        $"When payment is definitively rejected, the system shall publish stock release within {MaximumLatency.TotalMilliseconds} ms in {Percentile.Value}% of cases.";

    public override Intent Intent => new(
        Why: "Keep inventory fresh within the storefront SLA.",
        When: "Payment is definitively rejected",
        Where: "Stock release publication",
        How: "Measure release latency from final rejection to publication.");

    public override Classification Classification => new(Level.Software, Priority.Should);
    public override ImmutableArray<Source> Sources => [new(Origin.Contract, "Storefront SLA", "4.2")];
    public override Governance Governance => new(Owner: "Order fulfilment team", ReviewInterval: TimeSpan.FromDays(180));
    public override TimeSpan MaximumLatency => TimeSpan.FromMilliseconds(500);
    public override Percentile Percentile => Percentile.P99;
    public override TimeSpan? Goal => TimeSpan.FromMilliseconds(200);
    public override Measurement Measurement => new(Samples: 2000, Warmup: 200, Runs: 3);
    public override EnvironmentProfile Environment => new("reference");
}

public sealed class REQ_010_Keep_Card_Data_Out_Of_Orders : ConstraintRequirement
{
    public override string Statement => "The order context shall store no payment card data.";

    public override Intent Intent => new(
        Why: "Only the payment context handles card details.",
        When: "Order data is stored",
        Where: "Order context",
        How: "Inspect persisted fields and messages for payment card data.");

    public override Classification Classification => new(Level.System, Priority.Must);
    public override ImmutableArray<Source> Sources => [new(Origin.Decision, "ADR-011")];
    public override VerificationStrategy Verification => Verify.Inspection;
}

public sealed class REQ_011_Recover_After_Release_Commit : RecoveryRequirement,
    IRefines<REQ_002_Commit_Each_Effect_Once>
{
    public override string Statement =>
        "After a worker restart and redelivery, stock release shall have exactly one committed effect per order.";
    public override Intent Intent => new("Prevent duplicate stock credits after a crash.",
        When: "Stock release committed before broker acknowledgement.", Where: "Stock worker",
        How: "Terminate the worker, restart it, redeliver the message and query the durable ledger.");
    public override RecoveryPlan Recovery => new(RecoveryPoint.AfterCommitBeforeAcknowledgement,
        Redeliveries: 2, ExpectedCommittedEffects: 1);
}

public sealed class REQ_012_Replay_Compensation_Independently : PortableOracleRequirement
{
    public override string Statement =>
        "The verification system shall replay identical compensation cases against expected observations computed independently of the product.";
    public override Intent Intent => new("Detect disagreement between target implementations.",
        How: "Compare canonical event order and committed effects for the same order and toggle snapshot.");
    public override ImmutableArray<Source> Sources => [new(Origin.Decision, "PLAN-CSharp.md §5")];
    public override OraclePlan Oracle => new("Canonical JSON", "Ordered events and committed effect counts", true);
}

public sealed record AC_COMP_005_Recover_Release() : AcceptanceId(
    "Prevent duplicate credits", "Worker restarts", "Stock", "Inspect the durable ledger after redelivery.");

public sealed record AC_COMP_006_Replay_Release() : AcceptanceId(
    "Detect divergence", "Replay a compensation case", "Every target", "Compare with independent expected output.");

public sealed record AC_RES_001_Reserve_Stock_Once() : AcceptanceId(
    Why: "Prevent duplicate reservations",
    When: "OrderPlaced is redelivered",
    Where: "Stock reservation",
    How: "Count committed reservations.");

public sealed record AC_RES_002_Request_Payment_Once() : AcceptanceId(
    Why: "Prevent duplicate charges",
    When: "StockReserved is redelivered",
    Where: "First payment attempt",
    How: "Count committed payment requests.");

public sealed record AC_RES_003_Ignore_Unrelated_Reservations() : AcceptanceId(
    Why: "Prevent charging an order for another order's stock",
    When: "A foreign reservation arrives before the order's own reservation",
    Where: "First payment attempt",
    How: "Require silence, then exactly one payment request for the matching order.");

public sealed record AC_RETRY_002_Ignore_Stale_Rejections() : AcceptanceId(
    Why: "Prevent premature stock release and duplicate payment attempts",
    When: "A new event reports the first rejection after the retry has started",
    Where: "Retry enabled",
    How: "Require silence until the second attempt is rejected, then exactly one release command.");

public sealed record AC_RETRY_001_Retry_Only_Once() : AcceptanceId(
    Why: "Avoid premature cancellation",
    When: "The first rejection is delivered twice",
    Where: "Retry enabled",
    How: "Count retries and exclude release or cancellation.");

public sealed record AC_COMP_001_Release_Without_Retry() : AcceptanceId(
    Why: "Free reserved stock",
    When: "The first rejection is final",
    Where: "Retry disabled",
    How: "Check release count and cancellation order.");

public sealed record AC_COMP_003_Measure_Direct_Release() : AcceptanceId(
    Why: "Keep storefront availability current",
    When: "The first attempt fails",
    Where: "Retry disabled",
    How: "Measure release latency.");

public sealed record AC_COMP_002_Release_After_Retry() : AcceptanceId(
    Why: "Free stock after exhausting retries",
    When: "The second rejection is final",
    Where: "Retry enabled",
    How: "Check release count and cancellation order.");

public sealed record AC_COMP_004_Measure_Release_After_Retry() : AcceptanceId(
    Why: "Keep storefront availability current",
    When: "The second attempt fails",
    Where: "Retry enabled",
    How: "Measure release latency from the second rejection.");
