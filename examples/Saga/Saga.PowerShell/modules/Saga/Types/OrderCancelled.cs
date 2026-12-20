namespace Saga.PowerShell;

public sealed record OrderCancelled(string OrderId) : IEvent;
