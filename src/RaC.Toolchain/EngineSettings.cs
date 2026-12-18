using System.Globalization;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace RaC.Toolchain;

/// <summary>A resolved value and where it came from.</summary>
public sealed record Setting<T>(T Value, string Source);

/// <summary>Values given on the command line. They win over every file.</summary>
public sealed record Overrides(string? Engine = null, string? Machine = null, string? Image = null,
    string? Version = null, string? Platform = null);

/// <summary>The virtual machine that containers run in: a Podman machine or a Docker context.</summary>
public sealed record MachineSettings
{
    public string? Name { get; init; }
    public int? Cpus { get; init; }
    public string? Memory { get; init; }
    public string? Disk { get; init; }
    public bool? Rootful { get; init; }
    public string? Provider { get; init; }

    public static long ParseSize(string text)
    {
        var match = Regex.Match(text, "^([1-9][0-9]{0,6})(MiB|GiB)$");
        if (!match.Success) throw new InvalidDataException($"'{text}' is not a size. Write it like 8GiB or 512MiB.");
        return long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) << (match.Groups[2].Value == "GiB" ? 30 : 20);
    }
}

/// <summary>
/// .container.yaml: the engine, and the machine it uses. It says where containers run, not what they run. Next to it,
/// .container.local.yaml, which Git ignores, changes it key by key on one computer.
/// </summary>
public sealed record ContainerFile
{
    public const string FileName = ".container.yaml";
    public const string LocalFileName = ".container.local.yaml";

    /// <summary>The format of the file. Optional: this RaC reads format 1.</summary>
    public int? Schema { get; init; }

    public string? Engine { get; init; }

    /// <summary>Written as a mapping, or as the machine's name alone: machine: my-machine.</summary>
    public MachineSettings? Machine { get; init; }

    /// <param name="local">A local file changes another one, so it may leave the engine out.</param>
    public static ContainerFile Read(string path, bool local = false) => Parse(File.ReadAllText(path), path, local);

    public static ContainerFile Parse(string text, string path, bool local = false)
    {
        ContainerFile? file;
        try
        {
            file = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance)
                .WithNodeDeserializer(new MachineName(), where => where.Before<YamlDotNet.Serialization.NodeDeserializers.ScalarNodeDeserializer>())
                .WithDuplicateKeyChecking().Build().Deserialize<ContainerFile?>(text);
        }
        catch (YamlException error)
        {
            throw new InvalidDataException($"{path}:{error.Start.Line}: {error.InnerException?.Message ?? error.Message}");
        }
        file ??= new();
        if (file.Schema is { } schema && schema != 1) throw new InvalidDataException($"{path}: written for schema {schema}, but this RaC reads schema 1.");
        if (file.Engine is null && !local) throw new InvalidDataException($"{path}: 'engine' is missing. Set it to podman or docker.");
        if (file.Engine is not null) EngineSettings.CheckEngine(file.Engine, path);
        if (file.Machine is { } machine)
            try
            {
                if (machine.Cpus < 1) throw new InvalidDataException("'cpus' must be at least 1.");
                if (machine.Memory != null) MachineSettings.ParseSize(machine.Memory);
                if (machine.Disk != null) MachineSettings.ParseSize(machine.Disk);
                EngineSettings.CheckName(machine.Name);
                EngineSettings.CheckName(machine.Provider);
            }
            catch (InvalidDataException error) { throw new InvalidDataException($"{path}: {error.Message}"); }
        return file;
    }

    /// <summary>This file, changed key by key by a local one. The machine stays only if the engine does.</summary>
    public ContainerFile With(ContainerFile local)
    {
        var engine = local.Engine ?? Engine;
        var machine = engine == Engine ? Machine : null;
        return new()
        {
            Schema = local.Schema ?? Schema,
            Engine = engine,
            Machine = local.Machine is not { } mine ? machine : machine is null ? mine : new()
            {
                Name = mine.Name ?? machine.Name,
                Cpus = mine.Cpus ?? machine.Cpus,
                Memory = mine.Memory ?? machine.Memory,
                Disk = mine.Disk ?? machine.Disk,
                Rootful = mine.Rootful ?? machine.Rootful,
                Provider = mine.Provider ?? machine.Provider
            }
        };
    }

    // machine: name is short for machine: { name: name }.
    private sealed class MachineName : INodeDeserializer
    {
        public bool Deserialize(IParser reader, Type expectedType, Func<IParser, Type, object?> nestedObjectDeserializer, out object? value, ObjectDeserializer rootDeserializer)
        {
            if (expectedType == typeof(MachineSettings) && reader.Accept<YamlDotNet.Core.Events.Scalar>(out var scalar) && scalar.Value.Length > 0)
            {
                reader.MoveNext();
                value = new MachineSettings { Name = scalar.Value };
                return true;
            }
            value = null;
            return false;
        }
    }
}

/// <summary>
/// The engine and machine to use for a directory. The nearest folder with .container.yaml or .container.local.yaml
/// applies: the local file changes the other key by key.
/// </summary>
public sealed record EngineSettings(Setting<string?> Engine, Setting<MachineSettings?> Machine)
{
    public static readonly string[] Engines = ["podman", "docker"];

    public static EngineSettings Resolve(string directory, Overrides overrides, Func<string, string?> environment)
    {
        var folder = Repository.FindUp(directory, ContainerFile.FileName, ContainerFile.LocalFileName);
        var (path, shared) = Load(folder, ContainerFile.FileName, local: false);
        var (local, mine) = Load(folder, ContainerFile.LocalFileName, local: true);
        var file = shared is null ? mine : mine is null ? shared : shared.With(mine);
        if (file is { Engine: null }) throw new InvalidDataException($"{local}: 'engine' is missing, and no {ContainerFile.FileName} beside it gives one.");
        // Each value names the file it came from.
        var engine = First(("--engine", overrides.Engine), ("RAC_ENGINE", environment("RAC_ENGINE")), (mine?.Engine != null ? local! : path ?? "", file?.Engine));
        if (engine.Value != null) CheckEngine(engine.Value, engine.Source);

        // A Podman machine name means nothing to Docker, so the file's machine goes with the file's engine only.
        var machine = file?.Machine != null && engine.Value == file.Engine
            ? new Setting<MachineSettings?>(file.Machine, mine?.Machine != null ? local! : path!) : new(null, "default");
        var name = First(("--machine", overrides.Machine), ("RAC_MACHINE", environment("RAC_MACHINE")));
        if (name.Value != null)
        {
            CheckName(name.Value);
            machine = new((machine.Value ?? new()) with { Name = name.Value }, name.Source);
        }
        return new(engine, machine);
    }

    private static (string? Path, ContainerFile? File) Load(string? folder, string name, bool local)
    {
        var path = folder == null ? null : Path.Combine(folder, name);
        return path != null && File.Exists(path) ? (path, ContainerFile.Read(path, local)) : (null, null);
    }

    internal static void CheckEngine(string engine, string source)
    {
        if (!Engines.Contains(engine)) throw new InvalidDataException($"{source}: unknown engine '{engine}'. Use podman or docker.");
    }

    // Names become command-line arguments, so one must never look like an option.
    internal static void CheckName(string? name)
    {
        if (name != null && !Regex.IsMatch(name, "^[A-Za-z0-9][A-Za-z0-9_.-]*$")) throw new InvalidDataException($"'{name}' is not a valid name.");
    }

    internal static Setting<string?> First(params (string Source, string? Value)[] values)
    {
        foreach (var (source, value) in values)
            if (!string.IsNullOrEmpty(value)) return new(value, source);
        return new(null, "default");
    }
}

internal static class Repository
{
    /// <summary>Finds the nearest folder with this name, without leaving the Git repository.</summary>
    public static string? FindFolderUp(string directory, string name)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(directory)); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, name);
            if (Directory.Exists(path)) return path;
            if (Path.Exists(Path.Combine(dir.FullName, ".git"))) return null;
        }
        return null;
    }

    /// <summary>Finds the nearest folder that holds one of these files, without leaving the Git repository.</summary>
    public static string? FindUp(string directory, string name, string other)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(directory)); dir != null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, name)) || File.Exists(Path.Combine(dir.FullName, other))) return dir.FullName;
            if (Path.Exists(Path.Combine(dir.FullName, ".git"))) return null;
        }
        return null;
    }

    /// <summary>Finds the nearest file with this name, without leaving the Git repository.</summary>
    public static string? FindUp(string directory, string name, Predicate<string>? accept = null)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(directory)); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, name);
            if (File.Exists(path) && accept?.Invoke(path) != false) return path;
            if (Path.Exists(Path.Combine(dir.FullName, ".git"))) return null;
        }
        return null;
    }
}
