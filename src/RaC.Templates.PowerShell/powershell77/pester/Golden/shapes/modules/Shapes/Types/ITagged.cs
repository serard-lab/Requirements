namespace Shapes.PowerShell;

public interface ITagged
{
    string Title { get; }
    IReadOnlyList<string>? Tags { get; }
    Color Color { get; }
}
