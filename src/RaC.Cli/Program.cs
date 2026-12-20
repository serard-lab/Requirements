using System.Security.Cryptography;
using System.Text.Json;
using RaC.Graph;

try
{
    if (args is [var command, ..] && ToolchainCommands.Handles(command)) return await ToolchainCommands.RunAsync(args);
    if (args is [var scaffold, ..] && ScaffoldCommands.Handles(scaffold)) return ScaffoldCommands.Run(args);
    if (args is [var editor, ..] && EditorCommands.Handles(editor)) return await EditorCommands.RunAsync(args);
    if (args is [var design, ..] && DesignCommands.Handles(design)) return DesignCommands.Run(args);
    if (args is [var reqif, ..] && ReqifCommands.Handles(reqif)) return await ReqifCommands.RunAsync(args);
    var arguments = args.ToList();
    var json = arguments.Remove("--json");
    var file = arguments.IndexOf("--trace");
    string? path = null;
    if (file >= 0 && file + 1 < arguments.Count)
    {
        path = arguments[file + 1];
        arguments.RemoveRange(file, 2);
    }
    if (arguments.Count == 0 || arguments[0] is "-h" or "--help")
    {
        Console.WriteLine("rac summary | links <id> | impact <id> [--trace file] [--json]  (id can be file.cs:line:column)");
        Console.WriteLine(ScaffoldCommands.Help);
        Console.WriteLine(DesignCommands.Help);
        Console.WriteLine(ReqifCommands.Help);
        Console.WriteLine(EditorCommands.Help);
        Console.WriteLine(ToolchainCommands.Help);
        return 0;
    }
    path ??= Directory.EnumerateFiles(".rac", "trace.net*.json")
        .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    if (path == null) throw new InvalidDataException("Run RaC.Checks to produce a graph.");
    var report = Snapshot.Read(path);
    var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."));
    foreach (var (fileName, hash) in report.Sources)
    {
        var source = Path.GetFullPath(Path.Combine(root, fileName));
        if (!source.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            !File.Exists(source) || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(source))) != hash)
            throw new InvalidDataException($"Stale trace at {fileName}. Rebuild and rerun RaC.Checks.");
    }
    var graph = TraceGraph.Load(report);
    if (arguments is ["summary"])
    {
        var summary = new { report.Framework, report.Started, nodes = report.Nodes.Length,
            edges = report.Edges.Length, sites = report.Sites.Length,
            outcomes = graph.Nodes.Where(n => n.Result != null).CountBy(n => n.Result!.Status).ToDictionary() };
        Console.WriteLine(JsonSerializer.Serialize(summary, Snapshot.Json));
        return 0;
    }
    if (arguments.Count != 2 || arguments[0] is not ("impact" or "links"))
        throw new ArgumentException("Expected links <id> or impact <id>.");
    var query = arguments[1];
    var parts = query.Split(':');
    if (parts.Length >= 3 && int.TryParse(parts[^2], out var line) && int.TryParse(parts[^1], out var column))
    {
        var source = string.Join(':', parts[..^2]).Replace('\\', '/');
        query = report.Sites.SingleOrDefault(s => s.File == source && s.Line == line - 1 &&
            s.Column <= column - 1 && s.Column + s.Length > column - 1)?.Id
            ?? throw new ArgumentException($"No indexed symbol at {query}.");
    }
    var matches = graph.Nodes.Where(n => n.Id == query || n.Name == query).ToArray();
    if (matches.Length != 1) throw new ArgumentException($"Expected one node for '{arguments[1]}', found {matches.Length}. Use the qualified ID.");
    string id = matches.Single().Id;
    var steps = arguments[0] == "impact" ? graph.Impact(id)
        : graph.Out(id).Select(e => new Step(e.To, id, "→ " + e.Relation))
            .Concat(graph.In(id).Select(e => new Step(e.From, id, "← " + e.Relation)));
    var results = steps.Select(step => new
    {
        step.Id, step.Via, step.Relation, graph[step.Id].Kind, graph[step.Id].Name, graph[step.Id].Result,
        declaration = report.Sites.FirstOrDefault(s => s.Id == step.Id && s.Declaration)
    }).ToArray();
    if (json) Console.WriteLine(JsonSerializer.Serialize(results, Snapshot.Json));
    else foreach (var row in results)
    {
        var source = row.declaration is { } site ? $"{site.File}:{site.Line + 1}" : row.Result?.Status;
        Console.WriteLine($"{row.Id}  {row.Relation} {row.Via}  {source}");
    }
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or JsonException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}
