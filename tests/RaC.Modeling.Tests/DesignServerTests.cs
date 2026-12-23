using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Frontend.Server;
using RaC.Modeling.Design.Server;

namespace RaC.Modeling.Tests;

/// <summary>An editor talking to rac design serve in this process, over a pair of pipes.</summary>
internal sealed class DesignClient : IAsyncDisposable
{
    private readonly AnonymousPipeServerStream toServer = new(PipeDirection.Out);
    private readonly AnonymousPipeServerStream fromServer = new(PipeDirection.Out);
    private readonly AnonymousPipeClientStream input;
    private readonly Task serving, reading;
    private readonly Dictionary<int, TaskCompletionSource<JsonObject>> pending = [];
    private readonly Channel<JsonObject> notifications = Channel.CreateUnbounded<JsonObject>();
    private readonly List<JsonObject> seen = [];
    private int next;

    public DesignClient(string manifest, string? code = null)
    {
        input = new(PipeDirection.In, fromServer.ClientSafePipeHandle);
        var server = new DesignServer(new AnonymousPipeClientStream(PipeDirection.In, toServer.ClientSafePipeHandle), fromServer, TextWriter.Null, manifest)
        {
            Delay = TimeSpan.FromMilliseconds(20), Code = code
        };
        serving = server.RunAsync();
        reading = Task.Run(ReadAsync);
    }

    public async Task StartAsync()
    {
        await RequestAsync("initialize", new { });
        await NotifyAsync("initialized", new { });
    }

    /// <summary>The result of a request. A response with an error fails the test, unless <paramref name="error"/> is set.</summary>
    public async Task<JsonNode?> RequestAsync(string method, object? parameters, bool error = false)
    {
        var id = Interlocked.Increment(ref next);
        var answer = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (pending) pending[id] = answer;
        await WriteAsync(new { jsonrpc = "2.0", id, method, @params = parameters });
        var response = await answer.Task.WaitAsync(TimeSpan.FromSeconds(60));
        if (error) return response["error"];
        Assert.IsNull(response["error"], $"{method}: {response["error"]}");
        return response["result"];
    }

    public Task NotifyAsync(string method, object? parameters) => WriteAsync(new { jsonrpc = "2.0", method, @params = parameters });

    /// <summary>The first notification, already received or still to come, that matches.</summary>
    public async Task<JsonNode> WaitAsync(string method, Func<JsonNode, bool>? match = null)
    {
        bool Matches(JsonObject message) => message["method"]!.GetValue<string>() == method && (match == null || match(message["params"]!));
        var found = seen.FirstOrDefault(Matches);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        while (found == null)
        {
            var message = await notifications.Reader.ReadAsync(timeout.Token);
            seen.Add(message);
            if (Matches(message)) found = message;
        }
        seen.Remove(found);
        return found["params"]!;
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
                TaskCompletionSource<JsonObject> answer;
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

/// <summary>
/// N7: rac design serve gives an editor the views of the designs, derived as rac design derive derives them, from the
/// unsaved text too; the trace of a requirement to the code and the tests, and back; and renames as proposals that the
/// editor applies.
/// </summary>
[TestClass]
public sealed class DesignServerTests
{
    private const string SystemFile = Fixtures.SagaSystem;

    private static string Uri(SagaCopy copy, string path) => new Uri(Path.Combine(copy.Root, path)).AbsoluteUri;

    // VS Code writes the colon of a drive as %3A: the server must read that too.
    private static string Escaped(SagaCopy copy, string path) => System.Text.RegularExpressions.Regex.Replace(Uri(copy, path), "^file:///([A-Za-z]):", "file:///$1%3A");

    private static string[] Names(JsonNode views) => [.. views["views"]!.AsArray().Select(view => view!["name"]!.GetValue<string>())];

    private static string View(JsonNode views, string name) => views["views"]!.AsArray().Single(view => view!["name"]!.GetValue<string>() == name)!["text"]!.GetValue<string>();

    [TestMethod]
    public async Task TheViewsAreThoseOfTheDerivation()
    {
        using var copy = new SagaCopy();
        await using var client = new DesignClient(copy.Manifest);
        await client.StartAsync();
        var views = (await client.RequestAsync("design/views", null))!;
        Assert.AreEqual("ready", views["state"]!.GetValue<string>());
        var expected = DesignServer.Views(Fixtures.SagaDesigns());
        CollectionAssert.AreEqual(expected.Select(view => view.Name).ToArray(), Names(views));
        foreach (var view in expected) Assert.AreEqual(view.Text, View(views, view.Name), view.Name);
        Assert.AreEqual("states", views["views"]!.AsArray().Single(view => view!["name"]!.GetValue<string>() == "Orders.PaymentRetry.states")!["kind"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task TheGraphOfAViewHasTheBoxesAndTheEdgesOfItsMermaidText()
    {
        var views = DesignServer.Views(Fixtures.SagaDesigns());
        Assert.IsTrue(views.Where(view => view.Kind == "sequence").All(view => view.Graph == null));
        foreach (var view in views.Where(view => view.Kind != "sequence"))
        {
            var graph = view.Graph ?? throw new AssertFailedException($"{view.Name} has no graph.");
            var lines = view.Text.Split('\n');
            int Count(params string[] arrows) => lines.Count(line => arrows.Any(arrow => line.Contains(arrow, StringComparison.Ordinal)));
            var (boxes, edges) = view.Kind switch
            {
                "components" => (graph.Nodes.Count(node => node.Kind == "component"), Count("-->|")),
                "classes" => (graph.Nodes.Count(node => node.Kind != "imported"), Count(" <|-- ", " <.. ", " <|.. ")),
                _ => (graph.Nodes.Count(node => node.Kind == "state"), Count(" --> "))
            };
            Assert.AreEqual(view.Kind switch { "components" => Count("        "), "classes" => Count("    class "), _ => Count("    state ") }, boxes, view.Name);
            Assert.AreEqual(edges, graph.Edges.Count, view.Name);
            // Every edge joins two boxes of the graph, and every named box is named in the text.
            var ids = graph.Nodes.Select(node => node.Id).ToHashSet(StringComparer.Ordinal);
            Assert.IsTrue(graph.Edges.All(edge => ids.Contains(edge.Source) && ids.Contains(edge.Target)), view.Name);
            Assert.IsTrue(graph.Nodes.All(node => node.Parent == null || ids.Contains(node.Parent)), view.Name);
            foreach (var node in graph.Nodes.Where(node => node.Name.Length > 0)) StringAssert.Contains(view.Text, node.Name, view.Name);
        }
        var states = views.Single(view => view.Name == "Orders.PaymentRetry.states").Graph!;
        Assert.IsTrue(states.Nodes.Any(node => node is { Name: "retrying", Kind: "state" } && node.Id.EndsWith(".payment-retry-retrying", StringComparison.Ordinal)), string.Join(", ", states.Nodes));
        Assert.IsTrue(states.Nodes.Any(node => node.Kind == "initial"));

        using var copy = new SagaCopy();
        await using var client = new DesignClient(copy.Manifest);
        await client.StartAsync();
        var served = (await client.RequestAsync("design/views", null))!["views"]!.AsArray().Single(view => view!["name"]!.GetValue<string>() == "Orders.PaymentRetry.states")!;
        Assert.AreEqual(states.Edges.Count, served["graph"]!["edges"]!.AsArray().Count);
        Assert.AreEqual("retrying", served["graph"]!["nodes"]!.AsArray().Single(node => node!["id"]!.GetValue<string>().EndsWith(".payment-retry-retrying", StringComparison.Ordinal))!["name"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task AnUnsavedBufferIsDerivedInMemoryAndNothingIsWritten()
    {
        using var copy = new SagaCopy();
        var before = copy.Snapshot();
        await using var client = new DesignClient(copy.Manifest);
        await client.StartAsync();
        await client.WaitAsync("design/changed");

        // The editor holds a new name of a state: the views follow it, and the file keeps its bytes.
        var text = Fixtures.SagaText(SystemFile).ReplaceOnce("state retrying {", "state waiting {").Replace("then retrying", "then waiting").Replace("first retrying", "first waiting");
        await client.NotifyAsync("textDocument/didOpen", new { textDocument = new { uri = Escaped(copy, SystemFile), languageId = "sysml", version = 1, text } });
        var changed = await client.WaitAsync("design/changed", view => view["state"]!.GetValue<string>() == "ready" && View(view, "Orders.PaymentRetry.states").Contains("\"waiting\"", StringComparison.Ordinal));
        Assert.IsFalse(changed["stale"]!.GetValue<bool>());

        // A text that cannot be read keeps the last views, says that they are stale, and puts the error on its line.
        var broken = text.ReplaceOnce("state charging {", "state charging {{");
        await client.NotifyAsync("textDocument/didChange", new { textDocument = new { uri = Uri(copy, SystemFile), version = 2 }, contentChanges = new[] { new { text = broken } } });
        var invalid = await client.WaitAsync("design/changed", view => view["state"]!.GetValue<string>() == "invalid");
        Assert.IsTrue(invalid["stale"]!.GetValue<bool>());
        StringAssert.Contains(View(invalid, "Orders.PaymentRetry.states"), "\"waiting\"");
        var published = await client.WaitAsync("textDocument/publishDiagnostics", diagnostics => diagnostics["diagnostics"]!.AsArray().Count > 0);
        Assert.AreEqual(Uri(copy, SystemFile), published["uri"]!.GetValue<string>());
        Assert.AreEqual(1, published["diagnostics"]![0]!["severity"]!.GetValue<int>());

        // Closed without saving: the file on disk is the system again, and its diagnostics are cleared.
        await client.NotifyAsync("textDocument/didClose", new { textDocument = new { uri = Uri(copy, SystemFile) } });
        var back = await client.WaitAsync("design/changed", view => view["state"]!.GetValue<string>() == "ready" && View(view, "Orders.PaymentRetry.states").Contains("\"retrying\"", StringComparison.Ordinal));
        Assert.IsFalse(back["stale"]!.GetValue<bool>());
        await client.WaitAsync("textDocument/publishDiagnostics", diagnostics => diagnostics["diagnostics"]!.AsArray().Count == 0);
        SagaCopy.AssertSame(before, copy.Snapshot());
    }

    [TestMethod]
    public async Task ARequirementIsTracedToItsDesignItsCodeAndItsTests()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        // What rac design generate writes for Orders in C#: the operation throws with its ID, and the test fails with the one of its verification case.
        Directory.CreateDirectory(Path.Combine(copy.Root, "Orders.CSharp", "Orders.CSharp"));
        Directory.CreateDirectory(Path.Combine(copy.Root, "Orders.CSharp", "Orders.Tests"));
        Directory.CreateDirectory(Path.Combine(copy.Root, "Orders.CSharp", "Orders.CSharp", "bin"));
        File.WriteAllText(Path.Combine(copy.Root, "Orders.CSharp", "Orders.CSharp", "OrderCoordinator.cs"), "public sealed class OrderCoordinator\n{\n    public void Handle() => throw new NotImplementedException(\"SAGA:OP-HANDLE\");\n}\n");
        File.WriteAllText(Path.Combine(copy.Root, "Orders.CSharp", "Orders.Tests", "AC_RETRY_001.cs"), "// SAGA:AC-RETRY-001\npublic sealed class AC_RETRY_001 { }\n");
        File.WriteAllText(Path.Combine(copy.Root, "Orders.CSharp", "Orders.CSharp", "bin", "Copy.cs"), "// SAGA:OP-HANDLE\n");
        // Another product's folder, and an ID that only begins like the one that is traced.
        Directory.CreateDirectory(Path.Combine(copy.Root, "Elsewhere.CSharp"));
        File.WriteAllText(Path.Combine(copy.Root, "Elsewhere.CSharp", "Other.cs"), "// SAGA:OP-HANDLE\n");
        File.WriteAllText(Path.Combine(copy.Root, "Orders.CSharp", "Orders.Tests", "Longer.cs"), "// SAGA:AC-RETRY-0011\n");

        await using var client = new DesignClient(copy.Manifest);
        await client.StartAsync();
        var trace = (await client.RequestAsync("design/trace", new { id = "SAGA:REQ-006" }))!;
        Assert.AreEqual("Where payment retry is enabled, the system shall retry once before treating rejection as final.", trace["requirement"]!["text"]!.GetValue<string>());
        Assert.AreEqual(Uri(copy, SystemFile), trace["requirement"]!["location"]!["uri"]!.GetValue<string>());

        var satisfier = trace["satisfiedBy"]![0]!;
        Assert.AreEqual("action-handle-payment-rejection", satisfier["id"]!.GetValue<string>());
        var line = Fixtures.SagaText(SystemFile).Split('\n').ToList().FindIndex(text => text.Contains("action handlePaymentRejection :", StringComparison.Ordinal));
        Assert.AreEqual(line, satisfier["location"]!["range"]!["start"]!["line"]!.GetValue<int>());

        // The operation of the derived design, at its line in .rac/models/Orders.uml.
        var realization = trace["realizations"]![0]!;
        Assert.AreEqual("SAGA:OP-HANDLE", realization["operation"]!.GetValue<string>());
        var design = File.ReadAllLines(Path.Combine(copy.Root, ".rac", "models", "Orders.uml")).ToList().FindIndex(text => text.Contains("xmi:id=\"orders.operation.action-handle-payment-rejection\"", StringComparison.Ordinal));
        Assert.AreEqual(design, realization["location"]!["range"]!["start"]!["line"]!.GetValue<int>());

        CollectionAssert.AreEqual(new[] { "Orders.CSharp/Orders.CSharp/OrderCoordinator.cs" }, trace["code"]!.AsArray().Select(hit => hit!["file"]!.GetValue<string>()).ToArray());
        Assert.AreEqual(2, trace["code"]![0]!["location"]!["range"]!["start"]!["line"]!.GetValue<int>());
        CollectionAssert.AreEqual(new[] { "Orders.CSharp/Orders.Tests/AC_RETRY_001.cs" }, trace["tests"]!.AsArray().Select(hit => hit!["file"]!.GetValue<string>()).ToArray());

        // Both verification cases, the scenario of the first one and the interaction that draws it.
        CollectionAssert.AreEqual(new[] { "SAGA:AC-RETRY-001", "SAGA:AC-RETRY-002" }, trace["verifications"]!.AsArray().Select(verification => verification!["id"]!.GetValue<string>()).ToArray());
        var first = trace["verifications"]![0]!;
        Assert.AreEqual(3, first["scenario"]!.AsArray().Count);
        Assert.IsNotNull(first["interactions"]![0]!["location"]);

        // A verification case leads to the same trace; something that is neither is refused.
        var again = (await client.RequestAsync("design/trace", new { id = "SAGA:AC-RETRY-002" }))!;
        Assert.AreEqual("SAGA:REQ-006", again["requirement"]!["id"]!.GetValue<string>());
        Assert.IsNotNull(await client.RequestAsync("design/trace", new { id = "part-orders" }, error: true));
    }

    [TestMethod]
    public async Task APlaceLeadsToItsTraceAndAnIdLeadsBack()
    {
        using var copy = new SagaCopy();
        await using var client = new DesignClient(copy.Manifest);
        await client.StartAsync();
        var lines = Fixtures.SagaText(SystemFile).Split('\n');
        var line = Array.FindIndex(lines, text => text.Contains("message retry of RequestPayment", StringComparison.Ordinal));

        // A message of a scenario: the element under the cursor, the requirement that its verification case verifies.
        var at = (await client.RequestAsync("design/at", new { textDocument = new { uri = Uri(copy, SystemFile) }, position = new { line, character = lines[line].IndexOf("retry", StringComparison.Ordinal) } }))!;
        Assert.AreEqual("retry-only-once-retry", at["element"]!["identity"]!.GetValue<string>());
        Assert.AreEqual("message", at["element"]!["keyword"]!.GetValue<string>());
        CollectionAssert.AreEqual(new[] { "SAGA:REQ-006" }, at["requirements"]!.AsArray().Select(id => id!.GetValue<string>()).ToArray());
        CollectionAssert.AreEqual(new[] { "Orders.uml#orders.scenario.SAGA.AC-RETRY-001.message.retry-only-once-retry" }, at["design"]!.AsArray().Select(design => design!["target"]!.GetValue<string>()).ToArray());

        // Back from the code: the operation that a method throws with, and the xmi:id of a derived element.
        var action = (await client.RequestAsync("design/locate", new { id = "SAGA:OP-HANDLE" }))!;
        Assert.AreEqual("action-handle-payment-rejection", action["identity"]!.GetValue<string>());
        var part = (await client.RequestAsync("design/locate", new { id = "orders.component.part-orders" }))!;
        Assert.AreEqual(("part-orders", "part"), (part["identity"]!.GetValue<string>(), part["keyword"]!.GetValue<string>()));
        Assert.IsNull(await client.RequestAsync("design/locate", new { id = "SAGA:NOTHING" }));
    }

    [TestMethod]
    public async Task ARenameIsAProposalThatTheEditorAppliesAsOneEdit()
    {
        using var copy = new SagaCopy();
        var before = copy.Snapshot();
        await using var client = new DesignClient(copy.Manifest);
        await client.StartAsync();

        var proposal = (await client.RequestAsync("design/rename", new { id = "payment-retry-retrying", name = "waiting" }))!;
        Assert.AreEqual("Rename retrying to waiting", proposal["title"]!.GetValue<string>());
        // The declaration and the two transitions that name it, in one file.
        var edits = proposal["edit"]!["changes"]!.AsObject();
        Assert.AreEqual(Uri(copy, SystemFile), edits.Single().Key);
        Assert.AreEqual(3, edits.Single().Value!.AsArray().Count);
        Assert.IsTrue(edits.Single().Value!.AsArray().All(edit => edit!["newText"]!.GetValue<string>() == "waiting"));
        CollectionAssert.Contains(proposal["changes"]!.AsArray().Select(change => change!.GetValue<string>()).ToArray(),
            "changed State Orders.uml#orders.machine.part-orders.order-coordinator-retry.state.payment-retry-retrying: name retrying -> waiting");
        Assert.AreEqual(0, proposal["diagnostics"]!.AsArray().Count);
        SagaCopy.AssertSame(before, copy.Snapshot());

        // The editor confirms the token, then applies the edit to its buffer: the proposal is no longer current.
        var token = proposal["token"]!.GetValue<string>();
        Assert.IsTrue((await client.RequestAsync("design/confirm", new { token }))!["current"]!.GetValue<bool>());
        var text = Fixtures.SagaText(SystemFile);
        var lines = text.Split('\n');
        foreach (var edit in edits.Single().Value!.AsArray().OrderByDescending(edit => edit!["range"]!["start"]!["line"]!.GetValue<int>()))
        {
            var (line, start, end) = (edit!["range"]!["start"]!["line"]!.GetValue<int>(), edit["range"]!["start"]!["character"]!.GetValue<int>(), edit["range"]!["end"]!["character"]!.GetValue<int>());
            Assert.AreEqual("retrying", lines[line][start..end]);
            lines[line] = lines[line][..start] + "waiting" + lines[line][end..];
        }
        await client.NotifyAsync("textDocument/didOpen", new { textDocument = new { uri = Uri(copy, SystemFile), languageId = "sysml", version = 1, text = string.Join('\n', lines) } });
        await client.WaitAsync("design/changed", view => View(view, "Orders.PaymentRetry.states").Contains("\"waiting\"", StringComparison.Ordinal));
        var stale = (await client.RequestAsync("design/confirm", new { token }))!;
        Assert.IsFalse(stale["current"]!.GetValue<bool>());
        StringAssert.Contains(stale["reason"]!.GetValue<string>(), "changed");

        // A name that code cannot be made from is refused, with the reason.
        var refused = (await client.RequestAsync("design/rename", new { id = "payment-retry-charging", name = "two words" }, error: true))!;
        StringAssert.Contains(refused["message"]!.GetValue<string>(), "cannot be a name of SysML");
    }

    [TestMethod]
    public async Task ANewTypeOrMultiplicityOfAFeatureIsAProposalAsARenameIs()
    {
        using var copy = new SagaCopy();
        var before = copy.Snapshot();
        await using var client = new DesignClient(copy.Manifest);
        await client.StartAsync();
        const string messages = "models/system/SagaMessages.sysml";
        var lines = Fixtures.SagaText(messages).Split('\n');
        var line = Array.FindIndex(lines, text => text.Contains("attribute attempt : Integer {", StringComparison.Ordinal));

        // The type is replaced where it is written, and the designs show the new type.
        var retype = (await client.RequestAsync("design/retype", new { id = "request-payment-attempt", type = "String" }))!;
        Assert.AreEqual("Type attempt by String", retype["title"]!.GetValue<string>());
        var edit = retype["edit"]!["changes"]![Uri(copy, messages)]!.AsArray().Single()!;
        Assert.AreEqual("String", edit["newText"]!.GetValue<string>());
        Assert.AreEqual(line, edit["range"]!["start"]!["line"]!.GetValue<int>());
        Assert.AreEqual("Integer", lines[line][edit["range"]!["start"]!["character"]!.GetValue<int>()..edit["range"]!["end"]!["character"]!.GetValue<int>()]);
        var changes = retype["changes"]!.AsArray().Select(change => change!.GetValue<string>()).ToArray();
        Assert.IsTrue(changes.Any(change => change.Contains("request-payment-attempt", StringComparison.Ordinal) && change.Contains("type", StringComparison.Ordinal)), string.Join("\n", changes));
        Assert.AreEqual(0, retype["diagnostics"]!.AsArray().Count);
        Assert.IsTrue((await client.RequestAsync("design/confirm", new { token = retype["token"]!.GetValue<string>() }))!["current"]!.GetValue<bool>());

        // A feature written without a multiplicity takes one after its type; 0..1 is written with its brackets.
        var bound = (await client.RequestAsync("design/multiplicity", new { id = "request-payment-attempt", multiplicity = "0..1" }))!;
        Assert.AreEqual("Give attempt the multiplicity [0..1]", bound["title"]!.GetValue<string>());
        edit = bound["edit"]!["changes"]![Uri(copy, messages)]!.AsArray().Single()!;
        Assert.AreEqual(" [0..1]", edit["newText"]!.GetValue<string>());
        var at = edit["range"]!["start"]!["character"]!.GetValue<int>();
        Assert.AreEqual(at, edit["range"]!["end"]!["character"]!.GetValue<int>());
        Assert.AreEqual("attribute attempt : Integer", lines[line][..at].Trim());
        Assert.IsTrue(bound["changes"]!.AsArray().Any(change => change!.GetValue<string>().Contains("request-payment-attempt", StringComparison.Ordinal)));
        SagaCopy.AssertSame(before, copy.Snapshot());

        // What cannot be written is refused with the reason.
        StringAssert.Contains((await client.RequestAsync("design/multiplicity", new { id = "request-payment-attempt", multiplicity = "2..1" }, error: true))!["message"]!.GetValue<string>(), "below its lower bound");
        StringAssert.Contains((await client.RequestAsync("design/multiplicity", new { id = "request-payment-attempt", multiplicity = "some" }, error: true))!["message"]!.GetValue<string>(), "not a multiplicity");
        StringAssert.Contains((await client.RequestAsync("design/retype", new { id = "request-payment-attempt", type = "two words" }, error: true))!["message"]!.GetValue<string>(), "not the name of a definition");
        StringAssert.Contains((await client.RequestAsync("design/retype", new { id = "payment-retry-retrying", type = "String" }, error: true))!["message"]!.GetValue<string>(), "without a type");
    }
}
