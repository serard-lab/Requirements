namespace Saga.PowerShell;

public sealed record ReleaseStock(string OrderId) : ICommand;
