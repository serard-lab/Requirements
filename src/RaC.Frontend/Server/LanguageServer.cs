using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using RaC.Frontend.Edits;

namespace RaC.Frontend.Server;

/// <summary>
/// rac lsp: the specifications of a workspace as their sources declare them, read again a moment after each change,
/// including unsaved text, and the edits that the diagram asks for. It writes no file: the editor applies the edits.
/// </summary>
public sealed partial class LanguageServer
{
    private readonly JsonRpc rpc;
    private readonly TextWriter log;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly IndexCache cache = new();
    // The text that the editor holds for each open file, by full path, and the version it gave.
    private readonly Dictionary<string, (string Text, int Version)> open = new(PathComparer);
    private readonly HashSet<string> unknown = new(PathComparer);
    private readonly HashSet<string> diagnosed = new(PathComparer);
    private readonly TaskCompletionSource<bool> exited = new();
    private CancellationTokenSource? pending;
    private Task loading = Task.CompletedTask;
    private string root;
    private string configuration;
    private string framework;
    private readonly bool build;
    private ManifestWorkspace? workspace;
    private StaticModel? model;
    // The solution that the model was read from: edits are computed on it.
    private Solution? readSolution;
    private int version;
    private string state = "loading";
    private string? message;

    public static StringComparer PathComparer { get; } = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>How long after the last change the specifications are read again.</summary>
    public TimeSpan Delay { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <param name="build">Whether the server may build the workspace when a manifest is missing or older than its project.</param>
    public LanguageServer(Stream input, Stream output, TextWriter log, string root, string configuration, string framework, bool build = true)
    {
        this.log = log;
        this.root = Path.GetFullPath(root);
        this.configuration = configuration;
        this.framework = framework;
        this.build = build;
        rpc = new JsonRpc(input, output, log);
        rpc.OnRequest("initialize", Initialize);
        rpc.OnNotification("initialized", (_, _) => { loading = Task.Run(LoadAsync); return Task.CompletedTask; });
        rpc.OnRequest("shutdown", (_, _) => Task.FromResult<object?>(null));
        rpc.OnNotification("exit", (_, _) => { exited.TrySetResult(true); return Task.CompletedTask; });
        rpc.OnNotification("textDocument/didOpen", DidOpen);
        rpc.OnNotification("textDocument/didChange", DidChange);
        rpc.OnNotification("textDocument/didClose", DidClose);
        rpc.OnNotification("workspace/didChangeWatchedFiles", DidChangeWatchedFiles);
        rpc.OnRequest("rac/graph", (_, _) => Task.FromResult<object?>(Graph()));
        // Measure the server itself, even when the editor only sees the container launcher.
        rpc.OnRequest("rac/memory", (_, _) => Task.FromResult<object?>(new { workingSetBytes = Environment.WorkingSet }));
        rpc.OnRequest("rac/at", At);
        rpc.OnRequest("rac/edit", EditAsync);
        rpc.OnRequest("textDocument/codeAction", CodeActionsAsync);
    }

    /// <summary>Serves until the client sends exit or closes the input.</summary>
    public async Task RunAsync(CancellationToken cancel = default)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var reading = rpc.RunAsync(stop.Token);
        await Task.WhenAny(reading, exited.Task);
        stop.Cancel();
        try { await reading; } catch (OperationCanceledException) { }
        workspace?.Dispose();
    }

    /// <summary>Waits until the workspace is loaded and read: for tests.</summary>
    public Task Loaded => loading;

    private Task<object?> Initialize(JsonNode? parameters, CancellationToken cancel)
    {
        var options = parameters?["initializationOptions"];
        if (options?["framework"]?.GetValue<string>() is { Length: > 0 } chosen) framework = chosen;
        if (options?["configuration"]?.GetValue<string>() is { Length: > 0 } config) configuration = config;
        return Task.FromResult<object?>(new
        {
            capabilities = new
            {
                textDocumentSync = new { openClose = true, change = 1 },
                codeActionProvider = new { codeActionKinds = new[] { "quickfix" } }
            },
            serverInfo = new { name = "rac", version = typeof(LanguageServer).Assembly.GetName().Version?.ToString() }
        });
    }

    // Builds when needed, loads every manifest of the framework, applies the open files and reads the specifications.
    private async Task LoadAsync()
    {
        await gate.WaitAsync();
        try
        {
            state = "loading";
            message = null;
            var manifests = Specifications();
            var outdated = manifests.Count == 0 || Projects.Any(project => !manifests.Any(m => PathComparer.Equals(m.ProjectFile, project))) ||
                manifests.Any(m => m.ProjectFile is { } project && File.Exists(project) && File.GetLastWriteTimeUtc(project) > File.GetLastWriteTimeUtc(m.File));
            if (outdated && build)
            {
                state = "building";
                await PublishAsync();
                await BuildAsync();
                manifests = Specifications();
            }
            if (manifests.Count == 0)
                throw new InvalidDataException($"No specification project was built for {configuration} {framework}. Build the workspace first.");
            var clock = Stopwatch.StartNew();
            workspace?.Dispose();
            workspace = ManifestWorkspace.Load(root, manifests, verify: false);
            Remember(manifests);
            log.WriteLine($"Loaded {manifests.Count} projects of the {configuration} {framework} build in {clock.Elapsed.TotalSeconds:0.0} s: " +
                $"{string.Join(", ", manifests.Select(m => m.Name))}." + (RebuildOnChange ? " A saved change builds its projects again." : ""));
            cache.Trees.Clear();
            ApplyOpen();
            clock.Restart();
            await ReadAsync(CancellationToken.None);
            log.WriteLine($"Read the specifications in {clock.Elapsed.TotalSeconds:0.0} s: {model!.Sites.Count} sites, {model.Diagnostics.Count} diagnostics.");
            state = "ready";
            // A file that changed while the workspace loaded is read again.
            ApplyOpen();
            if (workspace.Solution != readSolution) Schedule();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException)
        {
            state = "failed";
            message = error.Message;
            log.WriteLine(error);
        }
        finally { gate.Release(); }
        await PublishAsync();
    }

    // Only the framework that the server reads: RacFramework leaves a project that does not target it, such as a
    // netstandard2.0 source generator, with its own (Directory.Build.targets).
    private async Task BuildAsync()
    {
        await builds.WaitAsync();
        try
        {
            var targets = Targets();
            log.WriteLine($"Building {string.Join(", ", targets.Select(Path.GetFileNameWithoutExtension))} for {framework}: a project is newer than its manifest, or was not built.");
            var clock = Stopwatch.StartNew();
            foreach (var target in targets)
            {
                var code = await RunDotnetAsync(["build", target, "-c", configuration, $"-p:RacFramework={framework}", "--nologo", "-v", "quiet"]);
                if (code != 0) throw new InvalidOperationException($"The build of {Path.GetFileNameWithoutExtension(target)} failed with exit code {code}. See the RaC output.");
            }
            log.WriteLine($"Built in {clock.Elapsed.TotalSeconds:0.0} s.");
        }
        finally { builds.Release(); }
    }

    private async Task ReadAsync(CancellationToken cancel)
    {
        var solution = workspace!.Solution;
        model = await StaticReader.ReadAsync(workspace, requireNoErrors: false, cache, cancel);
        readSolution = solution;
        version++;
    }

    private void ApplyOpen()
    {
        KeyValuePair<string, (string Text, int Version)>[] held;
        lock (open) held = open.ToArray();
        foreach (var (path, (text, _)) in held) Apply(path, text);
    }

    // A change is read again after a short delay, and a newer change cancels a read that has not started.
    private void Schedule()
    {
        pending?.Cancel();
        var cancel = (pending = new CancellationTokenSource()).Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(Delay, cancel);
                await loading;
                await gate.WaitAsync(cancel);
                try
                {
                    if (workspace == null || state != "ready") return;
                    await ReadAsync(cancel);
                }
                finally { gate.Release(); }
                await PublishAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { log.WriteLine(error); }
        });
    }

    private void Reload()
    {
        pending?.Cancel();
        loading = loading.ContinueWith(_ => LoadAsync()).Unwrap();
    }

    private object Graph()
    {
        var current = model;
        return new
        {
            version, state, message, framework, configuration,
            nodes = current?.Graph.Nodes.OrderBy(n => n.Id, StringComparer.Ordinal).Select(n => new { n.Id, n.Kind, n.Name }) ?? [],
            edges = current == null ? [] : current.Graph.Nodes.SelectMany(n => current.Graph.Out(n.Id)),
            sites = current?.Sites ?? [],
            digests = current?.Digests ?? [],
            diagnostics = current?.Diagnostics ?? [],
            rules = EditRules.All
        };
    }

    private async Task PublishAsync()
    {
        await rpc.NotifyAsync("rac/graphChanged", Graph());
        var byFile = (model?.Diagnostics ?? []).Where(d => d.File.Length > 0).GroupBy(d => d.File, PathComparer).ToDictionary(g => g.Key, g => g.ToArray(), PathComparer);
        foreach (var file in diagnosed.Except(byFile.Keys, PathComparer).ToArray())
            await rpc.NotifyAsync("textDocument/publishDiagnostics", new { uri = UriOf(file), diagnostics = Array.Empty<object>() });
        diagnosed.Clear();
        foreach (var (file, found) in byFile)
        {
            diagnosed.Add(file);
            await rpc.NotifyAsync("textDocument/publishDiagnostics", new
            {
                uri = UriOf(file),
                diagnostics = found.Select(d => new
                {
                    range = new { start = new { line = d.Line, character = d.Column }, end = new { line = d.Line, character = d.Column + d.Length } },
                    severity = d.Id == "RAC307" ? 2 : 1, code = d.Id, source = "RaC", message = d.Message
                })
            });
        }
    }

    private Task DidOpen(JsonNode? parameters, CancellationToken cancel)
    {
        var document = parameters!["textDocument"]!;
        var path = PathOf(document["uri"]!.GetValue<string>());
        var text = document["text"]!.GetValue<string>();
        lock (open) open[path] = (text, document["version"]?.GetValue<int>() ?? 0);
        return ChangeAsync(path, text);
    }

    private Task DidChange(JsonNode? parameters, CancellationToken cancel)
    {
        var path = PathOf(parameters!["textDocument"]!["uri"]!.GetValue<string>());
        var text = parameters["contentChanges"]!.AsArray().Last()!["text"]!.GetValue<string>();
        lock (open) open[path] = (text, parameters["textDocument"]!["version"]?.GetValue<int>() ?? 0);
        return ChangeAsync(path, text);
    }

    private Task DidClose(JsonNode? parameters, CancellationToken cancel)
    {
        var path = PathOf(parameters!["textDocument"]!["uri"]!.GetValue<string>());
        lock (open) open.Remove(path);
        return File.Exists(path) ? ChangeAsync(path, File.ReadAllText(path)) : Task.CompletedTask;
    }

    // The editor's file watcher: a build wrote a manifest, or a source, a project file or a Directory.* file changed.
    private async Task DidChangeWatchedFiles(JsonNode? parameters, CancellationToken cancel)
    {
        foreach (var change in parameters?["changes"]?.AsArray() ?? [])
        {
            var path = PathOf(change!["uri"]!.GetValue<string>());
            var name = Path.GetFileName(path);
            // A build, the server's own or another, such as the checks on the host: read again only if it says something new.
            if (name == Manifest.FileName)
            {
                ScheduleManifestCheck();
                continue;
            }
            if (ManifestChanges.IsBuildOutput(root, path)) continue;
            var project = name.EndsWith("proj", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Directory.", StringComparison.OrdinalIgnoreCase);
            if (RebuildOnChange && (project || name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))) QueueRebuild(path);
            else if (project)
            {
                Reload();
                return;
            }
            bool held;
            lock (open) held = open.ContainsKey(path);
            if (!held && path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                await ChangeAsync(path, await File.ReadAllTextAsync(path, cancel));
        }
    }

    private async Task ChangeAsync(string path, string text)
    {
        if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) return;
        // While the workspace loads, the text waits in the open files, which the load applies.
        if (state != "ready") return;
        await gate.WaitAsync();
        bool known;
        try { known = workspace == null || Apply(path, text); }
        finally { gate.Release(); }
        if (known) Schedule();
        // Saved, a new file builds its project again, which adds it.
        else if (unknown.Add(path) && IsUnder(path))
        {
            if (RebuildOnChange) log.WriteLine($"{Relative(path)} is in no build yet: RaC reads it once its project is built again, after it is saved.");
            else await rpc.NotifyAsync("window/showMessage", new { type = 3, message = $"Build once so that RaC reads {Relative(path)}." });
        }
    }

    // Puts the text into every project that compiles the file. False when no project does.
    private bool Apply(string path, string text)
    {
        var ids = Documents(path);
        if (ids.Count == 0) return false;
        var solution = workspace!.Solution;
        var source = SourceText.From(text);
        foreach (var id in ids)
            if (!solution.GetDocument(id)!.TryGetText(out var current) || !current.ContentEquals(source))
                solution = solution.WithDocumentText(id, source);
        if (solution != workspace.Solution && !workspace.Workspace.TryApplyChanges(solution))
            throw new InvalidOperationException("The workspace refused a change.");
        return true;
    }

    private List<DocumentId> Documents(string path)
    {
        var full = Path.GetFullPath(path);
        return workspace!.Solution.Projects.SelectMany(p => p.Documents)
            .Where(d => d.FilePath != null && PathComparer.Equals(Path.GetFullPath(d.FilePath), full)).Select(d => d.Id).ToList();
    }

    // { file, line, character } with a path relative to the root, or { uri, line, character }.
    private Task<object?> At(JsonNode? parameters, CancellationToken cancel)
    {
        var file = parameters?["file"]?.GetValue<string>() ?? Relative(PathOf(parameters!["uri"]!.GetValue<string>()));
        var line = parameters!["line"]!.GetValue<int>();
        var character = parameters["character"]!.GetValue<int>();
        var site = model?.Sites.FirstOrDefault(s => s.File == file && s.Line == line && character >= s.Column && character < s.Column + s.Length);
        return Task.FromResult<object?>(site?.Id);
    }

    private bool IsUnder(string path) => !Relative(path).StartsWith("../", StringComparison.Ordinal);

    private string Relative(string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    private string Full(string relative) => Path.GetFullPath(Path.Combine(root, relative));

    private string UriOf(string relative) => new Uri(Full(relative)).AbsoluteUri;

    private static string PathOf(string uri) => Path.GetFullPath(new Uri(uri).LocalPath);
}
