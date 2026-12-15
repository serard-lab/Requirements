using System.Linq.Expressions;
using Saga.CSharp;
using RaC.Sdk;

namespace Saga.Rac;

[Spec("0.3.0", Style.Industrial, Assurance.High)]
public sealed class SagaSpecification : Specification
{
    public override Type Subject => typeof(OrderSaga);
    public override IReadOnlyList<ExecutionScope> Scopes(DateOnly date) =>
    [
        FeatureContext.Create("direct", "local", date, (new RetrySwitch(), null)),
        FeatureContext.Create("retry", "local", date, (new RetrySwitch(), true))
    ];
    public override IReadOnlyList<Operation> Operations =>
    [
        Operation.Bind((OrderSaga saga, IEvent message) => saga.Handle(message))
            .For<FEAT_RESERVATION>().For<FEAT_COMPENSATION>().For<FEAT_PAYMENT_RETRY>()
    ];
}

public sealed class ART_ORDER_DATA_MODEL : Design,
    ISatisfies<REQ_010_Keep_Card_Data_Out_Of_Orders>
{
    public override string Path => "docs/design/order-data-model.md";
}

public sealed class ART_CARD_DATA_INSPECTION : Inspection,
    IVerifies<REQ_010_Keep_Card_Data_Out_Of_Orders>
{
    public override string Path => "docs/reviews/card-data-inspection.md";
}

public sealed class RetrySwitch : Toggle<OrderContext>
{
    public override Expression<Func<OrderContext, bool>> Read => order => order.PaymentRetry;
    public override string Key => "payment-retry";
    public override bool Default => false;
    public override DateOnly Expires => new(2027, 3, 31);
}

public sealed class FEAT_RESERVATION : Feature,
    ISatisfies<REQ_007_Reserve_Stock_On_Order_Placement>,
    ISatisfies<REQ_008_Request_Payment_After_Reservation>,
    ISatisfies<REQ_005_Request_Payment_Once_Per_Attempt>,
    ISatisfies<REQ_002_Commit_Each_Effect_Once>
{
    public override string Title => "Reserve stock and request payment";
}

public sealed class FEAT_COMPENSATION : Feature, IRequires<FEAT_RESERVATION>,
    ISatisfies<REQ_003_Release_Stock_Within_30_Seconds>,
    ISatisfies<REQ_002_Commit_Each_Effect_Once>,
    ISatisfies<REQ_009_Publish_Stock_Release_Within_SLA>,
    ISatisfies<REQ_011_Recover_After_Release_Commit>,
    ISatisfies<REQ_012_Replay_Compensation_Independently>
{
    public override string Title => "Release stock after final rejection";
}

public sealed class FEAT_PAYMENT_RETRY : Feature, IRequires<FEAT_COMPENSATION>, IControlledBy<RetrySwitch>,
    ISatisfies<REQ_006_Retry_Rejected_Payment_Once>,
    ISatisfies<REQ_005_Request_Payment_Once_Per_Attempt>,
    ISatisfies<REQ_002_Commit_Each_Effect_Once>
{
    public override string Title => "Retry a rejected payment once";
}

[Id(typeof(AC_RES_001_Reserve_Stock_Once))]
public sealed class ReserveOnce : Process<FEAT_RESERVATION>,
    IVerifies<REQ_007_Reserve_Stock_On_Order_Placement>,
    IVerifies<REQ_002_Commit_Each_Effect_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var saga = OrderFixture.Create(scope);
        var placed = new OrderPlaced("O42", "E1");
        Expect(saga.Handle(placed) is ReserveStock("O42"));
        Expect(saga.Handle(placed) is null);
    }
}

[Id(typeof(AC_RES_002_Request_Payment_Once))]
public sealed class PayOnce : Process<FEAT_RESERVATION>,
    IVerifies<REQ_008_Request_Payment_After_Reservation>,
    IVerifies<REQ_005_Request_Payment_Once_Per_Attempt>,
    IVerifies<REQ_002_Commit_Each_Effect_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var saga = OrderFixture.Create(scope);
        saga.Handle(new OrderPlaced("O42", "E1"));
        var reserved = new StockReserved("O42", "E2");
        Expect(saga.Handle(reserved) is RequestPayment("O42", 1));
        Expect(saga.Handle(reserved) is null);
    }
}

[Id(typeof(AC_RES_003_Ignore_Unrelated_Reservations))]
public sealed class IgnoreForeignReservation : Process<FEAT_RESERVATION>,
    IVerifies<REQ_008_Request_Payment_After_Reservation>,
    IVerifies<REQ_005_Request_Payment_Once_Per_Attempt>
{
    public override void Verify(ExecutionScope scope)
    {
        var saga = OrderFixture.Create(scope);
        Expect(saga.Handle(new OrderPlaced("O42", "E1")) is ReserveStock("O42"));
        Expect(saga.Handle(new StockReserved("O99", "E2")) is null);
        Expect(saga.Handle(new StockReserved("O42", "E3")) is RequestPayment("O42", 1));
        Expect(saga.Handle(new StockReserved("O42", "E4")) is null);
    }
}

[Id(typeof(AC_RETRY_002_Ignore_Stale_Rejections))]
public sealed class IgnoreStaleRejection : Process<FEAT_PAYMENT_RETRY>,
    IVerifies<REQ_006_Retry_Rejected_Payment_Once>,
    IVerifies<REQ_005_Request_Payment_Once_Per_Attempt>
{
    public override void Verify(ExecutionScope scope)
    {
        var saga = OrderFixture.AwaitingPayment(scope);
        Expect(saga.Handle(new PaymentRejected("O42", "E7", 1)) is RequestPayment("O42", 2));
        Expect(saga.Handle(new PaymentRejected("O42", "E8", 1)) is null);
        Expect(saga.Handle(new PaymentRejected("O42", "E9", 2)) is ReleaseStock("O42"));
        Expect(saga.Handle(new PaymentRejected("O42", "E10", 2)) is null);
    }
}

[Id(typeof(AC_RETRY_001_Retry_Only_Once))]
public sealed class RetryFirstRejection : Process<FEAT_PAYMENT_RETRY>,
    IVerifies<REQ_006_Retry_Rejected_Payment_Once>,
    IVerifies<REQ_005_Request_Payment_Once_Per_Attempt>,
    IVerifies<REQ_002_Commit_Each_Effect_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var saga = OrderFixture.AwaitingPayment(scope);
        var first = new PaymentRejected("O42", "E7", 1);
        Expect(saga.Handle(first) is RequestPayment("O42", 2));
        Expect(saga.Handle(first) is null);
    }
}

[Id(typeof(AC_COMP_001_Release_Without_Retry))]
public sealed class WithoutRetry : Process<FEAT_COMPENSATION>, IWhenDisabled<RetrySwitch>,
    IVerifies<REQ_003_Release_Stock_Within_30_Seconds>,
    IVerifies<REQ_002_Commit_Each_Effect_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var saga = OrderFixture.AwaitingPayment(scope);
        var final = new PaymentRejected("O42", "E7", 1);
        Expect(saga.Handle(final) is ReleaseStock("O42"));
        Expect(saga.Handle(final) is null);
        Expect(saga.Handle(new StockReleased("O42")) is OrderCancelled("O42"));
        Expect(saga.Handle(new StockReleased("O42")) is null);
    }
}

[Id(typeof(AC_COMP_003_Measure_Direct_Release))]
public sealed class DirectLatency :
    LatencyMeasure<FEAT_COMPENSATION, REQ_009_Publish_Stock_Release_Within_SLA, WithoutRetry>,
    IWhenDisabled<RetrySwitch>
{
    public override MeasurementWindow Window =>
        MeasurementWindow.Between<IEvent, PaymentRejected, StockReleased>(attempt: 1);
}

[Id(typeof(AC_COMP_002_Release_After_Retry))]
public sealed class AfterRetry : Process<FEAT_COMPENSATION>, IWhenEnabled<RetrySwitch>,
    IVerifies<REQ_003_Release_Stock_Within_30_Seconds>,
    IVerifies<REQ_002_Commit_Each_Effect_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var saga = OrderFixture.AwaitingPayment(scope);
        Expect(saga.Handle(new PaymentRejected("O42", "E7", 1)) is RequestPayment("O42", 2));
        var final = new PaymentRejected("O42", "E8", 2);
        Expect(saga.Handle(final) is ReleaseStock("O42"));
        Expect(saga.Handle(final) is null);
        Expect(saga.Handle(new StockReleased("O42")) is OrderCancelled("O42"));
        Expect(saga.Handle(new StockReleased("O42")) is null);
    }
}

[Id(typeof(AC_COMP_004_Measure_Release_After_Retry))]
public sealed class RetryLatency :
    LatencyMeasure<FEAT_COMPENSATION, REQ_009_Publish_Stock_Release_Within_SLA, AfterRetry>,
    IWhenEnabled<RetrySwitch>
{
    public override MeasurementWindow Window =>
        MeasurementWindow.Between<IEvent, PaymentRejected, StockReleased>(attempt: 2);
}


internal static class OrderFixture
{
    public static OrderSaga Create(ExecutionScope scope)
    {
        var context = new OrderContext("O42", scope.Switches[typeof(RetrySwitch)]);
        if (!new RetrySwitch().Matches(context, scope))
            throw new InvalidOperationException("The product context differs from the verification scope.");
        return new OrderSaga(context);
    }

    public static OrderSaga AwaitingPayment(ExecutionScope scope)
    {
        var saga = Create(scope);
        saga.Handle(new OrderPlaced("O42", "E1"));
        saga.Handle(new StockReserved("O42", "E2"));
        return saga;
    }
}


[Id(typeof(AC_COMP_005_Recover_Release))]
public sealed class RecoverRelease : PlannedCheck<FEAT_COMPENSATION>,
    IVerifies<REQ_011_Recover_After_Release_Commit>
{
    public override string MissingCapability => "Durable stock store, restart and broker redelivery harness";
}

[Id(typeof(AC_COMP_006_Replay_Release))]
public sealed class ReplayRelease : PlannedCheck<FEAT_COMPENSATION>,
    IVerifies<REQ_012_Replay_Compensation_Independently>
{
    public override string MissingCapability => "Independent model interpreter and portable replay corpus";
}
