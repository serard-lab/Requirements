namespace Saga.PowerShell;

public sealed record OrderContext(string OrderId, bool PaymentRetry);
