namespace Saga.PowerShell;

public sealed record StockReleased(string OrderId) : IEvent;
