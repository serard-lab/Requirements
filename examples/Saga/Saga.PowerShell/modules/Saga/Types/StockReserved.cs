namespace Saga.PowerShell;

public sealed record StockReserved(string OrderId, string EventId) : IEvent;
