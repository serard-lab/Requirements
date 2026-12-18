using System.Text.Json;
using System.Text.Json.Serialization;

namespace RaC.Graph;

public sealed record CaseScore(int Passed, int Total, string? FirstFailure);
// Executed statements of one product file. Missed holds the 1-based lines of the statements never reached.
public sealed record Coverage(string File, int Covered, int Total, int[] Missed);
public sealed record TestScores(int Seed, CaseScore Fuzz, CaseScore Property, string[] Killed, string[] Survived,
    Coverage? Coverage = null);

public sealed record Observation(string Scope, string Environment, string[] Arguments,
    Dictionary<string, bool> Switches, string Status, string? Reason, Guid ProductBuild,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TestScores? Scores = null);

public sealed record Node(string Id, string Kind, string Name, Observation? Result = null);
public sealed record Edge(string From, string Relation, string To);
public sealed record Site(string Id, string File, int Line, int Column, int Length, bool Declaration);
public sealed record Step(string Id, string? Via, string? Relation);

/// <param name="Basis">
/// For each test with evidence, the digest of each concept that the evidence rests on, as the sources were when it ran:
/// an editor compares them with the live digests to tell which results were produced on other code. Optional.
/// </param>
public sealed record Snapshot(int Schema, string Framework, DateTimeOffset Started,
    Dictionary<string, string> Sources, Node[] Nodes, Edge[] Edges, Site[] Sites,
    Dictionary<string, string[]> Links, Dictionary<string, Step[]> Impacts,
    Dictionary<string, Dictionary<string, string>>? Basis = null)
{
    public const int Version = 2;
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static Snapshot Read(string path)
    {
        var data = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(path), Json);
        if (data?.Schema != Version) throw new InvalidDataException("Rebuild the trace with the current runner.");
        return data;
    }
}

// Edges point from a dependent to its dependency. Containment is navigation only.
public sealed class TraceGraph
{
    private readonly Dictionary<string, Node> nodes = [];
    private readonly HashSet<Edge> edges = [];
    private readonly Dictionary<string, List<Edge>> incoming = [];
    private readonly Dictionary<string, List<Edge>> outgoing = [];
    public IEnumerable<Node> Nodes => nodes.Values;
    public Node this[string id] => nodes[id];
    public IEnumerable<Edge> Out(string id) => outgoing[id];
    public IEnumerable<Edge> In(string id) => incoming[id];

    public static TraceGraph Load(Snapshot snapshot)
    {
        var graph = new TraceGraph();
        foreach (var node in snapshot.Nodes) graph.Add(node);
        foreach (var edge in snapshot.Edges) graph.Link(edge.From, edge.Relation, edge.To);
        graph.Validate();
        return graph;
    }

    public void Add(Node node)
    {
        if (!nodes.TryAdd(node.Id, node)) throw new InvalidDataException($"Duplicate graph ID {node.Id}");
        incoming.Add(node.Id, []);
        outgoing.Add(node.Id, []);
    }

    public void Link(string from, string relation, string to)
    {
        if (!nodes.ContainsKey(from) || !nodes.ContainsKey(to))
            throw new InvalidDataException($"Unresolved edge {from} {relation} {to}");
        var edge = new Edge(from, relation, to);
        if (!edges.Add(edge)) return;
        outgoing[from].Add(edge);
        incoming[to].Add(edge);
    }

    public void Validate()
    {
        var done = new HashSet<string>();
        var visiting = new HashSet<string>();
        void Visit(string id)
        {
            if (done.Contains(id)) return;
            if (!visiting.Add(id)) throw new InvalidDataException($"Dependency cycle at {id}");
            foreach (var edge in Out(id))
                if (edge.Relation is "requires" or "refines" or "partOf" or "derivedFrom" or "dependsOn" or "supersedes")
                    Visit(edge.To);
            visiting.Remove(id);
            done.Add(id);
        }
        foreach (var id in nodes.Keys) Visit(id);
    }

    // One shortest explanation per affected node. A satisfaction edge warrants review
    // of a feature, but never invalidates unrelated criteria grouped under that feature.
    public IEnumerable<Step> Impact(string id)
    {
        var queue = new Queue<Step>();
        var seen = new HashSet<string> { id };
        queue.Enqueue(new Step(id, null, null));
        while (queue.TryDequeue(out var current))
        {
            yield return current;
            if (nodes[current.Id].Kind == "spec")
                foreach (var child in Out(current.Id).Where(e => e.Relation == "contains"))
                    if (seen.Add(child.To)) queue.Enqueue(new Step(child.To, current.Id, "contains"));
            if (current.Relation == "satisfies") continue;
            foreach (var edge in In(current.Id).OrderBy(e => e.From, StringComparer.Ordinal))
            {
                if (edge.Relation is "contains" or "conflictsWith" or "excludes") continue;
                if (seen.Add(edge.From)) queue.Enqueue(new Step(edge.From, current.Id, edge.Relation));
            }
        }
    }

    // This projection is also consumed by the editor. Keep evidence scoped to impacted tests.
    public string[] Related(string id)
    {
        var relevant = Impact(id).Select(s => s.Id).ToHashSet();
        foreach (var neighbor in Out(id)) relevant.Add(neighbor.To);
        foreach (var neighbor in In(id)) relevant.Add(neighbor.From);
        var queue = new Queue<string>(relevant);
        while (queue.TryDequeue(out var current))
            foreach (var edge in Out(current))
            {
                if (edge.Relation == "contains" || (edge.Relation == "satisfies" && current != id)) continue;
                if (relevant.Add(edge.To)) queue.Enqueue(edge.To);
            }
        relevant.Remove(id);
        return relevant.Order(StringComparer.Ordinal).ToArray();
    }

    public Snapshot Export(string framework, DateTimeOffset started, Dictionary<string, string> sources, Site[] sites)
    {
        Validate();
        var ordered = Nodes.OrderBy(n => n.Id, StringComparer.Ordinal).ToArray();
        return new Snapshot(Snapshot.Version, framework, started, sources, ordered,
            edges.OrderBy(e => e.From, StringComparer.Ordinal).ThenBy(e => e.Relation, StringComparer.Ordinal)
                .ThenBy(e => e.To, StringComparer.Ordinal).ToArray(), sites,
            ordered.Where(n => n.Result is null).ToDictionary(n => n.Id, n => Related(n.Id)),
            ordered.Where(n => n.Result is null).ToDictionary(n => n.Id, n => Impact(n.Id).ToArray()));
    }
}
