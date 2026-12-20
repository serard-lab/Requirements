namespace Shapes.PowerShell;

public sealed record Closed(long At, string? Reason) : IEvent;
