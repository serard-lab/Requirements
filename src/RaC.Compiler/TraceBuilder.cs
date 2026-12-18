using RaC.Frontend;
using RaC.Graph;

namespace RaC.Compiler;

/// <summary>
/// The trace of a run: the structure that the sources declare, as <see cref="StaticReader"/> reads it without running
/// anything, with the results that the native checks observed. Both read the same specifications, one from the sources
/// and one by reflection, so they must agree.
/// </summary>
public static class TraceBuilder
{
    // Relations that only the sources give: a test's calls and a product's use of another product's types.
    private static readonly HashSet<string> SourceOnly = ["calls", "usesType"];

    /// <summary>What reflection and the sources read differently, one line each. Evidence is left out.</summary>
    public static IReadOnlyList<string> Differences(TraceGraph native, TraceGraph declared)
    {
        static string Node(Node n) => $"{n.Id} ({n.Kind} {n.Name})";
        var reflected = native.Nodes.Where(n => n.Result is null).Select(Node).ToHashSet(StringComparer.Ordinal);
        var read = declared.Nodes.Where(n => n.Result is null).Select(Node).ToHashSet(StringComparer.Ordinal);
        var reflectedEdges = Edges(native).Where(e => e.Relation != "resultOf").Select(Format).ToHashSet(StringComparer.Ordinal);
        var readEdges = Edges(declared).Where(e => !SourceOnly.Contains(e.Relation)).Select(Format).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. reflected.Except(read).Order(StringComparer.Ordinal).Select(n => "Only by reflection: node " + n),
            .. read.Except(reflected).Order(StringComparer.Ordinal).Select(n => "Only in the sources: node " + n),
            .. reflectedEdges.Except(readEdges).Order(StringComparer.Ordinal).Select(e => "Only by reflection: " + e),
            .. readEdges.Except(reflectedEdges).Order(StringComparer.Ordinal).Select(e => "Only in the sources: " + e)
        ];
    }

    /// <summary>
    /// The structure of <paramref name="model"/> with the evidence of <paramref name="native"/>. Throws when the two
    /// read the specifications differently.
    /// </summary>
    public static TraceGraph Merge(TraceGraph native, StaticModel model)
    {
        var differences = Differences(native, model.Graph);
        if (differences.Count > 0)
            throw new InvalidDataException("The sources and the specification assemblies disagree:" + Environment.NewLine +
                string.Join(Environment.NewLine, differences.Take(40)) + (differences.Count > 40 ? $"{Environment.NewLine}... {differences.Count - 40} more" : ""));
        var graph = new TraceGraph();
        foreach (var node in model.Graph.Nodes) graph.Add(node);
        foreach (var edge in Edges(model.Graph)) graph.Link(edge.From, edge.Relation, edge.To);
        foreach (var evidence in native.Nodes.Where(n => n.Result is not null))
        {
            graph.Add(evidence);
            foreach (var edge in native.Out(evidence.Id)) graph.Link(edge.From, edge.Relation, edge.To);
        }
        return graph;
    }

    private static IEnumerable<Edge> Edges(TraceGraph graph) => graph.Nodes.SelectMany(n => graph.Out(n.Id));

    private static string Format(Edge e) => $"{e.From} {e.Relation} {e.To}";
}
