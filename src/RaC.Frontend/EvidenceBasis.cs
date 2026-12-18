using RaC.Graph;

namespace RaC.Frontend;

/// <summary>
/// What a test's evidence rests on: the test, the criteria it checks, their features and requirements, the operations
/// those features bind and the operations the test calls. Each has a digest of its declaration, without trivia, so that
/// a result can be told apart from code that changed since it ran. It is a display hint, not the gate's freshness: it
/// does not follow every method that a test reaches through the product.
/// </summary>
public static class EvidenceBasis
{
    private static readonly HashSet<string> FromCriterion = ["belongsTo", "verifies", "whenEnabled", "whenDisabled", "exercises"];
    private static readonly HashSet<string> FromFeature = ["satisfies", "boundTo", "controlledBy"];

    public static IEnumerable<string> Of(TraceGraph graph, string test)
    {
        var found = new SortedSet<string>(StringComparer.Ordinal) { test };
        foreach (var edge in graph.Out(test))
            if (edge.Relation == "calls") found.Add(edge.To);
            else if (edge.Relation == "checks")
            {
                found.Add(edge.To);
                foreach (var next in graph.Out(edge.To).Where(e => FromCriterion.Contains(e.Relation)))
                {
                    found.Add(next.To);
                    if (next.Relation == "belongsTo")
                        foreach (var feature in graph.Out(next.To).Where(e => FromFeature.Contains(e.Relation))) found.Add(feature.To);
                }
            }
        return found;
    }

    /// <summary>The basis of every test that has evidence, with the digests of the concepts that have a declaration.</summary>
    public static Dictionary<string, Dictionary<string, string>> Record(TraceGraph graph, IReadOnlyDictionary<string, string> digests) =>
        graph.Nodes.Where(n => n.Kind == "test" && graph.In(n.Id).Any(e => e.Relation == "resultOf"))
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToDictionary(n => n.Id, n => Of(graph, n.Id).Where(digests.ContainsKey).ToDictionary(id => id, id => digests[id], StringComparer.Ordinal),
                StringComparer.Ordinal);
}
