namespace Shapes.PowerShell;

public sealed record Node(double Value, Node? Next) : IMessage;
