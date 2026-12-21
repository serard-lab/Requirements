using System.Runtime.InteropServices;
using System.Text.Json;
using RaC.Toolchain;

/// <summary>rac test, run, install, publish, doctor and machine. None of them reads the trace.</summary>
internal static class ToolchainCommands
{
    public const string Help = """
        rac test [--framework <tfm>] [--all]          install the dependencies, then build and check a workspace in its container
        rac run [--write <path>]... [--no-install] -- <command>
                                                      install the dependencies, then run a command there. It can change .rac
                                                      and the paths given, nothing else
        rac install                                   install the dependencies in the container, into the workspace's
                                                      node_modules, vendor or .venv, where editors find them
        rac publish                                   pack the products of a workspace into the local registry, for other workspaces
        rac doctor [--json]                           show the engine, the machine, the images and where each setting comes from
        rac machine status|create|apply               compare the Podman machine with .container.yaml, create it, or change it
          options: --workspace <dir>  --target <name>  --engine podman|docker  --machine <name>
                   --version <name>  --image <ref>  --platform linux|windows
        """;
    private const int Failed = 1, NotRun = 3;

    public static bool Handles(string command) => command is "test" or "run" or "install" or "publish" or "doctor" or "machine";

    public static async Task<int> RunAsync(string[] args)
    {
        using var stop = new CancellationTokenSource();
        void Stop(PosixSignalContext signal)
        {
            signal.Cancel = true; // Stay alive to remove the container.
            stop.Cancel();
        }
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
        try
        {
            var split = Array.IndexOf(args, "--");
            var options = new Options(split < 0 ? args[1..] : args[1..split]);
            var command = split < 0 ? [] : args[(split + 1)..];
            if (command.Length > 0 && args[0] != "run") throw new ArgumentException("Only 'rac run' takes a command after --.");
            var overrides = new Overrides(options.Value("--engine"), options.Value("--machine"), options.Value("--image"), options.Value("--version"), options.Value("--platform"));
            var workspace = options.Value("--workspace");
            var target = options.Value("--target");
            Toolchain Resolve() => Toolchain.Resolve(Environment.CurrentDirectory, workspace, target, overrides);
            EngineSettings Engine(string directory) => EngineSettings.Resolve(directory, overrides, Environment.GetEnvironmentVariable);
            return args[0] switch
            {
                "test" => await TestAsync(options, Resolve, Engine, stop.Token),
                "run" => await RunCommandAsync(options, command, Resolve, Engine, stop.Token),
                "install" => await InstallAsync(options, Resolve, Engine, stop.Token),
                "publish" => await PublishAsync(options, Resolve, Engine, stop.Token),
                "doctor" => await DoctorAsync(options, Resolve, Engine, stop.Token),
                _ => await MachineAsync(options, Engine(workspace ?? Environment.CurrentDirectory), stop.Token)
            };
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Stopped.");
            return 130;
        }
        catch (ToolchainException error)
        {
            Console.Error.WriteLine(error.Message);
            return NotRun;
        }
    }

    private static async Task<int> TestAsync(Options options, Func<Toolchain> resolve, Func<string, EngineSettings> engineFor, CancellationToken cancel)
    {
        var all = options.Flag("--all");
        var framework = options.Value("--framework");
        options.End();
        var toolchain = resolve();
        var target = Target.Get(toolchain.Target);
        if (target.Test == null) throw new ArgumentException($"rac test does not support target '{target.Name}' yet. Use rac run.");
        RequireLinux(toolchain);
        var engine = await ContainerEngine.ConnectAsync(new HostCommands(), engineFor(toolchain.Workspace), cancel);
        var exitCode = 0;
        foreach (var version in all ? toolchain.Versions.Value.Keys.ToArray() : [toolchain.Default.Value])
        {
            var run = await new ToolchainRunner(engine, Console.Out).RunAsync(toolchain, version, target.Test(framework), [], cancel, install: true);
            var outcome = run.ExitCode == 0 ? 0 : run.Prepared ? Failed : NotRun;
            Console.WriteLine($"{target.Name} {version}: {outcome switch { 0 => "passed", Failed => "failed", _ => "could not be built" }}");
            exitCode = Math.Max(exitCode, outcome);
        }
        return exitCode;
    }

    private static async Task<int> RunCommandAsync(Options options, string[] command, Func<Toolchain> resolve, Func<string, EngineSettings> engineFor, CancellationToken cancel)
    {
        var write = options.Values("--write");
        var install = !options.Flag("--no-install");
        options.End();
        if (command.Length == 0) throw new ArgumentException("Give the command after --, for example: rac run -- dotnet --info");
        var toolchain = resolve();
        RequireLinux(toolchain);
        var engine = await ContainerEngine.ConnectAsync(new HostCommands(), engineFor(toolchain.Workspace), cancel);
        return (await new ToolchainRunner(engine, Console.Error).RunAsync(toolchain, toolchain.Default.Value, [new(true, command)], write, cancel, install)).ExitCode;
    }

    private static async Task<int> InstallAsync(Options options, Func<Toolchain> resolve, Func<string, EngineSettings> engineFor, CancellationToken cancel)
    {
        options.End();
        var toolchain = resolve();
        var target = Target.Get(toolchain.Target);
        if (target.Installed is not { Length: > 0 } folders)
            throw new ArgumentException($"rac install does not support target '{target.Name}': its dependencies stay in the container's caches, and its editor tools fetch their own.");
        RequireLinux(toolchain);
        var engine = await ContainerEngine.ConnectAsync(new HostCommands(), engineFor(toolchain.Workspace), cancel);
        var run = await new ToolchainRunner(engine, Console.Out).InstallAsync(toolchain, toolchain.Default.Value, cancel);
        if (run.ExitCode != 0) return NotRun;
        foreach (var link in await HostLinks.RestoreAsync(toolchain.Workspace, new HostCommands(), cancel))
            Console.Error.WriteLine($"Warning: {link} is a link that this computer cannot follow, and its target is not in the workspace.");
        Console.WriteLine($"Installed the dependencies in {string.Join(", ", folders.Select(folder => Path.Combine(toolchain.Workspace, folder)))}");
        return 0;
    }

    private static async Task<int> PublishAsync(Options options, Func<Toolchain> resolve, Func<string, EngineSettings> engineFor, CancellationToken cancel)
    {
        options.End();
        var toolchain = resolve();
        if (Target.Get(toolchain.Target).Registry is not { } spec)
            throw new ArgumentException($"rac publish does not support target '{toolchain.Target}'.{(toolchain.Target == "rac" ? " A build publishes the C# products of this repository." : "")}");
        if (toolchain.Publish.Length == 0)
            throw new ArgumentException($"Name the products to publish in {Path.Combine(toolchain.Workspace, ToolchainFile.FileName)}, such as \"publish\": [\"result\"].");
        var registry = PackageRegistry.Find(toolchain.Workspace, spec)
            ?? throw new ArgumentException($"There is no {PackageRegistry.Root} folder between {toolchain.Workspace} and the root of its repository. Create one.");
        RequireLinux(toolchain);
        var engine = await ContainerEngine.ConnectAsync(new HostCommands(), engineFor(toolchain.Workspace), cancel);
        foreach (var product in toolchain.Publish)
        {
            PackageRegistry.Recreate(toolchain.Workspace, PackageRegistry.Packed);
            var run = await new ToolchainRunner(engine, Console.Out).RunAsync(toolchain, toolchain.Default.Value, spec.Pack(product), [], cancel);
            if (run.ExitCode != 0)
            {
                Console.Error.WriteLine($"{product} was not published.");
                return run.Prepared ? Failed : NotRun;
            }
            foreach (var package in registry.Add(toolchain.Workspace)) Console.WriteLine($"Published {package.Name} {package.Version} to {registry.Feed}");
        }
        return 0;
    }

    private static void RequireLinux(Toolchain toolchain)
    {
        if (toolchain.Platforms.Value.Contains("windows"))
            throw new ArgumentException($"The windows platform is not available yet ({toolchain.Platforms.Source}). Use --platform linux.");
    }

    private static async Task<int> DoctorAsync(Options options, Func<Toolchain> resolve, Func<string, EngineSettings> engineFor, CancellationToken cancel)
    {
        var json = options.Flag("--json");
        options.End();
        var toolchain = resolve();
        var settings = engineFor(toolchain.Workspace);
        var registry = Target.Get(toolchain.Target).Registry is { } kind ? PackageRegistry.Find(toolchain.Workspace, kind) : null;
        var problems = new List<string>();
        ContainerEngine? engine = null;
        try { engine = await ContainerEngine.ConnectAsync(new HostCommands(), settings, cancel); }
        catch (ToolchainException error) { problems.Add(error.Message); }

        var images = new List<(string Version, string Image, string State)>();
        foreach (var version in toolchain.Versions.Value.Keys)
            if (engine == null) images.Add((version, toolchain.Versions.Value[version] is var spec ? spec.Image ?? spec.Build! : "", "unknown"));
            else
            {
                var (reference, present) = await engine.FindImageAsync(toolchain, version, cancel);
                images.Add((version, reference, present ? "ready" : "not downloaded or built yet"));
            }
        var leftovers = engine == null ? [] : (await engine.TryAsync(cancel, "ps", "--all", "--filter", "label=" + ContainerEngine.Label, "--format", "{{.Names}}"))
            .Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (engine != null && settings.Machine.Value is { } machine)
            problems.AddRange(Machine.CompareCapacity(machine, engine.Cpus, engine.Memory, false)
                .Select(d => $"The engine has {d.Actual} {d.Setting}, and {settings.Machine.Source} asks for {d.Wanted}. See: rac machine status"));

        if (json)
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                toolchain.Workspace, toolchain.Target, engine = new { settings.Engine.Value, settings.Engine.Source, engine?.Name, engine?.Version, engine?.Cpus, engine?.Memory },
                settings.Machine, toolchain.Platforms, toolchain.Default, toolchain.Versions, toolchain.Pull, toolchain.Arch, toolchain.Env,
                images = images.Select(i => new { i.Version, i.Image, i.State }),
                registry = registry == null ? null : new { registry.Feed, registry.Packages }, leftovers, problems
            }, RaC.Graph.Snapshot.Json));
        else
        {
            void Line(string name, string value, string? source = null) => Console.WriteLine($"{name,-11}{value}{(source == null ? "" : $"  [{source}]")}");
            Line("Workspace", toolchain.Workspace);
            Line("Target", toolchain.Target);
            Line("Engine", engine == null ? "not available" : $"{engine.Name} {engine.Version}, {engine.Cpus} CPUs, {Machine.Size(engine.Memory)}", settings.Engine.Source);
            if (settings.Machine.Value?.Name is { } name) Line("Machine", name, settings.Machine.Source);
            Line("Platforms", string.Join(", ", toolchain.Platforms.Value), toolchain.Platforms.Source);
            Line("Default", toolchain.Default.Value, toolchain.Default.Source);
            foreach (var (version, image, state) in images) Line("Version", $"{version}: {image}, {state}", toolchain.Versions.Source);
            if (registry != null) Line("Registry", $"{registry.Feed}: {(registry.Packages.Count == 0 ? "no package" : string.Join(", ", registry.Packages.Select(package => $"{package.Name} {package.Version}")))}");
            foreach (var container in leftovers) Line("Leftover", $"container {container}. It may belong to a run in progress.");
            foreach (var problem in problems) Line("Problem", problem);
        }
        return engine == null ? NotRun : problems.Count > 0 ? Failed : 0;
    }

    private static async Task<int> MachineAsync(Options options, EngineSettings settings, CancellationToken cancel)
    {
        var action = options.Word() ?? "";
        options.End();
        if (action is not ("status" or "create" or "apply")) throw new ArgumentException("Expected rac machine status, create or apply.");
        if (settings.Engine.Value == "docker") throw new ArgumentException("rac machine manages Podman machines only. Set Docker's capacity in Docker itself, then run rac doctor.");
        if (OperatingSystem.IsLinux()) throw new ArgumentException("On Linux, Podman runs without a machine. Run rac doctor to see its capacity.");
        if (settings.Machine.Value is not { Name: { } name } wanted) throw new ArgumentException($"No machine name is set. Add 'machine: name:' to {ContainerFile.FileName}.");

        var commands = new HostCommands();
        async Task<string> Ask(params string[] arguments)
        {
            var result = await commands.RunAsync("podman", arguments, cancel);
            return result.ExitCode == 0 ? result.Output : throw new ToolchainException(result.ExitCode == CommandResult.NotFound ? "podman is not installed."
                : $"podman {string.Join(' ', arguments)} failed: {ContainerEngine.FirstLine(result.Error)}");
        }
        var list = await Ask("machine", "list", "--format", "json");
        var exists = Machine.Exists(list, name);
        if (action == "create")
        {
            if (exists) throw new ArgumentException($"Machine {name} already exists. Use rac machine status.");
            return await ConfirmAsync(commands, [Machine.CreateCommand(wanted), ["machine", "start", name]],
                "This downloads a system image and creates a virtual machine.", cancel);
        }
        if (!exists)
        {
            Console.WriteLine($"Machine {name} does not exist [{settings.Machine.Source}]. Create it with: rac machine create");
            return Failed;
        }
        var inspect = await Ask("machine", "inspect", name);
        var actual = Machine.Read(list, inspect, name, null);
        if (actual.Running) // Only the running engine knows the capacity that WSL really gives.
            actual = Machine.Read(list, inspect, name, await ContainerEngine.ConnectAsync(commands,
                settings with { Engine = new("podman", settings.Engine.Source) }, cancel));
        var differences = Machine.Compare(wanted, actual);
        Console.WriteLine($"{name} ({actual.Provider}, {(actual.Running ? "running" : "stopped")}): " +
            $"{(actual.Cpus is { } cpus ? $"{cpus}" : "unknown")} CPUs, {(actual.Memory is { } memory ? Machine.Size(memory) : "unknown")} memory, rootful {(actual.Rootful ? "true" : "false")}");
        foreach (var difference in differences)
            Console.WriteLine($"  {difference.Setting}: {difference.Actual}, expected {difference.Wanted}{(difference.CanApply ? "" : " (Podman cannot change this)")}");
        if (Machine.WslConfig(wanted, actual, differences) is { } lines)
            Console.WriteLine($"All WSL systems share this capacity. To raise it, put these lines in %UserProfile%\\.wslconfig, then run wsl --shutdown:\n{lines}");
        if (differences.Count == 0) Console.WriteLine($"It matches {settings.Machine.Source}.");
        if (action == "status") return differences.Count == 0 ? 0 : Failed;
        var changes = Machine.ApplyCommands(actual, differences);
        if (changes.Count > 0) return await ConfirmAsync(commands, changes, actual.Running ? "This stops every container in the machine." : null, cancel);
        Console.WriteLine("There is nothing that rac can change.");
        return differences.Count == 0 ? 0 : Failed;
    }

    private static async Task<int> ConfirmAsync(HostCommands commands, IReadOnlyList<string[]> steps, string? warning, CancellationToken cancel)
    {
        foreach (var step in steps) Console.WriteLine("podman " + string.Join(' ', step));
        if (warning != null) Console.WriteLine(warning);
        Console.Write("Run this? [y/N] ");
        if (Console.ReadLine()?.Trim().ToLowerInvariant() is not ("y" or "yes"))
        {
            Console.WriteLine("Nothing was changed.");
            return Failed;
        }
        foreach (var step in steps)
            if (await commands.ShowAsync("podman", step, cancel) != 0) throw new ToolchainException($"podman {string.Join(' ', step)} failed.");
        return 0;
    }
}
