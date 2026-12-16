namespace Saga.CSharp;

public interface IMessage;
public interface IEvent : IMessage;
public interface ICommand : IMessage;

public sealed record ReserveStock(string OrderId) : ICommand;
public sealed record ReleaseStock(string OrderId) : ICommand;
public sealed record RequestPayment(string OrderId, int Attempt) : ICommand;
public sealed record OrderPlaced(string OrderId, string EventId) : IEvent;
public sealed record StockReserved(string OrderId, string EventId) : IEvent;
public sealed record PaymentRejected(string OrderId, string EventId, int Attempt) : IEvent;
public sealed record StockReleased(string OrderId) : IEvent;
public sealed record OrderCancelled(string OrderId) : IEvent;
public sealed record OrderConfirmed(string OrderId) : IEvent;

public sealed record OrderContext(string OrderId, bool PaymentRetry);

// A single in-memory order session. The caller serializes delivery for each order.
public sealed class OrderSaga(OrderContext context)
{
    public OrderSaga(string orderId, bool retryEnabled) : this(new OrderContext(orderId, retryEnabled)) { }
    private readonly string orderId = context.OrderId;
    private bool reserved;
    private int attempt;
    private bool releasing;
    private bool cancelled;

    public IMessage? Handle(IEvent message)
    {
        switch (message)
        {
            case OrderPlaced placed when placed.OrderId == orderId && !reserved:
                reserved = true;
                return new ReserveStock(orderId);
            case StockReserved stock when stock.OrderId == orderId && reserved && attempt == 0:
                attempt = 1;
                return new RequestPayment(orderId, attempt);
            case PaymentRejected rejected when rejected.OrderId == orderId &&
                attempt > 0 && rejected.Attempt == attempt && !releasing:
                if (context.PaymentRetry && attempt == 1)
                    return new RequestPayment(orderId, ++attempt);
                releasing = true;
                return new ReleaseStock(orderId);
            case StockReleased release when release.OrderId == orderId && releasing && !cancelled:
                cancelled = true;
                return new OrderCancelled(orderId);
            default:
                return null;
        }
    }
}
