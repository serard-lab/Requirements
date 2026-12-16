using System.Text.Json;

namespace RaC.Toolchain;

/// <summary>A Podman machine as it really is. Capacity is null while it is unknown.</summary>
public sealed record MachineState(string Name, string Provider, bool Running, bool Rootful, int? Cpus, long? Memory, long Disk);

/// <param name="CanApply">Whether `podman machine set` can change it.</param>
public sealed record MachineDifference(string Setting, string Wanted, string Actual, bool CanApply, string[] Options);

/// <summary>Compares a machine with .container.yaml, and builds the commands that would change it. It runs none of them.</summary>
public static class Machine
{
    private const double GiB = 1 << 30;

    public static bool Exists(string listJson, string name)
    {
        using var list = JsonDocument.Parse(listJson);
        return list.RootElement.EnumerateArray().Any(m => m.GetProperty("Name").GetString() == name);
    }

    /// <summary>Reads `podman machine list` and `podman machine inspect`. WSL records capacity it does not apply, so only the engine knows it.</summary>
    public static MachineState Read(string listJson, string inspectJson, string name, ContainerEngine? engine)
    {
        using var list = JsonDocument.Parse(listJson);
        var listed = list.RootElement.EnumerateArray().Single(m => m.GetProperty("Name").GetString() == name);
        using var inspect = JsonDocument.Parse(inspectJson);
        var machine = inspect.RootElement[0];
        var resources = machine.GetProperty("Resources");
        var provider = listed.GetProperty("VMType").GetString()!;
        var shared = provider == "wsl";
        return new(name, provider, machine.GetProperty("State").GetString() == "running", machine.GetProperty("Rootful").GetBoolean(),
            engine?.Cpus ?? (shared ? null : resources.GetProperty("CPUs").GetInt32()),
            engine?.Memory ?? (shared ? null : resources.GetProperty("Memory").GetInt64() << 20),
            resources.GetProperty("DiskSize").GetInt64() << 30);
    }

    public static List<MachineDifference> Compare(MachineSettings wanted, MachineState actual)
    {
        var differences = new List<MachineDifference>();
        // All WSL systems share one virtual machine, so Podman cannot size its own.
        var sizable = actual.Provider != "wsl";
        if (wanted.Provider is { } provider && provider != actual.Provider)
            differences.Add(new("provider", provider, actual.Provider, false, []));
        if (wanted.Rootful is { } rootful && rootful != actual.Rootful)
            differences.Add(new("rootful", Lower(rootful), Lower(actual.Rootful), true, [$"--rootful={Lower(rootful)}"]));
        differences.AddRange(CompareCapacity(wanted, actual.Cpus, actual.Memory, sizable));
        // Only growing is possible. WSL sizes its disk by itself.
        if (wanted.Disk is { } disk && sizable && MachineSettings.ParseSize(disk) is var size && actual.Disk < size)
            differences.Add(new("disk", disk, Size(actual.Disk), true, ["--disk-size", Round(size / GiB)]));
        return differences;
    }

    /// <summary>More than asked for is fine. Memory has a margin, because a system reports less than its machine was given.</summary>
    public static IEnumerable<MachineDifference> CompareCapacity(MachineSettings wanted, int? cpus, long? memory, bool canApply)
    {
        if (wanted.Cpus > cpus) yield return new("cpus", $"{wanted.Cpus}", $"{cpus}", canApply, ["--cpus", $"{wanted.Cpus}"]);
        if (wanted.Memory is { } text && MachineSettings.ParseSize(text) is var size && memory < size * 0.9)
            yield return new("memory", text, Size(memory.Value), canApply, ["--memory", $"{size >> 20}"]);
    }

    public static string[] CreateCommand(MachineSettings wanted)
    {
        List<string> command = ["machine", "init", "--update-connection=false"];
        if (wanted.Provider != null) command.AddRange(["--provider", wanted.Provider]);
        if (wanted.Cpus is { } cpus) command.AddRange(["--cpus", $"{cpus}"]);
        if (wanted.Memory is { } memory) command.AddRange(["--memory", $"{MachineSettings.ParseSize(memory) >> 20}"]);
        if (wanted.Disk is { } disk) command.AddRange(["--disk-size", Round(MachineSettings.ParseSize(disk) / GiB)]);
        if (wanted.Rootful == true) command.Add("--rootful");
        return [.. command, wanted.Name!];
    }

    /// <summary>The commands that fix what Podman can fix. A machine must be stopped to be changed.</summary>
    public static List<string[]> ApplyCommands(MachineState actual, IEnumerable<MachineDifference> differences)
    {
        var options = differences.Where(d => d.CanApply).SelectMany(d => d.Options).ToArray();
        if (options.Length == 0) return [];
        List<string[]> commands = [["machine", "set", .. options, actual.Name]];
        if (actual.Running) commands = [["machine", "stop", actual.Name], .. commands, ["machine", "start", actual.Name]];
        return commands;
    }

    /// <summary>The lines that give WSL the wanted capacity, or null when it has enough.</summary>
    public static string? WslConfig(MachineSettings wanted, MachineState actual, IEnumerable<MachineDifference> differences)
    {
        var missing = differences.Where(d => d.Setting is "cpus" or "memory").Select(d => d.Setting).ToHashSet();
        if (actual.Provider != "wsl" || missing.Count == 0) return null;
        return "[wsl2]" + (missing.Contains("cpus") ? $"\nprocessors={wanted.Cpus}" : "") +
            (missing.Contains("memory") ? $"\nmemory={MachineSettings.ParseSize(wanted.Memory!) >> 20}MB" : "");
    }

    public static string Size(long bytes) => FormattableString.Invariant($"{bytes / GiB:0.0}GiB");
    private static string Round(double value) => ((long)Math.Ceiling(value)).ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static string Lower(bool value) => value ? "true" : "false";
}
