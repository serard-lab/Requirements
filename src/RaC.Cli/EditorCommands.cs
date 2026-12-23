using System.Diagnostics;
using System.Text.Json;
using RaC.Frontend;
using RaC.Frontend.Server;
using RaC.Graph;
using RaC.Scaffold.Files;
using RaC.Toolchain;

/// <summary>rac graph and rac lsp: the specification as its sources declare it, without running it.</summary>
internal static class EditorCommands
{
    public const string Help = """
        rac graph [--framework <tfm>] [--configuration <c>] [--json]
                                                      read the specifications of the last build from their sources, without
                                                      running them, and print the graph or its diagnostics
        rac lsp [--framework <tfm>] [--configuration <c>] [--target rac [--discard-build]] [--no-build]
                [--rebuild-on-change] [--project <csproj>]...
                                                      serve the live graph and its edits to an editor over stdio. It
                                                      builds and reads the specification projects that the workspaces'
                                                      .rac-scaffold.json files name, such as Builder.Rac for
                                                      examples/Builder/Builder.PHP, with their test projects, such as
                                                      tests/Saga.Tests for Saga.Rac, or those given with --project, and
                                                      what they reference. When no file names one, it reads every
                                                      specification of the solution. With --target rac, in the rac
                                                      container, with the workspace mounted. The container builds rac and
                                                      those projects for the framework that the server reads, and keeps
                                                      its build in named volumes, so the next start builds only what
                                                      changed, and nothing when the fingerprint of the files that the
                                                      build reads is the same. --discard-build builds from the start and
                                                      drops the build with the container. --rebuild-on-change builds
                                                      again the projects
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
        var given = options.Values("--project");
        var overrides = new Overrides(options.Value("--engine"), options.Value("--machine"));
        options.End();
        if (rebuild && !build) throw new ArgumentException("--rebuild-on-change builds, which --no-build forbids.");
        var projects = given.Count > 0 ? Given(workspace, given) : Named(workspace);
        // Standard output carries the protocol: everything else goes to standard error.
        if (target == null)
        {
            if (!keep) throw new ArgumentException("--discard-build needs --target rac. On the host, the server reads the workspace's own build.");
            var server = new LanguageServer(Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.Error, workspace, configuration, framework, build)
            {
                RebuildOnChange = rebuild,
                Projects = projects
            };
            await server.RunAsync();
            return 0;
        }
        if (target != "rac") throw new ArgumentException($"rac lsp runs on the host, or in the rac container with --target rac, not in '{target}'.");
        var relative = projects.Select(project => Path.GetRelativePath(workspace, project).Replace('\\', '/')).ToArray();
        if (relative.FirstOrDefault(project => project.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(project)) is { } outside)
            throw new ArgumentException($"--project {outside} is outside the workspace, which is all that the container sees.");
        return await ContainerAsync(workspace, configuration, framework, overrides, keep, relative, whole: relative.Length == 0,
            ["lsp", "--workspace", WorkspaceMounts.Folder, "--framework", framework, "--configuration", configuration,
                .. rebuild ? new[] { "--rebuild-on-change" } : [],
                .. relative.SelectMany(project => new[] { "--project", $"{WorkspaceMounts.Folder}/{project}" })]);
    }

    // The projects given with --project, relative to the workspace or full.
    private static IReadOnlyList<string> Given(string workspace, IEnumerable<string> given) => [.. given.Select(project =>
    {
        var full = Path.GetFullPath(project, workspace);
        return File.Exists(full) ? full : throw new ArgumentException($"--project {project}: {full} does not exist.");
    }).Distinct(LanguageServer.PathComparer)];

    // The specification projects that the workspaces' records name, then their test projects, such as Saga.Tests for
    // Saga.Rac, whose runs are the evidence of the test boxes. The log says which workspaces name each specification.
    private static IReadOnlyList<string> Named(string workspace)
    {
        void Warn(string warning) => Console.Error.WriteLine("Warning: " + warning);
        var clock = Stopwatch.StartNew();
        var named = ScaffoldRecords.Specifications(workspace, Warn);
        var read = $"Read the .rac-scaffold.json files in {Seconds(clock)}";
        if (named.Count == 0)
        {
            Console.Error.WriteLine($"{read}: none names a specification project, so rac reads every specification of the solution.");
            return [];
        }
        Console.Error.WriteLine($"{read}. They name the specification projects that rac builds and reads: " +
            string.Join("; ", named.Select(spec => $"{Path.GetFileNameWithoutExtension(spec.Project)} for {string.Join(", ", spec.Workspaces.Select(Path.GetFileName))}")) + ".");
        clock.Restart();
        IReadOnlyList<string> tests;
        try { tests = SpecificationTests.Find(workspace, [.. named.Select(spec => spec.Project)], Warn); }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Warn($"rac cannot tell the test projects of these specifications, so it reads none: {error.Message}");
            tests = [];
        }
        Console.Error.WriteLine($"Found the test projects of these specifications in {Seconds(clock)}: " +
            (tests.Count == 0 ? "none." : string.Join(", ", tests.Select(Path.GetFileNameWithoutExtension)) + "."));
        return [.. named.Select(spec => spec.Project), .. tests];
    }

    private static string Seconds(Stopwatch clock) => $"{clock.Elapsed.TotalSeconds:0.0} s";

    // A server of rac, built and run in the rac container: the workspace is read-only there, and the editor maps its paths
    // to /work. Build files stay in the container, so the server can build again when a project changes. The container goes
    // away when the editor closes the server's input. A kept build stays in its volumes, for the next start. The restore
    // covers every framework, the build only the one that the server reads (RacFramework in Directory.Build.targets).
    // With named specification projects, one build of a solution of rac and those projects, which the container writes
    // in its build folder, restores and builds them. Otherwise, the whole of RaC.slnx. A kept build is skipped when the
    // fingerprint of what it reads, which this computes on the host, is the one of the last build in the volume.
    /// <param name="relative">The projects that the server reads, relative to the workspace, which the container builds with rac.</param>
    /// <param name="whole">Whether the container builds the whole of RaC.slnx, when no project is named.</param>
    /// <param name="serve">The arguments of rac in the container, which serves the editor over stdio.</param>
    internal static async Task<int> ContainerAsync(string workspace, string configuration, string framework, Overrides overrides, bool keep,
        IReadOnlyList<string> relative, bool whole, IReadOnlyList<string> serve)
    {
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, signal) => { signal.Cancel = true; stop.Cancel(); };
        try
        {
            var toolchain = Toolchain.Resolve(Environment.CurrentDirectory, workspace, "rac", overrides);
            var settings = EngineSettings.Resolve(toolchain.Workspace, overrides, Environment.GetEnvironmentVariable);
            var clock = Stopwatch.StartNew();
            var engine = await ContainerEngine.ConnectAsync(new HostCommands(Console.Error), settings, stop.Token);
            Console.Error.WriteLine($"Connected to {engine.Name} {engine.Version} in {Seconds(clock)}.");
            string[] arguments = ["-c", configuration, $"-p:RacFramework={framework}", "--nologo", "-v", "quiet"];
            RaC.Toolchain.Step[] build = whole
                ? [new(false, "dotnet", "restore", Solution, "--nologo", "-v", "quiet"), new(false, ["dotnet", "build", Solution, "--no-restore", .. arguments])]
                // A project that the solution does not list, such as a product, is built with the configuration of the
                // project that references it, not with its own default, Debug.
                : [ServerSolution([Cli, .. relative]), new(false, ["dotnet", "build", ServerSolutionFile, .. arguments, "-p:ShouldUnsetParentConfigurationAndPlatform=false"])];
            RaC.Toolchain.Step[] steps =
            [
                .. build,
                new(true, ["dotnet", $"artifacts/bin/RaC.Cli/{configuration.ToLowerInvariant()}_{framework}/rac.dll", .. serve]) { Interactive = true }
            ];
            var target = Target.Get(toolchain.Target);
            var volume = keep ? ToolchainRunner.BuildVolume(toolchain, toolchain.Default.Value) : null;
            var kept = volume == null ? [] : (string[])[volume, .. (target.Scratch ?? []).Select(folder => ToolchainRunner.ScratchVolume(volume, folder))];
            Console.Error.WriteLine(volume == null ? "The build goes away with the container (--discard-build)."
                : $"The build is kept in the volumes {string.Join(" and ", kept)}. Remove them to build from the start.");
            var fingerprint = volume == null ? null : Fingerprint(workspace, target, relative, whole, build);
            var run = await new ToolchainRunner(engine, Console.Error).RunAsync(toolchain, toolchain.Default.Value, steps, [], stop.Token,
                buildVolume: volume, fingerprint: fingerprint);
            return run.ExitCode;
        }
        catch (OperationCanceledException) { return 130; }
        catch (ToolchainException error)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }
    }

    // What the build steps read, as a digest: rac, the named specification projects and what they reference, or the
    // projects of the solution, with the files that the rac target names, such as the NuGet registry. Null when it cannot
    // be told, and the container then builds at each start.
    private static string? Fingerprint(string workspace, Target target, IReadOnlyList<string> relative, bool whole, IEnumerable<RaC.Toolchain.Step> build)
    {
        var clock = Stopwatch.StartNew();
        try
        {
            var projects = whole ? BuildFingerprint.SolutionProjects(Path.Combine(workspace, Solution)) : [Cli, .. relative];
            var print = BuildFingerprint.Compute(workspace, projects, [.. target.BuildInputs ?? [], .. whole ? [Solution] : Array.Empty<string>()],
                target.Scratch ?? [], build.Select(step => string.Join(' ', step.Command)));
            Console.Error.WriteLine($"Fingerprinted {print.Files} files of {print.Projects.Count} projects in {Seconds(clock)}: {print.Value}.");
            return print.Value;
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"rac cannot tell what the build reads, so the container builds at each start: {error.Message}");
            return null;
        }
    }

    private const string Solution = "RaC.slnx";

    // The server itself, which the container builds from the workspace's sources.
    private const string Cli = "src/RaC.Cli/RaC.Cli.csproj";

    // In the build folder, which the container owns: the workspace is read-only there. Directory.Solution.targets, above
    // it, publishes the products that the projects take as packages before the restore, as for RaC.slnx.
    private const string ServerSolutionFile = "artifacts/rac-lsp.slnx";

    // Writes a solution of these projects, given relative to the workspace, as ../<project> from the build folder.
    private static RaC.Toolchain.Step ServerSolution(IReadOnlyList<string> projects) =>
        new(false, ["sh", "-ec", WriteSolution, "sh", ServerSolutionFile, .. projects])
        { Label = $"write {ServerSolutionFile}: {string.Join(", ", projects.Select(Path.GetFileNameWithoutExtension))}" };

    private const string WriteSolution = """
        mkdir -p "${1%/*}"
        file=$1
        shift
        { echo '<Solution>'; for project; do echo "  <Project Path=\"../$project\" />"; done; echo '</Solution>'; } > "$file"
        """;
}
