using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace RaC.Toolchain;

/// <summary>One version of a language: an image to pull, or a Containerfile to build, with optional setup commands.</summary>
public sealed record ImageSpec
{
    public string? Image { get; init; }
    public string? Digest { get; init; }
    public string? Build { get; init; }
    public string[]? Setup { get; init; }
}

public record ToolchainOptions
{
    public string[]? Platforms { get; init; }
    public string? Default { get; init; }
    public Dictionary<string, ImageSpec>? Versions { get; init; }
    public string? Pull { get; init; }
    public string? Arch { get; init; }
    public string[]? Env { get; init; }

    internal void Check()
    {
        foreach (var platform in Platforms ?? [])
            Require(platform is "linux" or "windows", $"unknown platform '{platform}'. Use linux or windows.");
        Require(Platforms is not { Length: 0 }, "'platforms' is empty.");
        Require(Pull is null or "missing" or "always" or "never", $"unknown pull policy '{Pull}'. Use missing, always or never.");
        Require(Arch is null || Regex.IsMatch(Arch, "^[a-z0-9]+(/v[0-9]+)?$"), $"'{Arch}' is not an architecture. Write it like amd64 or arm64.");
        foreach (var name in Env ?? [])
            Require(Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]*$"), $"'env' holds names of host variables, not values. '{name.Split('=')[0]}' is not a name.");
        Require(Versions is not { Count: 0 }, "'versions' is empty.");
        foreach (var (key, spec) in Versions ?? [])
        {
            Require(Regex.IsMatch(key, "^[A-Za-z0-9][A-Za-z0-9_.-]*$"), $"'{key}' is not a valid version name.");
            Require(spec.Image is null != spec.Build is null, $"version '{key}' needs either 'image' or 'build'.");
            if (spec.Image != null) CheckImage(spec.Image);
            Require(spec.Digest is null || spec.Image != null, $"version '{key}': 'digest' needs 'image'. Pin the images inside the Containerfile instead.");
            Require(spec.Digest is null || Regex.IsMatch(spec.Digest, "^sha256:[0-9a-f]{64}$"), $"version '{key}': '{spec.Digest}' is not a digest.");
            Require(spec.Build is null || !Path.IsPathRooted(spec.Build), $"version '{key}': 'build' must be relative to this file.");
        }
    }

    internal static void CheckImage(string image) =>
        Require(Regex.IsMatch(image, @"^[a-z0-9][A-Za-z0-9._:/-]*:[A-Za-z0-9_][A-Za-z0-9_.-]*$"), $"'{image}' is not an image name with a tag.");

    private static void Require(bool valid, string message)
    {
        if (!valid) throw new InvalidDataException(message);
    }
}

/// <summary>
/// rac.toolchain.json. A workspace's file names its target. A file with 'targets' holds shared defaults for the repository.
/// </summary>
public sealed record ToolchainFile : ToolchainOptions
{
    public const string FileName = "rac.toolchain.json";
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    [JsonPropertyName("$schema")] public string? Schema { get; init; }
    public string? Target { get; init; }
    /// <summary>The products of this workspace that rac publish puts in the local registry, by their package names.</summary>
    public string[]? Publish { get; init; }
    public Dictionary<string, ToolchainOptions>? Targets { get; init; }

    public static ToolchainFile Read(string path) => Parse(File.ReadAllText(path), path);

    public static ToolchainFile Parse(string text, string path)
    {
        try
        {
            var file = JsonSerializer.Deserialize<ToolchainFile>(text, Json) ?? throw new InvalidDataException("the file is empty.");
            if (file.Target is null == file.Targets is null) throw new InvalidDataException("set either 'target' (a workspace) or 'targets' (shared defaults).");
            if (file.Publish != null && file.Target == null) throw new InvalidDataException("'publish' belongs to a workspace, so it needs 'target'.");
            // Names become command-line arguments, so one must never look like an option.
            foreach (var name in file.Publish ?? [])
                if (!Regex.IsMatch(name, @"\A(@?[A-Za-z0-9][A-Za-z0-9_.-]*/)?[A-Za-z0-9][A-Za-z0-9_.-]*\z")) throw new InvalidDataException($"'publish' holds '{name}', which is not a package name.");
            file.Check();
            foreach (var options in file.Targets?.Values ?? Enumerable.Empty<ToolchainOptions>()) options.Check();
            return file;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException($"{path}: {error.Message}");
        }
    }
}

/// <summary>What runs for one workspace: its target, versions and images, each with its source.</summary>
public sealed record Toolchain(string Workspace, string Target, Setting<string[]> Platforms, Setting<string> Default,
    Setting<Dictionary<string, ImageSpec>> Versions, string BuildDirectory, Setting<string> Pull, Setting<string?> Arch, Setting<string[]> Env, string[] Publish)
{
    /// <summary>The version name used for an image given with --image.</summary>
    public const string CustomVersion = "custom";

    public static Toolchain Resolve(string current, string? workspace, string? target, Overrides overrides)
    {
        var start = Path.GetFullPath(workspace ?? current);
        if (!Directory.Exists(start)) throw new ArgumentException($"No workspace directory {start}.");
        var ownPath = Repository.FindUp(start, ToolchainFile.FileName, path => ToolchainFile.Read(path).Target != null);
        // An explicit directory without its own file is a workspace too, as long as --target says what it is.
        if (workspace != null && ownPath != null && Path.GetDirectoryName(ownPath) != start) ownPath = null;
        var own = ownPath == null ? null : ToolchainFile.Read(ownPath);
        var rootPath = Repository.FindUp(start, ToolchainFile.FileName, path => ToolchainFile.Read(path).Targets != null);
        var root = rootPath == null ? null : ToolchainFile.Read(rootPath);

        if (own != null && target != null && target != own.Target)
        {
            if (workspace != null) throw new ArgumentException($"{ownPath} is a {own.Target} workspace, not {target}.");
            (own, ownPath) = (null, null);
        }
        // Inside the repository, its only target is the obvious one. A directory that was named must say what it is.
        target ??= own?.Target ?? (workspace == null && root?.Targets is { Count: 1 } only ? only.Keys.Single() : null);
        if (target == null)
            throw new ArgumentException(root == null ? $"No {ToolchainFile.FileName} for {start}. Create one, or give --workspace."
                : $"Choose a target with --target: {string.Join(", ", root.Targets!.Keys)}.");
        var shared = root?.Targets?.GetValueOrDefault(target);
        if (own == null && shared == null && overrides.Image == null)
            throw new ArgumentException($"No images are configured for target '{target}'. Add its versions to {ToolchainFile.FileName}, or give --image.");
        var directory = ownPath != null ? Path.GetDirectoryName(ownPath)! : workspace != null || rootPath == null ? start : Path.GetDirectoryName(rootPath)!;

        var rootDirectory = Path.GetDirectoryName(rootPath) ?? directory;
        (string Source, string Directory, ToolchainOptions? Options)[] layers =
            [(ownPath ?? "", directory, own), ($"{rootPath} ({target})", rootDirectory, shared), (rootPath ?? "", rootDirectory, root)];
        Setting<T> Pick<T>(Func<ToolchainOptions, T?> read, T fallback)
        {
            foreach (var (source, _, options) in layers)
                if (options != null && read(options) is { } value) return new(value, source);
            return new(fallback, "default");
        }

        var versions = Pick(o => o.Versions, []);
        // A default can choose among inherited versions, but one that is further away than the versions is about other versions.
        var defining = Array.FindIndex(layers, l => l.Options?.Versions != null);
        var chosen = layers.Take(defining + 1).FirstOrDefault(l => l.Options?.Default != null);
        var standard = chosen.Options?.Default is { } key ? new Setting<string>(key, chosen.Source)
            : new(versions.Value.Count == 1 ? versions.Value.Keys.Single() : "", "default");
        if (overrides.Image != null)
        {
            ToolchainOptions.CheckImage(overrides.Image);
            versions = new(new() { [overrides.Version ?? CustomVersion] = new() { Image = overrides.Image } }, "--image");
            standard = new(overrides.Version ?? CustomVersion, "--image");
        }
        else if (overrides.Version != null) standard = new(overrides.Version, "--version");
        if (!versions.Value.ContainsKey(standard.Value))
            throw new ArgumentException($"{(standard.Value.Length == 0 ? "No default version is set" : $"Unknown version '{standard.Value}'")} for target '{target}'. " +
                $"Available: {string.Join(", ", versions.Value.Keys)}.");

        var platforms = Pick(o => o.Platforms, ["linux"]);
        if (overrides.Platform != null)
        {
            if (overrides.Platform is not ("linux" or "windows")) throw new ArgumentException($"Unknown platform '{overrides.Platform}'. Use linux or windows.");
            platforms = new([overrides.Platform], "--platform");
        }
        return new(directory, target, platforms, standard, versions, defining < 0 ? directory : layers[defining].Directory,
            Pick(o => o.Pull, "missing"), Pick(o => o.Arch, (string?)null), Pick(o => o.Env, []), own?.Publish ?? []);
    }
}
