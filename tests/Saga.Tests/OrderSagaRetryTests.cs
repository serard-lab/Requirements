using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Sdk;
using Saga.CSharp;
using Saga.Rac;

namespace Saga.Tests;

[TestClass]
public sealed class OrderSagaRetryTests
{
    public const bool RetryEnabled = true;
    internal Scenario Input { get; init; } = new("A", "B", 1, []);

    [TestMethod, Id(typeof(AC_RES_002_Request_Payment_Once))]
    public void EarlyReservationDoesNotConsumePayment()
    {
        var id = Input.Order;
        var saga = new OrderSaga(id, RetryEnabled);
        Assert.IsNull(saga.Handle(new StockReserved(id, "early")));
        Assert.AreEqual(new ReserveStock(id), saga.Handle(new OrderPlaced(id, "placed")));
        foreach (var noise in Input.Noise) Assert.IsNull(saga.Handle(noise));
        Assert.AreEqual(new RequestPayment(id, 1), saga.Handle(new StockReserved(id, "ready")));
        for (var i = 0; i < Input.Repeats; i++)
            Assert.IsNull(saga.Handle(new StockReserved(id, $"again-{i}")));
    }

    [TestMethod, Id(typeof(AC_RETRY_001_Retry_Only_Once))]
    public void ForeignRejectionCannotUseRetry()
    {
        var id = Input.Order;
        var saga = new OrderSaga(id, RetryEnabled);
        saga.Handle(new OrderPlaced(id, "placed"));
        saga.Handle(new StockReserved(id, "ready"));
        foreach (var noise in Input.Noise) Assert.IsNull(saga.Handle(noise));
        for (var i = 0; i < Input.Repeats; i++)
            Assert.IsNull(saga.Handle(new PaymentRejected(Input.Foreign, $"other-{i}", 1)));
        Assert.AreEqual(new RequestPayment(id, 2), saga.Handle(new PaymentRejected(id, "first", 1)));
        Assert.IsNull(saga.Handle(new PaymentRejected(id, "first", 1)));
    }

    [TestMethod, Id(typeof(AC_RETRY_002_Ignore_Stale_Rejections))]
    public void StaleRejectionCannotCancelRetry()
    {
        var id = Input.Order;
        var saga = new OrderSaga(id, RetryEnabled);
        saga.Handle(new OrderPlaced(id, "placed"));
        saga.Handle(new StockReserved(id, "ready"));
        Assert.AreEqual(new RequestPayment(id, 2), saga.Handle(new PaymentRejected(id, "first", 1)));
        foreach (var noise in Input.Noise) Assert.IsNull(saga.Handle(noise));
        for (var i = 0; i < Input.Repeats; i++)
            Assert.IsNull(saga.Handle(new PaymentRejected(id, $"late-{i}", 1)));
        Assert.IsNull(saga.Handle(new StockReleased(id)));
        Assert.AreEqual(new ReleaseStock(id), saga.Handle(new PaymentRejected(id, "second", 2)));
        Assert.AreEqual(new OrderCancelled(id), saga.Handle(new StockReleased(id)));
    }
}
