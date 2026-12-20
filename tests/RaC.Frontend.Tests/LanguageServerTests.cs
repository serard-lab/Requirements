using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Frontend.Server;

namespace RaC.Frontend.Tests;

/// <summary>An editor talking to rac lsp in this process, over a pair of pipes.</summary>
internal sealed class TestClient : IAsyncDisposable
{
    private readonly AnonymousPipeServerStream toServer = new(PipeDirection.Out);
    private readonly AnonymousPipeServerStream fromServer = new(PipeDirection.Out);
    private readonly AnonymousPipeClientStream input;
    private readonly Task serving, reading;
    private readonly Dictionary<int, TaskCompletionSource<JsonNode>> pending = [];
    private readonly Channel<JsonObject> notifications = Channel.CreateUnbounded<JsonObject>();
    private readonly List<JsonObject> seen = [];
    private int next;

    /// <param name="dotnet">With it, the server builds again what changes on disk, and this runs its builds.</param>
    /// <param name="projects">The specification projects that the server builds and reads, as the workspaces' records name them.</param>
    public TestClient(string root, Func<IReadOnlyList<string>, Task<int>>? dotnet = null, IReadOnlyList<string>? projects = null)
    {
        input = new(PipeDirection.In, fromServer.ClientSafePipeHandle);
        var server = new LanguageServer(new AnonymousPipeClientStream(PipeDirection.In, toServer.ClientSafePipeHandle), fromServer, TextWriter.Null,
            root, "Release", "net10.0", build: dotnet != null)
        {
            Delay = TimeSpan.FromMilliseconds(50), RebuildOnChange = dotnet != null, RebuildDelay = TimeSpan.FromMilliseconds(50), Dotnet = dotnet,
            Projects = projects ?? []
        };
        serving = server.RunAsync();
        reading = Task.Run(ReadAsync);
    }

    public async Task<JsonNode> RequestAsync(string method, object? parameters)
    {
        var id = Interlocked.Increment(ref next);
        var answer = new TaskCompletionSource<JsonNode>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (pending) pending[id] = answer;
        await WriteAsync(new { jsonrpc = "2.0", id, method, @params = parameters });
        return await answer.Task.WaitAsync(TimeSpan.FromSeconds(60));
    }

    public Task NotifyAsync(string method, object? parameters) => WriteAsync(new { jsonrpc = "2.0", method, @params = parameters });

    /// <summary>The first notification, already received or still to come, that matches.</summary>
    public async Task<JsonObject> WaitAsync(string method, Func<JsonNode, bool>? match = null, double seconds = 60)
    {
        bool Matches(JsonObject message) => message["method"]!.GetValue<string>() == method && (match == null || match(message["params"]!));
        var found = seen.FirstOrDefault(Matches);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        while (found == null)
        {
            var message = await notifications.Reader.ReadAsync(timeout.Token);
            seen.Add(message);
            if (Matches(message)) found = message;
        }
        seen.Remove(found);
        return found;
    }

    /// <summary>Forgets the notifications received so far.</summary>
    public void Clear()
    {
        while (notifications.Reader.TryRead(out _)) { }
        seen.Clear();
    }

    private async Task WriteAsync(object message)
    {
        var body = Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(message, JsonRpc.Json));
        await toServer.WriteAsync(Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"));
        await toServer.WriteAsync(body);
        await toServer.FlushAsync();
    }

    private async Task ReadAsync()
    {
        var reader = new StreamReader(input, Encoding.ASCII);
        while (true)
        {
            var length = -1;
            for (var line = ReadLine(); line != ""; line = ReadLine())
            {
                if (line == null) return;
                if (line.StartsWith("Content-Length:", StringComparison.Ordinal)) length = int.Parse(line[15..]);
            }
            var body = new byte[length];
            await input.ReadExactlyAsync(body);
            var message = JsonNode.Parse(body)!.AsObject();
            if (message["id"] is { } id)
            {
                TaskCompletionSource<JsonNode> answer;
                lock (pending) pending.Remove(id.GetValue<int>(), out answer!);
                answer.SetResult(message);
            }
            else await notifications.Writer.WriteAsync(message);
        }

        string? ReadLine()
        {
            var bytes = new List<byte>();
            var one = new byte[1];
            while (true)
            {
                if (input.Read(one) == 0) return null;
                if (one[0] == '\n') return Encoding.ASCII.GetString(bytes.ToArray()).TrimEnd('\r');
                bytes.Add(one[0]);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await NotifyAsync("exit", null);
        await serving.WaitAsync(TimeSpan.FromSeconds(30));
        toServer.Dispose();
        fromServer.Dispose();
        try { await reading.WaitAsync(TimeSpan.FromSeconds(5)); } catch (IOException) { } catch (TimeoutException) { }
        input.Dispose();
    }
}

[TestClass]
public sealed class LanguageServerTests
{
    private const string Specification = Fixture.Usings + """
        namespace Fixture.Rac;

        [Spec("0.1.0", Style.Simple, Assurance.Standard)]
        public sealed class FixtureSpecification : Specification
        {
            public override Type Subject => typeof(Product);
            public override IReadOnlyList<Operation> Operations => [Operation.Bind((Product p) => p.Run()).For<FEAT_RUN>()];
        }

        public sealed class Product { public int Run() => 1; }

        public sealed class FEAT_RUN : Feature, ISatisfies<REQ_001_Run>
        {
            public override string Title => "Run";
        }

        public sealed class FEAT_WALK : Feature
        {
            public override string Title => "Walk";
        }

        public sealed class REQ_001_Run : FunctionalRequirement
        {
            public override string Statement => "The product shall run.";
            public override Intent Intent => new(Why: "Fixture");
        }

        public sealed class REQ_002_Walk : FunctionalRequirement
        {
            public override string Statement => "The product shall walk.";
            public override Intent Intent => new(Why: "Fixture");
        }
        """;

    private static bool Ready(JsonNode graph) => graph["state"]!.GetValue<string>() == "ready";

    private static bool HasEdge(JsonNode graph, string from, string relation, string to) =>
        graph["edges"]!.AsArray().Any(e => e!["from"]!.GetValue<string>() == from && e["relation"]!.GetValue<string>() == relation && e["to"]!.GetValue<string>() == to);

    // Applies the text edits of an LSP WorkspaceEdit to one document's text, from the last to the first.
    private static string Apply(string text, JsonNode edit)
    {
        var lines = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++) if (text[i] == '\n') lines.Add(i + 1);
        int Offset(JsonNode position) => lines[position["line"]!.GetValue<int>()] + position["character"]!.GetValue<int>();
        var edits = edit["documentChanges"]!.AsArray().Single()!["edits"]!.AsArray()
            .Select(e => (Start: Offset(e!["range"]!["start"]!), End: Offset(e["range"]!["end"]!), Text: e["newText"]!.GetValue<string>()))
            .OrderByDescending(e => e.Start);
        foreach (var (start, end, newText) in edits) text = text[..start] + newText + text[end..];
        return text;
    }

    private static async Task<(TestClient Client, JsonNode Graph)> StartAsync(Fixture fixture, Func<IReadOnlyList<string>, Task<int>>? dotnet = null,
        IReadOnlyList<string>? projects = null)
    {
        var client = new TestClient(fixture.Root, dotnet, projects);
        await client.RequestAsync("initialize", new { processId = (int?)null, rootUri = new Uri(fixture.Root).AbsoluteUri, capabilities = new { } });
        await client.NotifyAsync("initialized", new { });
        var graph = (await client.WaitAsync("rac/graphChanged", Ready))["params"]!;
        return (client, graph);
    }

    [TestMethod]
    public void MountedSourcesDoNotMixHostAndContainerManifests()
    {
        using var fixture = new Fixture(("Fixture.Specification.cs", Specification));
        var folder = Path.Combine(fixture.Root, "artifacts", "obj", "Fixture.Rac", "release_net10.0");
        Directory.CreateDirectory(folder);
        var manifest = Path.Combine(folder, Manifest.FileName);
        File.WriteAllText(manifest, "N|Fixture.Rac");
        Assert.AreEqual(manifest, Manifest.Discover(fixture.Root, "Release", "net10.0").Single().File);
    }

    [TestMethod]
    public async Task FollowsUnsavedText()
    {
        using var fixture = new Fixture(("Fixture.Specification.cs", Specification));
        var (client, graph) = await StartAsync(fixture);
        await using var _ = client;
        Assert.IsTrue((await client.RequestAsync("rac/memory", null))["result"]!["workingSetBytes"]!.GetValue<long>() > 0);
        Assert.IsTrue(HasEdge(graph, "FIXTURE:FEAT-RUN", "satisfies", "FIXTURE:REQ-001"));
        var path = fixture.PathOf("Fixture.Specification.cs");
        var uri = new Uri(path).AbsoluteUri;
        await client.NotifyAsync("textDocument/didOpen", new { textDocument = new { uri, languageId = "csharp", version = 1, text = Specification } });
        var changed = Specification.Replace("FEAT_WALK : Feature", "FEAT_WALK : Feature, ISatisfies<REQ_002_Walk>");
        await client.NotifyAsync("textDocument/didChange", new { textDocument = new { uri, version = 2 }, contentChanges = new[] { new { text = changed } } });
        var started = DateTime.UtcNow;
        var read = (await client.WaitAsync("rac/graphChanged", g => HasEdge(g, "FIXTURE:FEAT-WALK", "satisfies", "FIXTURE:REQ-002"), seconds: 10))["params"]!;
        Assert.IsTrue(DateTime.UtcNow - started < TimeSpan.FromSeconds(5), $"Read again after {DateTime.UtcNow - started}.");
        Assert.AreEqual(Specification, File.ReadAllText(path), "The server writes no file.");

        var line = changed.Split('\n').ToList().FindIndex(l => l.Contains("class FEAT_WALK", StringComparison.Ordinal));
        var at = await client.RequestAsync("rac/at", new { uri, line, character = changed.Split('\n')[line].IndexOf("FEAT_WALK", StringComparison.Ordinal) + 2 });
        Assert.AreEqual("FIXTURE:FEAT-WALK", at["result"]!.GetValue<string>());
        Assert.AreEqual(read["version"]!.GetValue<int>(), (await client.RequestAsync("rac/graph", null))["result"]!["version"]!.GetValue<int>());

        // A file that does not compile still gives the rest of the graph, and the reader's diagnostics.
        await client.NotifyAsync("textDocument/didChange", new { textDocument = new { uri, version = 3 },
            contentChanges = new[] { new { text = changed.Replace("REQ_002_Walk>", "REQ_003_Missing>") } } });
        var broken = (await client.WaitAsync("textDocument/publishDiagnostics", d => d["diagnostics"]!.AsArray().Count > 0, seconds: 10))["params"]!;
        Assert.AreEqual(uri, broken["uri"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task EditsTheEditorsTextAndUndoesExactly()
    {
        using var fixture = new Fixture(("Fixture.Specification.cs", Specification));
        var (client, graph) = await StartAsync(fixture);
        await using var _ = client;
        var uri = new Uri(fixture.PathOf("Fixture.Specification.cs")).AbsoluteUri;
        await client.NotifyAsync("textDocument/didOpen", new { textDocument = new { uri, languageId = "csharp", version = 7, text = Specification } });
        var version = graph["version"]!.GetValue<int>();
        var add = new { operation = "addRelation", from = "FIXTURE:FEAT-WALK", relation = "satisfies", to = "FIXTURE:REQ-002" };

        var response = (await client.RequestAsync("rac/edit", new { operation = add, version }))["result"]!;
        var edit = response["edit"]!;
        Assert.AreEqual(7, edit["documentChanges"]![0]!["textDocument"]!["version"]!.GetValue<int>());
        var text = Apply(Specification, edit);
        StringAssert.Contains(text, "FEAT_WALK : Feature, ISatisfies<REQ_002_Walk>");
        Assert.AreEqual("removeRelation", response["inverse"]!["operation"]!.GetValue<string>());

        // The diagram's version is old once the editor changed the text: the edit is refused, never shifted.
        await client.NotifyAsync("textDocument/didChange", new { textDocument = new { uri, version = 8 }, contentChanges = new[] { new { text } } });
        var stale = await client.RequestAsync("rac/edit", new { operation = add, version });
        Assert.AreEqual(RpcException.ContentModified, stale["error"]!["code"]!.GetValue<int>());

        var undo = (await client.RequestAsync("rac/edit", new { operation = response["inverse"] }))["result"]!;
        Assert.AreEqual(Specification, Apply(text, undo["edit"]!));
        Assert.AreEqual("addRelation", undo["inverse"]!["operation"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task BuildsAgainTheProjectOfAChangeOnDiskAndReadsWhatTheBuildAdded()
    {
        using var fixture = new Fixture(("Fixture.Specification.cs", Specification));
        var project = fixture.PathOf("Fixture.Rac.csproj");
        File.WriteAllText(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        // Older than its manifest, as after a build: the server starts without building.
        File.SetLastWriteTimeUtc(project, DateTime.UtcNow.AddDays(-1));
        var manifest = Path.Combine(Path.GetDirectoryName(project)!, "obj", "Release", "net10.0", Manifest.FileName);
        var added = fixture.PathOf("Fly.cs");
        var builds = new List<string[]>();
        var exitCode = 0;
        // The build records the new file in the manifest, as RecordSemanticInputs does.
        Task<int> Dotnet(IReadOnlyList<string> arguments)
        {
            lock (builds) builds.Add([.. arguments]);
            var lines = File.ReadAllLines(manifest).ToList();
            if (exitCode == 0 && !lines.Any(line => line.EndsWith(added, StringComparison.Ordinal)))
                File.WriteAllLines(manifest, lines.Append($"S|{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(added)))}|{added}"));
            return Task.FromResult(exitCode);
        }
        var (client, _) = await StartAsync(fixture, Dotnet);
        await using var __ = client;
        Assert.AreEqual(0, builds.Count, "The manifest is current: the first load builds nothing.");

        File.WriteAllText(added, Fixture.Usings + "namespace Fixture.Rac;\npublic sealed class FEAT_FLY : Feature, ISatisfies<REQ_002_Walk> { public override string Title => \"Fly\"; }\n");
        await client.NotifyAsync("workspace/didChangeWatchedFiles", new { changes = new[] { new { uri = new Uri(added).AbsoluteUri, type = 1 } } });
        var building = (await client.WaitAsync("rac/building", b => b["projects"]!.AsArray().Count > 0))["params"]!;
        Assert.AreEqual("Fixture.Rac", building["projects"]![0]!.GetValue<string>());
        Assert.IsTrue((await client.WaitAsync("rac/building", b => b["projects"]!.AsArray().Count == 0))["params"]!["reloaded"]!.GetValue<bool>(),
            "The build added a source to the manifest: the workspace is loaded again.");
        var read = (await client.WaitAsync("rac/graphChanged", g => Ready(g) && HasEdge(g, "FIXTURE:FEAT-FLY", "satisfies", "FIXTURE:REQ-002")))["params"]!;
        // Only the framework that the server reads, and no restore for a source.
        CollectionAssert.AreEqual(new[] { "build", project, "-c", "Release", "-p:RacFramework=net10.0", "--no-restore", "--nologo", "-v", "quiet" }, builds.Single());

        // A project file can change the packages: its build restores. A build that changes no manifest leaves the workspace
        // as it is, and so does a failed one, which says which project failed.
        client.Clear();
        var uri = new Uri(project).AbsoluteUri;
        await client.NotifyAsync("workspace/didChangeWatchedFiles", new { changes = new[] { new { uri, type = 2 } } });
        var unchanged = (await client.WaitAsync("rac/building", b => b["projects"]!.AsArray().Count == 0 && b["failed"]!.AsArray().Count == 0))["params"]!;
        Assert.IsFalse(unchanged["reloaded"]!.GetValue<bool>());
        Assert.IsFalse(builds[^1].Contains("--no-restore"));
        exitCode = 1;
        await client.NotifyAsync("workspace/didChangeWatchedFiles", new { changes = new[] { new { uri, type = 2 } } });
        var failed = (await client.WaitAsync("rac/building", b => b["failed"]!.AsArray().Count > 0))["params"]!;
        Assert.AreEqual("Fixture.Rac", failed["failed"]![0]!.GetValue<string>());
        // A file that a build wrote builds nothing.
        await client.NotifyAsync("workspace/didChangeWatchedFiles", new { changes = new[]
        {
            new { uri = new Uri(Path.Combine(Path.GetDirectoryName(manifest)!, "Fixture.Rac.AssemblyInfo.cs")).AbsoluteUri, type = 2 }
        } });
        await Task.Delay(500);
        Assert.AreEqual(3, builds.Count);
        Assert.AreEqual(read["version"]!.GetValue<int>(), (await client.RequestAsync("rac/graph", null))["result"]!["version"]!.GetValue<int>(),
            "No build changed a manifest after the one that added Fly.cs: the workspace was not loaded again.");
    }

    [TestMethod]
    public async Task BuildsAndReadsOnlyTheNamedSpecifications()
    {
        using var fixture = new Fixture(("Fixture.Specification.cs", Specification));
        var project = fixture.PathOf("Fixture.Rac.csproj");
        File.WriteAllText(project, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        File.SetLastWriteTimeUtc(project, DateTime.UtcNow.AddDays(-1));
        // A specification that no workspace names, built like the fixture's.
        var other = Path.Combine(fixture.Root, "examples", "Other", "Other.Rac");
        var source = Path.Combine(other, "Other.Specification.cs");
        Directory.CreateDirectory(Path.Combine(other, "obj", "Release", "net10.0"));
        File.WriteAllText(source, Specification.Replace("namespace Fixture.Rac;", "namespace Other.Rac;").Replace("FixtureSpecification", "OtherSpecification"));
        var references = File.ReadAllLines(Path.Combine(Path.GetDirectoryName(project)!, "obj", "Release", "net10.0", Manifest.FileName)).Where(line => line.StartsWith("R|"));
        File.WriteAllLines(Path.Combine(other, "obj", "Release", "net10.0", Manifest.FileName),
            ["N|Other.Rac", $"P|{Path.Combine(other, "Other.Rac.csproj")}", .. references, $"S|{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source)))}|{source}"]);
        // A named specification that was never built: the first load builds the named projects, and not the solution.
        var unbuilt = Path.Combine(fixture.Root, "examples", "New", "New.Rac", "New.Rac.csproj");
        Directory.CreateDirectory(Path.GetDirectoryName(unbuilt)!);
        File.WriteAllText(unbuilt, "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        File.WriteAllText(Path.Combine(fixture.Root, "Fixture.slnx"), "<Solution />");
        var builds = new List<string>();
        Task<int> Dotnet(IReadOnlyList<string> arguments)
        {
            lock (builds) builds.Add(arguments[1]);
            return Task.FromResult(0);
        }

        var (client, graph) = await StartAsync(fixture, Dotnet, [project, unbuilt]);
        await using var __ = client;
        CollectionAssert.AreEqual(new[] { project, unbuilt }, builds);
        var nodes = graph["nodes"]!.AsArray().Select(node => node!["id"]!.GetValue<string>()).ToArray();
        Assert.IsTrue(nodes.Contains("FIXTURE:FEAT-RUN"));
        Assert.IsFalse(nodes.Any(id => id.StartsWith("OTHER:", StringComparison.Ordinal)), "No workspace names Other.Rac.");

        // A Directory.* file builds the named projects again too.
        builds.Clear();
        var props = Path.Combine(fixture.Root, "Directory.Build.props");
        File.WriteAllText(props, "<Project />");
        await client.NotifyAsync("workspace/didChangeWatchedFiles", new { changes = new[] { new { uri = new Uri(props).AbsoluteUri, type = 1 } } });
        await client.WaitAsync("rac/building", b => b["projects"]!.AsArray().Count == 0);
        CollectionAssert.AreEqual(new[] { project, unbuilt }, builds);
    }

    [TestMethod]
    public async Task OffersQuickFixesOnAConcept()
    {
        using var fixture = new Fixture(("Fixture.Specification.cs", Specification));
        var (client, _) = await StartAsync(fixture);
        await using var __ = client;
        var uri = new Uri(fixture.PathOf("Fixture.Specification.cs")).AbsoluteUri;
        var line = Specification.Split('\n').ToList().FindIndex(l => l.Contains("class FEAT_WALK", StringComparison.Ordinal));
        var actions = (await client.RequestAsync("textDocument/codeAction", new
        {
            textDocument = new { uri }, range = new { start = new { line, character = 0 }, end = new { line, character = 0 } }, context = new { diagnostics = Array.Empty<object>() }
        }))["result"]!.AsArray();
        CollectionAssert.AreEquivalent(new[] { "Declare ISatisfies<REQ_001_Run> on FEAT_WALK", "Declare ISatisfies<REQ_002_Walk> on FEAT_WALK" },
            actions.Select(a => a!["title"]!.GetValue<string>()).ToArray());
        StringAssert.Contains(Apply(Specification, actions[0]!["edit"]!), "FEAT_WALK : Feature, ISatisfies<");
    }
}
