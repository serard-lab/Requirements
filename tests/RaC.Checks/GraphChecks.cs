using RaC.Graph;

internal static class GraphChecks
{
    public static void Verify(Snapshot snapshot)
    {
        var graph = TraceGraph.Load(snapshot);
        Require(snapshot.Sources.Keys.All(path => !path.StartsWith("../") && !Path.IsPathRooted(path)),
            "External compiler inputs cannot be navigation targets");
        foreach (var test in graph.Nodes.Where(n => n.Kind == "test" && n.Id.StartsWith("SAGA:TEST:Saga.Tests:")))
        {
            Require(snapshot.Sites.Single(s => s.Id == test.Id && s.Declaration).File.StartsWith("tests/Saga.Tests/"),
                $"Missing test source for {test.Name}");
            Require(graph.Out(test.Id).Any(e => e.Relation == "calls" && e.To == "SAGA:OP-HANDLE"),
                $"Missing operation call for {test.Name}");
            Require(graph.Out(test.Id).Single(e => e.Relation == "checks").To.StartsWith("SAGA:AC-"),
                $"Missing criterion for {test.Name}");
            Require(graph.In(test.Id).Count(e => e.Relation == "resultOf") == 1, $"Missing result for {test.Name}");
        }
        var impact = graph.Impact("SAGA:REQ-009").Select(s => graph[s.Id]).ToArray();
        Require(impact.Where(n => n.Kind == "test").Select(n => n.Name).Order()
            .SequenceEqual(["DirectLatency", "RetryLatency"]), "Sibling tests leaked into latency impact");
        Require(impact.Count(n => n.Result?.Status == "pending") == 2, "Lost scoped measurement results");
        Require(graph.Impact("SAGA:CONTEXT:OrderContext.PaymentRetry")
            .Any(s => s.Id == "SAGA:TEST:AC-RETRY-001"), "Missing impact through toggle");
        Require(graph.Out("BUILDER:PRODUCT").Any(e => e.Relation == "usesType" && e.To == "RESULT:PRODUCT"),
            "Missing cross-project type dependency");
        Require(!graph.Impact("RESULT:OP-MAP").Any(s => s.Id.StartsWith("BUILDER:")),
            "Using Result does not imply calling Map");
        Require(graph.Out("BUILDER:TEST:AC-BUILD-001").Any(e => e.Relation == "calls" && e.To == "BUILDER:OP-BUILD"),
            "Missing compiler-resolved call");
        Require(!graph.Out("BUILDER:TEST:AC-BUILD-001").Any(e => e.To == "BUILDER:OP-ADD-SECTION"),
            "Feature binding was misclassified as a call");
        Require(graph.In("SAGA:REQ-010").Any(e => e.Relation == "verifies" && graph[e.From].Kind == "artefact"),
            "Inspection is absent from the graph");
        Require(graph.Nodes.Any(n => n.Id == "SAGA:REQ-004"), "Unexecuted requirements must remain visible");
        Require(snapshot.Sites.GroupBy(s => (s.File, s.Line, s.Column)).All(g => g.Select(s => s.Id).Distinct().Count() == 1),
            "Ambiguous source span");

        var sample = new TraceGraph();
        sample.Add(new("a", "feature", "First"));
        sample.Add(new("b", "feature", "Second"));
        Reject(() => sample.Add(new("a", "feature", "Duplicate")));
        Reject(() => sample.Link("a", "requires", "missing"));
        sample.Link("a", "requires", "b");
        sample.Link("b", "requires", "a");
        Reject(sample.Validate);
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Accepted invalid graph");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
