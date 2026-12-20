using System.Diagnostics;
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

    // The file that an interactive step, such as a language server, writes when it ends.
    private const string Ended = "/tmp/rac-ended";

    // What the container runs while it waits for the steps. Once an interactive step has ended, the runner removes the
    // container at once. When the runner itself was stopped, as when a debugger kills the editor's process tree, the
    // container stops itself a moment later, and --rm removes it, so that it does not keep the build volume from the next
    // server.
    private const string Wait = $"while sleep 1; do if [ -e {Ended} ]; then sleep 10; exit 0; fi; done";

    // In a kept build: the fingerprint of the last build whose steps all succeeded, and the image that ran them.
    private const string FingerprintFile = ".rac-fingerprint";

    // Exits with 0 when the file holds $2; with 1 when it holds another, and removes it, as the build is about to change; with 2 when there is none.
    private const string CompareFingerprint = """old=$(cat "$1" 2>/dev/null) || exit 2; [ "$old" = "$2" ] && exit 0; rm -f "$1"; exit 1""";
    private const string KeepFingerprint = """printf '%s\n' "$2" > "$1" """;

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

    /// <summary>
    /// The named volume that keeps one of the target's <see cref="Target.Scratch"/> folders with a kept build, such as
    /// rac-build-rac-net11.0-1a2b3c4d5e6f-registries-nuget-feed for Registries/.nuget/feed.
    /// </summary>
    public static string ScratchVolume(string buildVolume, string folder) =>
        $"{buildVolume}-{System.Text.RegularExpressions.Regex.Replace(folder.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-')}";

    /// <param name="writable">Files or folders of the workspace that the steps may change. The rest is read-only.</param>
    /// <param name="install">Whether the target's install steps run first, so that the steps find the workspace's dependencies.</param>
    /// <param name="buildVolume">
    /// A named volume that keeps the target's <see cref="Target.BuildOutput"/> from one run to the next, such as
    /// <see cref="BuildVolume"/>. Two builds in one folder would break each other: while another container uses the volume,
    /// the run waits for it, then builds in a folder of its own container instead. The target's scratch folders are kept
    /// with it, each in its <see cref="ScratchVolume"/>.
    /// </param>
    /// <param name="fingerprint">
    /// With <paramref name="buildVolume"/>: a digest of what the steps that are not interactive read, such as a
    /// <see cref="BuildFingerprint"/>. When the volume holds the same one, from a run of the same image whose steps all
    /// succeeded, those steps are skipped. Otherwise the volume forgets the one it holds, and keeps this one once those steps
    /// all succeed.
    /// </param>
    public async Task<RunResult> RunAsync(Toolchain toolchain, string version, IReadOnlyList<Step> steps, IReadOnlyList<string> writable, CancellationToken cancel,
        bool install = false, string? buildVolume = null, string? fingerprint = null)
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
        var clock = Stopwatch.StartNew();
        var image = await engine.PrepareImageAsync(toolchain, version, cancel);
        messages.WriteLine($"Image {image} ready in {Seconds(clock)}.");
        var container = $"rac-{target.Name}-{Guid.NewGuid():N}";
        try
        {
            await StartAsync(CreateArguments(toolchain, target, container, image, mounts, buildVolume), container, cancel);
            if (buildVolume != null && await UsersAsync(buildVolume, container, cancel) is { Length: > 0 } users)
            {
                messages.WriteLine($"{string.Join(", ", users)} still uses the build volume {buildVolume}. This run builds from the start in its own container.");
                await engine.RequireAsync("Removing the container", cancel, "rm", "--force", "--volumes", container);
                buildVolume = null;
                await StartAsync(CreateArguments(toolchain, target, container, image, mounts, null), container, cancel);
            }
            // Each call to the engine takes most of a second on Windows, so the tools and the last build are checked at the same time.
            clock.Restart();
            var file = $"{WorkspaceMounts.Folder}/{target.BuildOutput}/{FingerprintFile}";
            var compared = buildVolume != null && fingerprint != null ? $"{fingerprint} {image}" : null;
            var probing = Task.WhenAll(target.Tools.Select(probe => engine.TryAsync(cancel, ["exec", container, .. probe.Command])));
            var comparing = compared == null ? null : engine.TryAsync(cancel, "exec", container, "sh", "-c", CompareFingerprint, "sh", file, compared);
            var found = await probing;
            var comparison = comparing == null ? null : await comparing;
            messages.WriteLine($"Checked the tools{(comparison == null ? "" : " and the last build")} in {Seconds(clock)}.");
            foreach (var (probe, result) in target.Tools.Zip(found))
                if (probe.Check(version, result.ExitCode, result.Output) is { } problem)
                    throw new ToolchainException($"Image {image} cannot run version '{version}': {problem}. Change the image, or add the tool with 'setup' or 'build'.");
            if (comparison != null)
                messages.WriteLine(comparison.ExitCode switch
                {
                    0 => $"Nothing that the build reads changed since the last one (fingerprint {fingerprint}): its steps are skipped.",
                    1 => $"What the build reads changed since the last one (fingerprint {fingerprint} now): it runs again.",
                    2 => "The build volume holds no build that finished: the build runs.",
                    _ => $"The fingerprint of the last build cannot be read ({ContainerEngine.FirstLine(comparison.Error)}): the build runs."
                });
            var skip = comparison?.ExitCode == 0;
            var keep = comparison != null && !skip;

            var outcome = new RunResult(0, true);
            foreach (var step in steps)
            {
                if (skip && !step.Interactive) continue;
                if (keep && step.Interactive)
                {
                    keep = false;
                    if (outcome.ExitCode == 0) await KeepAsync(container, file, compared!, cancel);
                }
                var shown = step.Label ?? string.Join(' ', step.Command);
                messages.WriteLine($"> {shown}");
                clock.Restart();
                string[] command = step.Interactive ? ["sh", "-c", $"\"$@\"; code=$?; touch {Ended}; exit $code", "sh", .. step.Command] : step.Command;
                var exitCode = await engine.ShowAsync(cancel, ["exec", .. (step.Interactive ? new[] { Interactive } : []), "--workdir", WorkspaceMounts.Folder, container, .. command]);
                // A language server's step lasts as long as the editor, so only the others are timed.
                if (!step.Interactive) messages.WriteLine($"  {Seconds(clock)}");
                if (exitCode == 0) continue;
                // The step's own output can be long, so this line says which one failed, for a reader and for scripts.
                messages.WriteLine($"Failed with exit code {exitCode}: {shown}");
                // 137 is 128 + SIGKILL. Nothing here sends that signal, so the system most likely ran out of memory.
                if (exitCode == 137) messages.WriteLine($"The command was killed. The engine has {Machine.Size(engine.Memory)} of memory, which may be too little.");
                if (outcome.ExitCode == 0) outcome = new(exitCode, step.IsCheck);
                if (!step.IsCheck) break;
            }
            if (keep && outcome.ExitCode == 0) await KeepAsync(container, file, compared!, cancel);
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
        var clock = Stopwatch.StartNew();
        await engine.RequireAsync("Creating the container", cancel, create);
        await engine.RequireAsync("Starting the container", cancel, "start", container);
        messages.WriteLine($"Container {container} started in {Seconds(clock)}.");
    }

    // Steps that are skipped when the volume holds the same fingerprint must have all succeeded with it.
    private async Task KeepAsync(string container, string file, string fingerprint, CancellationToken cancel)
    {
        var kept = await engine.TryAsync(cancel, "exec", container, "sh", "-c", KeepFingerprint, "sh", file, fingerprint);
        messages.WriteLine(kept.ExitCode == 0 ? "The build volume keeps the fingerprint of this build, for the next start."
            : $"Warning: the build volume does not keep the fingerprint of this build ({ContainerEngine.FirstLine(kept.Error)}), so the next start builds again.");
    }

    private static string Seconds(Stopwatch clock) => $"{clock.Elapsed.TotalSeconds:0.0} s";

    /// <summary>The other running containers that mount a volume, once they have had time to stop. An engine that cannot list them is not trusted.</summary>
    private async Task<string[]> UsersAsync(string volume, string container, CancellationToken cancel)
    {
        var clock = Stopwatch.StartNew();
        for (var check = 1; ; check++)
        {
            var listed = await engine.TryAsync(cancel, "ps", "--filter", "volume=" + volume, "--format", "{{.Names}}");
            if (listed.ExitCode != 0) return [$"A container that {engine.Name} cannot list ({ContainerEngine.FirstLine(listed.Error)})"];
            var users = listed.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(name => name != container).ToArray();
            if (users.Length == 0 && check > 1) messages.WriteLine($"The build volume {volume} was released after {Seconds(clock)}.");
            // A server that is closing, as when the editor reloads, releases it within seconds.
            if (users.Length == 0 || check == VolumeChecks) return users;
            if (check == 1) messages.WriteLine($"Waiting for {string.Join(", ", users)} to release the build volume {volume}.");
            await Pause(cancel);
        }
    }

    private string[] CreateArguments(Toolchain toolchain, Target target, string container, string image, IEnumerable<Mount> mounts, string? buildVolume)
    {
        List<string> arguments = ["create", "--name", container, "--label", ContainerEngine.Label, "--pull", "never", "--stop-timeout", "0", "--rm",
            // SELinux would otherwise hide the mounts, or need new labels on the user's files.
            "--user", "0:0", "--security-opt", "label=disable", "--workdir", WorkspaceMounts.Folder];
        if (toolchain.Arch.Value is { } arch) arguments.AddRange(["--platform", "linux/" + arch]);
        foreach (var mount in mounts) arguments.AddRange(["--mount", mount.Argument]);
        foreach (var cache in target.Caches) arguments.AddRange(["--volume", $"{cache.Volume}:{cache.Path}", "--env", $"{cache.Variable}={cache.Path}"]);
        if (buildVolume != null) arguments.AddRange(["--volume", $"{buildVolume}:{WorkspaceMounts.Folder}/{target.BuildOutput}"]);
        // A volume without a name is empty, and goes away with the container. It needs the folder to exist in the sources. A
        // kept build keeps them too, such as the registry that it publishes products to: otherwise each run publishes
        // them again, and builds again every project that uses them.
        foreach (var folder in target.Scratch ?? [])
            if (Directory.Exists(Path.Combine(toolchain.Workspace, folder)))
                arguments.AddRange(["--volume", (buildVolume == null ? "" : ScratchVolume(buildVolume, folder) + ":") + $"{WorkspaceMounts.Folder}/{folder}"]);
        foreach (var variable in target.Variables ?? []) arguments.AddRange(["--env", variable]);
        foreach (var name in toolchain.Env.Value)
            if (Environment.GetEnvironmentVariable(name) == null) messages.WriteLine($"Warning: {name} is not set on this computer ({toolchain.Env.Source}).");
            else arguments.AddRange(["--env", name]); // The engine reads the value itself, so it never appears on a command line.
        return [.. arguments, "--entrypoint", "sh", image, "-c", Wait];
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
