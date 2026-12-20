namespace Saga.PowerShell;

public sealed record PaymentRejected(string OrderId, string EventId, int Attempt) : IEvent;
