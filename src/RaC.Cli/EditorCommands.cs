using System.Text.Json;
using RaC.Frontend;
using RaC.Frontend.Server;
using RaC.Graph;
using RaC.Toolchain;

/// <summary>rac graph and rac lsp: the specification as its sources declare it, without running it.</summary>
internal static class EditorCommands
{
    public const string Help = """
        rac graph [--framework <tfm>] [--configuration <c>] [--json]
                                                      read the specifications of the last build from their sources, without
                                                      running them, and print the graph or its diagnostics
        rac lsp [--framework <tfm>] [--configuration <c>] [--target rac [--discard-build]] [--no-build]
                [--rebuild-on-change]
                                                      serve the live graph and its edits to an editor over stdio. With
                                                      --target rac, in the rac container, with the workspace mounted. The
                                                      container builds the framework that the server reads, and keeps its
                                                      build in a named volume, so the next start builds only what
                                                      changed. --discard-build builds from the start and drops the build
                                                      with the container. --rebuild-on-change builds again the projects
                                                      of each source, project file or Directory.* file that the editor
                                                      reports as changed on disk, and reads the workspace again when the
                                                      build changed its projects
          options: --workspace <dir>  --engine podman|docker  --machine <name>
        """;

    public static bool Handles(string command) => command is "graph" or "lsp";

    public static async Task<int> RunAsync(string[] args)
    {
        var options = new Options(args[1..]);
        var workspace = Path.GetFullPath(options.Value("--workspace") ?? Environment.CurrentDirectory);
        var framework = options.Value("--framework") ?? $"net{Environment.Version.Major}.0";
        var configuration = options.Value("--configuration") ?? "Release";
        if (args[0] == "graph")
        {
            var json = options.Flag("--json");
            options.End();
            var (snapshot, model) = await StaticTrace.ReadAsync(workspace, configuration, framework, verify: false);
            if (json) Console.WriteLine(JsonSerializer.Serialize(snapshot, Snapshot.Json));
            else
            {
                Console.WriteLine($"{snapshot.Nodes.Length} nodes, {snapshot.Edges.Length} edges, {snapshot.Sites.Length} sites, {snapshot.Sources.Count} sources");
                foreach (var diagnostic in model.Diagnostics)
                    Console.WriteLine($"{diagnostic.File}:{diagnostic.Line + 1}:{diagnostic.Column + 1}: {diagnostic.Id} {diagnostic.Message}");
                Console.WriteLine("Loaded .Rac assemblies: " + (AppDomain.CurrentDomain.GetAssemblies().Count(a => a.GetName().Name!.EndsWith(".Rac", StringComparison.Ordinal))));
            }
            return model.HasErrors ? 1 : 0;
        }
        var target = options.Value("--target");
        var build = !options.Flag("--no-build");
        var keep = !options.Flag("--discard-build");
        var rebuild = options.Flag("--rebuild-on-change");
        var overrides = new Overrides(options.Value("--engine"), options.Value("--machine"));
        options.End();
        if (rebuild && !build) throw new ArgumentException("--rebuild-on-change builds, which --no-build forbids.");
        // Standard output carries the protocol: everything else goes to standard error.
        if (target == null)
        {
            if (!keep) throw new ArgumentException("--discard-build needs --target rac. On the host, the server reads the workspace's own build.");
            var server = new LanguageServer(Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.Error, workspace, configuration, framework, build)
            {
                RebuildOnChange = rebuild
            };
            await server.RunAsync();
            return 0;
        }
        if (target != "rac") throw new ArgumentException($"rac lsp runs on the host, or in the rac container with --target rac, not in '{target}'.");
        return await ContainerAsync(workspace, configuration, framework, overrides, keep, rebuild);
    }

    // The same server, built and run in the rac container: the workspace is read-only there, and the editor maps its paths
    // to /work. Build files stay in the container, so the server can build again when a project changes. The container goes
    // away when the editor closes the server's input. A kept build stays in its volume, for the next start. The restore
    // covers every framework, the build only the one that the server reads (RacFramework in Directory.Build.targets).
    private static async Task<int> ContainerAsync(string workspace, string configuration, string framework, Overrides overrides, bool keep, bool rebuild)
    {
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, signal) => { signal.Cancel = true; stop.Cancel(); };
        try
        {
            var toolchain = Toolchain.Resolve(Environment.CurrentDirectory, workspace, "rac", overrides);
            var settings = EngineSettings.Resolve(toolchain.Workspace, overrides, Environment.GetEnvironmentVariable);
            var engine = await ContainerEngine.ConnectAsync(new HostCommands(Console.Error), settings, stop.Token);
            RaC.Toolchain.Step[] steps =
            [
                new(false, "dotnet", "build", "RaC.slnx", "-c", configuration, $"-p:RacFramework={framework}", "--no-restore", "--nologo", "-v", "quiet"),
                new(true, ["dotnet", $"artifacts/bin/RaC.Cli/{configuration.ToLowerInvariant()}_{framework}/rac.dll", "lsp",
                    "--workspace", WorkspaceMounts.Folder, "--framework", framework, "--configuration", configuration,
                    .. rebuild ? new[] { "--rebuild-on-change" } : []]) { Interactive = true }
            ];
            var volume = keep ? ToolchainRunner.BuildVolume(toolchain, toolchain.Default.Value) : null;
            Console.Error.WriteLine(volume == null ? "The build goes away with the container (--discard-build)."
                : $"The build is kept in the volume {volume}. Remove the volume to build from the start.");
            var run = await new ToolchainRunner(engine, Console.Error).RunAsync(toolchain, toolchain.Default.Value, steps, [], stop.Token, install: true, buildVolume: volume);
            return run.ExitCode;
        }
        catch (OperationCanceledException) { return 130; }
        catch (ToolchainException error)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }
    }
}
