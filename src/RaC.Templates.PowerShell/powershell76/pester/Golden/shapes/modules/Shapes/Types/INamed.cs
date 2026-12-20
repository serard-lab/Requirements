namespace Shapes.PowerShell;

public interface INamed<T>
{
    string Name { get; }
    string? Nick { get; set; }
    void Rename(string name);
    IReadOnlyList<T> Visit(Func<T, bool> each);
}
