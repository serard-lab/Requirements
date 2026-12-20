namespace Saga.PowerShell;

public sealed record OrderPlaced(string OrderId, string EventId) : IEvent;
