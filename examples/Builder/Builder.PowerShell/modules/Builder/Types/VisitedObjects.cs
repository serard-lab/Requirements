using System.Collections.Concurrent;

namespace Builder.PowerShell;

/// <summary>The objects that a build of a graph has met, by identity.</summary>
public sealed class VisitedObjects
{
    private readonly ConcurrentDictionary<object, IBuilder> _visited = new(ReferenceEqualityComparer.Instance);

    // BUILDER:OP-IS-VISITED
    public bool IsVisited(object? obj, IBuilder builder)
    {
        if (obj is null)
        {
            return false;
        }

        return !_visited.TryAdd(obj, builder);
    }
}
