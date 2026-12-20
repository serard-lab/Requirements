using System.Diagnostics;

namespace RaC.Frontend.Server;

/// <summary>
/// Builds again the projects that a change on disk affects, for the framework that the server reads, and loads the
/// workspace again only when a build changed what the manifests say. The editor reports the changes: its file watcher
/// receives the events of the host's file system, which a bind mount from Windows does not pass to the container.
/// </summary>
public sealed partial class LanguageServer
{
    private readonly SemaphoreSlim builds = new(1, 1);
    private readonly HashSet<string> changes = new(PathComparer);
    private bool restore;
    private CancellationTokenSource? waiting;
    private CancellationTokenSource? checking;
    private string? loadedShape;
    private IReadOnlyDictionary<string, DateTime> loadedAnalyzers = new Dictionary<string, DateTime>();

    /// <summary>
    /// Whether a saved change to a source, a project file or a Directory.* file builds again the projects that it
    /// affects. Leave it off where another build writes the same folders, such as the checks on the host.
    /// </summary>
    public bool RebuildOnChange { get; init; }

    /// <summary>How long after the last change the projects are built again.</summary>
    public TimeSpan RebuildDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The specification projects that the server builds and reads, with the projects that they reference, as full
    /// paths: those that the workspaces' records name and their test projects, such as Saga.Tests for Saga.Rac (rac lsp
    /// --project). Empty: every specification of the workspace's solution, which the server builds whole.
    /// </summary>
    public IReadOnlyList<string> Projects { get; init; } = [];

    /// <summary>Runs dotnet with these arguments in the root and returns its exit code. Tests replace it.</summary>
    public Func<IReadOnlyList<string>, Task<int>>? Dotnet { get; init; }

    // A change on disk: its projects are built again after a pause, with those of the changes that follow it.
    private void QueueRebuild(string path)
    {
        var name = Path.GetFileName(path);
        lock (changes)
        {
            changes.Add(path);
            // A project file or a Directory.* file can change the packages.
            restore |= !name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
            waiting?.Cancel();
            var cancel = (waiting = new CancellationTokenSource()).Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(RebuildDelay, cancel);
                    await RebuildAsync();
                }
                catch (OperationCanceledException) { }
                catch (Exception error) { log.WriteLine(error); }
            });
        }
    }

    private async Task RebuildAsync()
    {
        // The first load builds what it needs itself.
        await loading;
        await builds.WaitAsync();
        try
        {
            string[] changed;
            bool restoring;
            lock (changes)
            {
                changed = changes.ToArray();
                changes.Clear();
                restoring = restore;
                restore = false;
            }
            if (changed.Length == 0) return;
            var files = string.Join(", ", changed.Select(Relative).Order(StringComparer.Ordinal));
            var loaded = workspace?.Manifests.Values.ToArray() ?? [];
            var projects = changed.SelectMany(path => ManifestChanges.Projects(loaded, root, path)).Distinct(PathComparer).Order(PathComparer).ToList();
            if (projects.Count == 0)
            {
                log.WriteLine($"Changed on disk: {files}. No project that RaC reads compiles it: nothing to build.");
                return;
            }
            // A Directory.* file can change every project below it: one build of each specification, or of the solution, is
            // faster than one per project.
            var whole = changed.Any(path => Path.GetFileName(path).StartsWith("Directory.", StringComparison.OrdinalIgnoreCase));
            var targets = whole ? Targets() : projects;
            var names = targets.Select(Path.GetFileNameWithoutExtension).ToArray();
            log.WriteLine($"Changed on disk: {files}. Building {string.Join(", ", names)} for {framework}{(restoring ? ", with a restore" : "")}.");
            await rpc.NotifyAsync("rac/building", new { projects = names, failed = Array.Empty<string>(), changed = changed.Select(Relative).ToArray() });
            var failed = new List<string>();
            var clock = Stopwatch.StartNew();
            var seconds = 0.0;
            var reloaded = false;
            // The end is always notified, so that the editor stops showing the build.
            try
            {
                try
                {
                    foreach (var target in targets)
                    {
                        var name = Path.GetFileNameWithoutExtension(target);
                        int code;
                        try
                        {
                            code = await RunDotnetAsync(["build", target, "-c", configuration, $"-p:RacFramework={framework}",
                                .. restoring ? Array.Empty<string>() : ["--no-restore"], "--nologo", "-v", "quiet"]);
                        }
                        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                        {
                            log.WriteLine($"Cannot run dotnet to build {name}: {error.Message}");
                            code = -1;
                        }
                        if (code == 0) continue;
                        failed.Add(name);
                        log.WriteLine($"The build of {name} failed with exit code {code}: RaC keeps reading the last build. The errors are above.");
                    }
                }
                finally
                {
                    seconds = Math.Round(clock.Elapsed.TotalSeconds, 1);
                    var built = names.Except(failed).ToArray();
                    log.WriteLine((built.Length > 0 ? $"Built {string.Join(", ", built)}" : "Built nothing") +
                        (failed.Count > 0 ? $"; {string.Join(", ", failed)} failed" : "") + $", in {seconds:0.0} s.");
                }
                reloaded = await CheckManifestsAsync();
            }
            finally
            {
                await rpc.NotifyAsync("rac/building", new { projects = Array.Empty<string>(), failed, seconds, reloaded });
            }
        }
        finally { builds.Release(); }
    }

    // A build wrote manifests: the workspace is loaded again when they say something new. A rebuilt analyzer runs only
    // in a new process, because .NET keeps the assembly that it loaded from a path.
    private void ScheduleManifestCheck()
    {
        lock (changes)
        {
            checking?.Cancel();
            var cancel = (checking = new CancellationTokenSource()).Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(Delay, cancel);
                    await loading;
                    await CheckManifestsAsync(quiet: true);
                }
                catch (OperationCanceledException) { }
                catch (Exception error) { log.WriteLine(error); }
            });
        }
    }

    // True when the workspace is loaded again. Quiet: a build that the server did not start, such as the checks on the
    // host, is not reported when it changed nothing.
    private async Task<bool> CheckManifestsAsync(bool quiet = false)
    {
        IReadOnlyList<Manifest> manifests;
        try { manifests = Specifications(); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            log.WriteLine(error);
            return false;
        }
        var analyzers = ManifestChanges.Analyzers(manifests, root);
        var rebuilt = analyzers.Where(a => loadedAnalyzers.TryGetValue(a.Key, out var time) && time != a.Value).Select(a => Path.GetFileNameWithoutExtension(a.Key)).ToArray();
        if (rebuilt.Length > 0)
        {
            loadedAnalyzers = analyzers;
            var message = $"{string.Join(", ", rebuilt)} was built again. Restart the RaC server to run it: reload the window.";
            log.WriteLine(message);
            await rpc.NotifyAsync("window/showMessage", new { type = 3, message });
        }
        if (ManifestChanges.Shape(manifests, root) == loadedShape)
        {
            if (!quiet) log.WriteLine("The manifests say nothing new: the workspace stays loaded.");
            return false;
        }
        log.WriteLine("The manifests changed, such as a source added or removed or a new reference: loading the workspace again.");
        Reload();
        return true;
    }

    // The manifests that the workspace was loaded from, to tell whether a later build changed them.
    private void Remember(IReadOnlyList<Manifest> manifests)
    {
        loadedShape = ManifestChanges.Shape(manifests, root);
        loadedAnalyzers = ManifestChanges.Analyzers(manifests, root);
    }

    // The manifests of the build that the server reads: those of the named projects and of what they reference.
    private IReadOnlyList<Manifest> Specifications() => Manifest.ForSpecifications(Manifest.Discover(root, configuration, framework), Projects);

    // What a build of every specification builds: each named project, or the solution.
    private IReadOnlyList<string> Targets() => Projects.Count > 0 ? Projects
        : [Directory.EnumerateFiles(root, "*.slnx").Concat(Directory.EnumerateFiles(root, "*.sln")).FirstOrDefault() ?? root];

    private async Task<int> RunDotnetAsync(IReadOnlyList<string> arguments)
    {
        log.WriteLine($"> dotnet {string.Join(' ', arguments)}");
        if (Dotnet != null) return await Dotnet(arguments);
        // The output goes to the log and the input is closed: the protocol's streams are the server's own. No console
        // window either, which a server that the editor starts without a console would otherwise give the build.
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Cannot start dotnet.");
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        log.Write(await output);
        log.Write(await error);
        return process.ExitCode;
    }
}
