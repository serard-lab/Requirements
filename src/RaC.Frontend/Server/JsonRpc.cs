using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RaC.Frontend.Server;

/// <summary>An error that the client receives as the response to its request.</summary>
public sealed class RpcException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
    public const int InvalidParams = -32602, MethodNotFound = -32601, ContentModified = -32801, RequestFailed = -32803;
}

/// <summary>
/// The base protocol of the Language Server Protocol: JSON-RPC messages, each after a Content-Length header, over a pair
/// of streams. Requests and notifications are handled one at a time, in their order of arrival.
/// </summary>
public sealed class JsonRpc(Stream input, Stream output, TextWriter log)
{
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly SemaphoreSlim writing = new(1, 1);
    private readonly Dictionary<string, Func<JsonNode?, CancellationToken, Task<object?>>> requests = [];
    private readonly Dictionary<string, Func<JsonNode?, CancellationToken, Task>> notifications = [];

    public void OnRequest(string method, Func<JsonNode?, CancellationToken, Task<object?>> handler) => requests[method] = handler;

    public void OnNotification(string method, Func<JsonNode?, CancellationToken, Task> handler) => notifications[method] = handler;

    public Task NotifyAsync(string method, object? parameters) =>
        WriteAsync(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method, ["params"] = JsonSerializer.SerializeToNode(parameters, Json) });

    /// <summary>Reads and handles messages until the input ends or <paramref name="cancel"/> is cancelled.</summary>
    public async Task RunAsync(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested && await ReadAsync(cancel) is { } message)
        {
            var method = message["method"]?.GetValue<string>();
            var id = message["id"]?.DeepClone();
            if (method == null) continue; // A response: this server sends no requests.
            var parameters = message["params"];
            if (id == null)
            {
                if (!notifications.TryGetValue(method, out var notified)) continue;
                try { await notified(parameters, cancel); }
                catch (Exception error) when (error is not OperationCanceledException) { log.WriteLine($"{method}: {error}"); }
                continue;
            }
            JsonObject response = new() { ["jsonrpc"] = "2.0", ["id"] = id };
            try
            {
                if (!requests.TryGetValue(method, out var handler)) throw new RpcException(RpcException.MethodNotFound, $"Unknown method {method}.");
                response["result"] = JsonSerializer.SerializeToNode(await handler(parameters, cancel), Json);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                var code = error is RpcException rpc ? rpc.Code : RpcException.RequestFailed;
                if (error is not RpcException) log.WriteLine($"{method}: {error}");
                response["error"] = new JsonObject { ["code"] = code, ["message"] = error.Message };
            }
            await WriteAsync(response);
        }
    }

    private async Task<JsonNode?> ReadAsync(CancellationToken cancel)
    {
        var length = -1;
        while (true)
        {
            var line = await ReadLineAsync(cancel);
            if (line == null) return null;
            if (line.Length == 0) break;
            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line[15..].Trim());
        }
        if (length < 0) throw new InvalidDataException("A message without Content-Length.");
        var body = new byte[length];
        await input.ReadExactlyAsync(body, cancel);
        return JsonNode.Parse(body);
    }

    private async Task<string?> ReadLineAsync(CancellationToken cancel)
    {
        var bytes = new List<byte>();
        var one = new byte[1];
        while (true)
        {
            if (await input.ReadAsync(one, cancel) == 0) return bytes.Count == 0 ? null : throw new EndOfStreamException();
            if (one[0] == '\n') return Encoding.ASCII.GetString(bytes.ToArray()).TrimEnd('\r');
            bytes.Add(one[0]);
        }
    }

    private async Task WriteAsync(JsonNode message)
    {
        var body = Encoding.UTF8.GetBytes(message.ToJsonString(Json));
        var header = Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n");
        await writing.WaitAsync();
        try
        {
            await output.WriteAsync(header);
            await output.WriteAsync(body);
            await output.FlushAsync();
        }
        finally { writing.Release(); }
    }
}
