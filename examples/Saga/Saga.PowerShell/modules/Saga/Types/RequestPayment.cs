namespace Saga.PowerShell;

public sealed record RequestPayment(string OrderId, int Attempt) : ICommand;
