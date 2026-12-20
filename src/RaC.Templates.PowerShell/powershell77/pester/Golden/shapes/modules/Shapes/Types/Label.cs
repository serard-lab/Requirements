namespace Shapes.PowerShell;

public sealed record Label(string Title, IReadOnlyList<string>? Tags, Color Color) : ITagged;
