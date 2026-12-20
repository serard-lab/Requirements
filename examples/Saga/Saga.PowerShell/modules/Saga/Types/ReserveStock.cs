namespace Saga.PowerShell;

public sealed record ReserveStock(string OrderId) : ICommand;
