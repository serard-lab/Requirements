#if !NET5_0_OR_GREATER
using System.Runtime.CompilerServices;

namespace Builder.CSharp;

/// <summary>
/// ReferenceEqualityComparer for netstandard2.0, which .NET 5 introduced. The reference uses it in VisitedObjects but
/// declares no polyfill, so its netstandard2.0 build fails: this is the only addition to the copy. See README.md.
/// </summary>
internal sealed class ReferenceEqualityComparer : IEqualityComparer<object?>
{
    public static ReferenceEqualityComparer Instance { get; } = new();

    private ReferenceEqualityComparer() { }

    public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);

    public int GetHashCode(object? obj) => RuntimeHelpers.GetHashCode(obj!);
}
#endif
