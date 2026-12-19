using System.Security.Cryptography;
using System.Text;

namespace RaC.Toolchain;

/// <param name="ExitCode">The exit code of the first step that failed, or 0.</param>
/// <param name="Prepared">False when a step that only prepares the run failed, so nothing was checked.</param>
public sealed record RunResult(int ExitCode, bool Prepared);

/// <summary>Runs a workspace's commands in a new container, then removes it.</summary>
public sealed class ToolchainRunner(ContainerEngine engine, TextWriter messages)
{
    /// <summary>The option of exec that passes this process's standard input to the command.</summary>
    public const string Interactive = "--interactive";

    /// <summary>How many times a run looks for another container in its build volume, <see cref="Pause"/> apart, before it builds alone.</summary>
    internal int VolumeChecks { get; init; } = 15;
    internal Func<CancellationToken, Task> Pause { get; init; } = cancel => Task.Delay(TimeSpan.FromSeconds(2), cancel);

    /// <summary>
    /// The named volume that keeps a workspace's build for a target and a version, such as rac-build-rac-net11.0-1a2b3c4d5e6f.
    /// The end comes from the workspace's path, so two copies of a repository keep their own builds.
    /// </summary>
    public static string BuildVolume(Toolchain toolchain, string version)
    {
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(toolchain.Workspace));
        // Windows paths ignore case: c:\work and C:\work are one workspace.
        if (OperatingSystem.IsWindows()) path = path.ToUpperInvariant();
        return $"rac-build-{toolchain.Target}-{version}-{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..12]}";
    }

    /// <param name="writable">Files or folders of the workspace that the steps may change. The rest is read-only.</param>
    /// <param name="install">Whether the target's install steps run first, so that the steps find the workspace's dependencies.</param>
    /// <param name="buildVolume">
    /// A named volume that keeps the target's <see cref="Target.BuildOutput"/> from one run to the next, such as
    /// <see cref="BuildVolume"/>. Two builds in one folder would break each other: while another container uses the volume,
    /// the run waits for it, then builds in a folder of its own container instead.
    /// </param>
    public async Task<RunResult> RunAsync(Toolchain toolchain, string version, IReadOnlyList<Step> steps, IReadOnlyList<string> writable, CancellationToken cancel,
        bool install = false, string? buildVolume = null)
    {
        var target = Target.Get(toolchain.Target);
        if (buildVolume != null && target.BuildOutput == null) throw new ArgumentException($"Target '{target.Name}' has no build folder to keep.");
        if (install) steps = [.. target.Install, .. steps];
        if (target.Registry is { } spec)
        {
            var registry = PackageRegistry.Find(toolchain.Workspace, spec);
            PackageRegistry.CopyTo(toolchain.Workspace, registry);
            if (spec.Refresh is { } refresh && registry?.Packages is { Count: > 0 } packages)
                steps = [.. steps.Select(step => step.Command.AsSpan().StartsWith(refresh.Command)
                    ? step with { Command = [.. step.Command, .. packages.Select(package => package.Name).Distinct().SelectMany(name => new[] { refresh.Option, name })] } : step)];
        }
        var mounts = WorkspaceMounts.Create(toolchain.Workspace, target.Excluded, writable);
        var image = await engine.PrepareImageAsync(toolchain, version, cancel);
        var container = $"rac-{target.Name}-{Guid.NewGuid():N}";
        try
        {
            await StartAsync(CreateArguments(toolchain, target, container, image, mounts, buildVolume), container, cancel);
            if (buildVolume != null && await UsersAsync(buildVolume, container, cancel) is { Length: > 0 } users)
            {
                messages.WriteLine($"{string.Join(", ", users)} still uses the build volume {buildVolume}. This run builds from the start in its own container.");
                await engine.RequireAsync("Removing the container", cancel, "rm", "--force", "--volumes", container);
                await StartAsync(CreateArguments(toolchain, target, container, image, mounts, null), container, cancel);
            }
            // Each call to the engine takes most of a second on Windows, so the tools are checked at the same time.
            var found = await Task.WhenAll(target.Tools.Select(probe => engine.TryAsync(cancel, ["exec", container, .. probe.Command])));
            foreach (var (probe, result) in target.Tools.Zip(found))
                if (probe.Check(version, result.ExitCode, result.Output) is { } problem)
                    throw new ToolchainException($"Image {image} cannot run version '{version}': {problem}. Change the image, or add the tool with 'setup' or 'build'.");

            var outcome = new RunResult(0, true);
            foreach (var step in steps)
            {
                messages.WriteLine($"> {string.Join(' ', step.Command)}");
                var exitCode = await engine.ShowAsync(cancel, ["exec", .. (step.Interactive ? new[] { Interactive } : []), "--workdir", WorkspaceMounts.Folder, container, .. step.Command]);
                if (exitCode == 0) continue;
                // 137 is 128 + SIGKILL. Nothing here sends that signal, so the system most likely ran out of memory.
                if (exitCode == 137) messages.WriteLine($"The command was killed. The engine has {Machine.Size(engine.Memory)} of memory, which may be too little.");
                if (outcome.ExitCode == 0) outcome = new(exitCode, step.IsCheck);
                if (!step.IsCheck) break;
            }
            return outcome;
        }
        finally
        {
            // This also runs after Ctrl+C, so it ignores the cancelled token. The name is ours, so a half-created container is found too.
            if (engine.WritesAsRoot) await ReturnOwnershipAsync(container, mounts);
            var removed = await engine.TryAsync(CancellationToken.None, "rm", "--force", "--volumes", container);
            if (removed.ExitCode != 0 && !removed.Error.Contains("no such container", StringComparison.OrdinalIgnoreCase))
                messages.WriteLine($"Warning: container {container} was not removed: {ContainerEngine.FirstLine(removed.Error)}");
        }
    }

    /// <summary>
    /// Runs the target's install steps with the folders that they fill writable on the host, such as node_modules, so that
    /// editors find the dependencies there. Other runs do not see these folders and make their own. The links in them are
    /// listed for <see cref="HostLinks.RestoreAsync"/>.
    /// </summary>
    public Task<RunResult> InstallAsync(Toolchain toolchain, string version, CancellationToken cancel)
    {
        var target = Target.Get(toolchain.Target);
        var folders = target.Installed ?? [];
        if (folders.Length == 0) throw new ArgumentException($"Target '{target.Name}' installs nothing into the workspace.");
        foreach (var folder in folders) Directory.CreateDirectory(Path.Combine(toolchain.Workspace, folder));
        if (File.Exists(Path.Combine(toolchain.Workspace, HostLinks.List))) File.Delete(Path.Combine(toolchain.Workspace, HostLinks.List));
        return RunAsync(toolchain, version, [HostLinks.ListStep(folders)], folders, cancel, install: true);
    }

    private async Task StartAsync(string[] create, string container, CancellationToken cancel)
    {
        await engine.RequireAsync("Creating the container", cancel, create);
        await engine.RequireAsync("Starting the container", cancel, "start", container);
    }

    /// <summary>The other running containers that mount a volume, once they have had time to stop. An engine that cannot list them is not trusted.</summary>
    private async Task<string[]> UsersAsync(string volume, string container, CancellationToken cancel)
    {
        for (var check = 1; ; check++)
        {
            var listed = await engine.TryAsync(cancel, "ps", "--filter", "volume=" + volume, "--format", "{{.Names}}");
            if (listed.ExitCode != 0) return [$"A container that {engine.Name} cannot list ({ContainerEngine.FirstLine(listed.Error)})"];
            var users = listed.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(name => name != container).ToArray();
            // A server that is closing, as when the editor reloads, releases it within seconds.
            if (users.Length == 0 || check == VolumeChecks) return users;
            if (check == 1) messages.WriteLine($"Waiting for {string.Join(", ", users)} to release the build volume {volume}.");
            await Pause(cancel);
        }
    }

    private string[] CreateArguments(Toolchain toolchain, Target target, string container, string image, IEnumerable<Mount> mounts, string? buildVolume)
    {
        List<string> arguments = ["create", "--name", container, "--label", ContainerEngine.Label, "--pull", "never", "--stop-timeout", "0",
            // SELinux would otherwise hide the mounts, or need new labels on the user's files.
            "--user", "0:0", "--security-opt", "label=disable", "--workdir", WorkspaceMounts.Folder];
        if (toolchain.Arch.Value is { } arch) arguments.AddRange(["--platform", "linux/" + arch]);
        foreach (var mount in mounts) arguments.AddRange(["--mount", mount.Argument]);
        foreach (var cache in target.Caches) arguments.AddRange(["--volume", $"{cache.Volume}:{cache.Path}", "--env", $"{cache.Variable}={cache.Path}"]);
        if (buildVolume != null) arguments.AddRange(["--volume", $"{buildVolume}:{WorkspaceMounts.Folder}/{target.BuildOutput}"]);
        // A volume without a name is empty, and goes away with the container. It needs the folder to exist in the sources.
        foreach (var folder in target.Scratch ?? [])
            if (Directory.Exists(Path.Combine(toolchain.Workspace, folder))) arguments.AddRange(["--volume", $"{WorkspaceMounts.Folder}/{folder}"]);
        foreach (var variable in target.Variables ?? []) arguments.AddRange(["--env", variable]);
        foreach (var name in toolchain.Env.Value)
            if (Environment.GetEnvironmentVariable(name) == null) messages.WriteLine($"Warning: {name} is not set on this computer ({toolchain.Env.Source}).");
            else arguments.AddRange(["--env", name]); // The engine reads the value itself, so it never appears on a command line.
        return [.. arguments, "--entrypoint", "sleep", image, "infinity"];
    }

    /// <summary>Gives new files to whoever owns the workspace, instead of root.</summary>
    private async Task ReturnOwnershipAsync(string container, IEnumerable<Mount> mounts)
    {
        var list = mounts.ToList();
        if (list.FirstOrDefault(m => m.ReadOnly) is not { } reference) return;
        await engine.TryAsync(CancellationToken.None, ["exec", container, "sh", "-c", "owner=$(stat -c %u:%g \"$1\") && shift && chown -R \"$owner\" \"$@\"", "sh",
            reference.Target, .. list.Where(m => !m.ReadOnly).Select(m => m.Target)]);
    }
}
