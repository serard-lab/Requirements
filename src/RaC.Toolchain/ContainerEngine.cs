using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RaC.Toolchain;

/// <summary>A container engine that answered, with the capacity it really has.</summary>
public sealed class ContainerEngine
{
    /// <summary>Marks the containers that rac creates, so that leftovers can be found.</summary>
    public const string Label = "io.rac.run=1";
    private readonly ICommands commands;
    private readonly string[] connection;

    public string Name { get; }
    public string Version { get; }
    public int Cpus { get; }
    public long Memory { get; }
    /// <summary>On Linux, root in a Docker container is root on the host. Rootless Podman maps it to the user.</summary>
    public bool WritesAsRoot => Name == "docker" && OperatingSystem.IsLinux();

    private ContainerEngine(ICommands commands, string name, string[] connection, (string Version, int Cpus, long Memory) info)
    {
        (this.commands, Name, this.connection) = (commands, name, connection);
        (Version, Cpus, Memory) = info;
    }

    /// <summary>Connects to the configured engine, or to the first that answers when none is configured.</summary>
    public static async Task<ContainerEngine> ConnectAsync(ICommands commands, EngineSettings settings, CancellationToken cancel)
    {
        var machine = settings.Machine.Value;
        var failures = new List<string>();
        foreach (var name in settings.Engine.Value is { } chosen ? [chosen] : EngineSettings.Engines)
        {
            var connection = Connection(name, machine, OperatingSystem.IsLinux());
            var result = await commands.RunAsync(name, [.. connection, "info", "--format", "{{json .}}"], cancel);
            if (result.ExitCode == 0 && ReadInfo(result.Output) is { Version.Length: > 0 } info) return new(commands, name, connection, info);
            failures.Add(result.ExitCode == CommandResult.NotFound ? $"{name} is not installed."
                : $"{name} does not answer. " + (name == "docker" ? "Start Docker and try again."
                    : $"Start it with: podman machine start{(machine?.Name is { } machineName ? " " + machineName : "")}") + $"\n  {FirstLine(result.Error)}");
        }
        throw new ToolchainException($"No container engine is available (chosen by: {settings.Engine.Source}).\n{string.Join('\n', failures)}");
    }

    /// <summary>The options that choose a machine, so the user's default one is never changed or relied upon.</summary>
    internal static string[] Connection(string engine, MachineSettings? machine, bool linux) => machine?.Name is not { } name ? []
        : engine == "docker" ? ["--context", name]
        : linux ? [] // Podman runs directly on Linux, without a machine.
        : ["--connection", machine.Rootful == true ? name + "-root" : name];

    internal static (string Version, int Cpus, long Memory) ReadInfo(string json)
    {
        using var document = JsonDocument.Parse(json);
        var info = document.RootElement;
        if (info.TryGetProperty("host", out var host))
            return (info.GetProperty("version").GetProperty("Version").GetString() ?? "", host.GetProperty("cpus").GetInt32(), host.GetProperty("memTotal").GetInt64());
        // Docker can exit with 0 and no version while its daemon is stopped.
        return info.TryGetProperty("ServerVersion", out var version)
            ? (version.GetString() ?? "", info.GetProperty("NCPU").GetInt32(), info.GetProperty("MemTotal").GetInt64()) : ("", 0, 0);
    }

    /// <summary>Runs the engine and returns its result, whatever it is.</summary>
    public Task<CommandResult> TryAsync(CancellationToken cancel, params string[] arguments) => commands.RunAsync(Name, [.. connection, .. arguments], cancel);

    /// <summary>Runs the engine with its output on this console.</summary>
    public Task<int> ShowAsync(CancellationToken cancel, params string[] arguments) => commands.ShowAsync(Name, [.. connection, .. arguments], cancel);

    /// <summary>Runs the engine and fails with a readable message when it does.</summary>
    public async Task RequireAsync(string action, CancellationToken cancel, params string[] arguments)
    {
        var result = await TryAsync(cancel, arguments);
        if (result.ExitCode != 0) throw new ToolchainException($"{action} failed: {FirstLine(result.Error)}");
    }

    private async Task<bool> HasImageAsync(string reference, CancellationToken cancel) =>
        (await TryAsync(cancel, "image", "inspect", reference)).ExitCode == 0;

    /// <summary>The image that a version runs in, and whether the engine already has it.</summary>
    public async Task<(string Reference, bool Present)> FindImageAsync(Toolchain toolchain, string version, CancellationToken cancel)
    {
        var reference = Plan(toolchain, version)[^1].Reference;
        return (reference, await HasImageAsync(reference, cancel));
    }

    /// <summary>Pulls or builds the image of a version.</summary>
    public async Task<string> PrepareImageAsync(Toolchain toolchain, string version, CancellationToken cancel)
    {
        var plan = Plan(toolchain, version);
        var final = plan[^1].Reference;
        var always = toolchain.Pull.Value == "always";
        // A finished image is enough: the images it was made from may be gone.
        if (!always && await HasImageAsync(final, cancel)) return final;
        string[] platform = toolchain.Arch.Value is { } arch ? ["--platform", "linux/" + arch] : [];
        foreach (var (reference, description, containerfile) in plan)
        {
            if (!always && await HasImageAsync(reference, cancel)) continue;
            if (toolchain.Pull.Value == "never")
                throw new ToolchainException($"The engine does not have {description}, and 'pull' is never ({toolchain.Pull.Source}).");
            var exitCode = containerfile == null ? await ShowAsync(cancel, ["pull", .. platform, reference])
                // Setup builds on an image that exists only here, so it cannot be refreshed from a registry.
                : await BuildAsync(reference, containerfile, always && reference == plan[0].Reference ? [.. platform, "--pull"] : platform, cancel);
            if (exitCode != 0) throw new ToolchainException($"Cannot {(containerfile == null ? "pull" : "build")} {description} for version '{version}'.");
        }
        return final;
    }

    private async Task<int> BuildAsync(string reference, string containerfile, string[] options, CancellationToken cancel)
    {
        // The context is empty on purpose: the image depends only on the file, so a digest of the file identifies it.
        var context = Directory.CreateTempSubdirectory("rac-image-").FullName;
        try
        {
            var file = Path.Combine(context, "Containerfile");
            await File.WriteAllTextAsync(file, containerfile, cancel);
            return await ShowAsync(cancel, ["build", .. options, "--tag", reference, "--file", file, context]);
        }
        finally { Directory.Delete(context, recursive: true); }
    }

    /// <summary>The images needed for a version, in order. Only an image that is built has a Containerfile.</summary>
    internal static List<(string Reference, string Description, string? Containerfile)> Plan(Toolchain toolchain, string version)
    {
        var spec = toolchain.Versions.Value[version];
        var plan = new List<(string Reference, string Description, string? Containerfile)>();
        if (spec.Image is { } image)
            // Engines want a tag or a digest, not both. The digest wins, and the tag stays in the file for people.
            plan.Add((spec.Digest == null ? image : image[..image.LastIndexOf(':')] + "@" + spec.Digest, image, null));
        else
        {
            var path = Path.GetFullPath(Path.Combine(toolchain.BuildDirectory, spec.Build!));
            if (!File.Exists(path)) throw new ArgumentException($"Version '{version}' needs {path}, which does not exist.");
            Add(File.ReadAllText(path).ReplaceLineEndings("\n"), spec.Build!);
        }
        if (spec.Setup is { Length: > 0 } setup)
            Add($"FROM {plan[0].Reference}\nUSER 0\n" + string.Concat(setup.Select(command =>
                $"RUN {JsonSerializer.Serialize(new[] { "/bin/sh", "-ec", command })}\n")), $"the setup of {plan[0].Description}");
        return plan;

        void Add(string containerfile, string description)
        {
            var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(toolchain.Arch.Value + "\n" + containerfile)))[..16];
            plan.Add(($"localhost/rac-toolchain-{toolchain.Target}:{digest}", description, containerfile));
        }
    }

    public static string FirstLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "no message";
}
