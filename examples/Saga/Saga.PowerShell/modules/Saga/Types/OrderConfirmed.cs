namespace Saga.PowerShell;

public sealed record OrderConfirmed(string OrderId) : IEvent;
