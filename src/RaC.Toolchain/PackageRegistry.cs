using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RaC.Toolchain;

/// <summary>What the runner must know about the local registry of a language.</summary>
/// <param name="Folder">Its folder in Registries, such as .cargo.</param>
/// <param name="Pack">The steps that pack one product. They leave the result in <see cref="PackageRegistry.Packed"/>.</param>
/// <param name="Refresh">A command that keeps old packages in its cache, and the option that names one to read again.</param>
public sealed record RegistrySpec(string Folder, Func<string, Step[]> Pack, (string[] Command, string Option)? Refresh = null);

/// <param name="Name">As the registry's files name it: npm and Composer names have no @ or / there.</param>
public sealed record RegistryPackage(string Name, string Version);

/// <summary>
/// The packages of one language that this repository publishes to itself, in Registries/&lt;language&gt;/feed. Each language
/// has the layout that its package manager reads without a server. A run works on a copy inside the workspace's .rac, so
/// that manifests name one path, on the host and in the container, wherever the workspace is.
/// </summary>
public sealed partial class PackageRegistry
{
    public const string Root = "Registries";
    /// <summary>Where a workspace reads packages, relative to it.</summary>
    public const string Local = WorkspaceMounts.Output + "/registry";
    /// <summary>Where the pack steps leave packages, relative to the workspace.</summary>
    public const string Packed = WorkspaceMounts.Output + "/packages";

    /// <summary>The folder that holds the packages. It may not exist yet.</summary>
    public string Feed { get; }

    private PackageRegistry(string feed) => Feed = feed;

    /// <summary>Finds the registry of a language in the nearest Registries folder, without leaving the Git repository.</summary>
    public static PackageRegistry? Find(string workspace, RegistrySpec spec) =>
        Repository.FindFolderUp(workspace, Root) is { } root ? new(Path.Combine(root, spec.Folder, "feed")) : null;

    public IReadOnlyList<RegistryPackage> Packages => !Directory.Exists(Feed) ? [] :
        [.. Items(Feed).SelectMany(item => item is DirectoryInfo folder && !EntryName().IsMatch(item.Name)
            // PowerShell finds a module in <name>/<version>.
            ? Items(folder.FullName).Select(version => new RegistryPackage(item.Name, version.Name))
            : (EntryName().Match(item.Name) is { Success: true } match ? match : NuGetName().Match(item.Name)) is { Success: true } found
                ? [new(found.Groups[1].Value, found.Groups[2].Value)] : [])];

    /// <summary>Puts a copy of a registry in the workspace, in place of the previous one. Without a registry, the copy is empty.</summary>
    public static void CopyTo(string workspace, PackageRegistry? registry)
    {
        var local = Recreate(workspace, Local);
        if (registry != null && Directory.Exists(registry.Feed))
            foreach (var item in Items(registry.Feed)) Copy(item, Path.Combine(local, item.Name));
    }

    /// <summary>Empties a folder of .rac. A container can write there, so a link is removed and never followed.</summary>
    public static string Recreate(string workspace, string folder)
    {
        var path = Path.GetFullPath(Path.Combine(workspace, folder));
        Delete(path);
        return Directory.CreateDirectory(path).FullName;
    }

    /// <summary>Takes what the pack steps left in the workspace. A version that is already there is replaced.</summary>
    public IReadOnlyList<RegistryPackage> Add(string workspace)
    {
        var packed = Items(Path.Combine(workspace, Packed)).ToArray();
        if (packed.Length == 0) throw new ToolchainException($"The commands left no package in {Packed}.");
        Directory.CreateDirectory(Feed);
        // The registry never holds half a package: each one is complete before it takes its place.
        var staging = Directory.CreateDirectory(Path.Combine(Feed, ".new-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            foreach (var item in packed) Stage(item, staging);
            var added = new PackageRegistry(staging).Packages;
            foreach (var item in Items(staging))
                if (item is DirectoryInfo folder && !EntryName().IsMatch(item.Name))
                    foreach (var version in Items(folder.FullName))
                        Replace(version, Path.Combine(Directory.CreateDirectory(Path.Combine(Feed, item.Name)).FullName, version.Name));
                else Replace(item, Path.Combine(Feed, item.Name));
            return added;
        }
        finally { Delete(staging); }
    }

    private static void Stage(FileSystemInfo item, string staging)
    {
        if (item.Name.EndsWith(".crate", StringComparison.Ordinal)) StageCrate(item, staging);
        else if (item is DirectoryInfo folder && File.Exists(Path.Combine(folder.FullName, "composer.json")))
            Copy(item, Path.Combine(staging, ComposerEntry(Path.Combine(folder.FullName, "composer.json"))));
        else Copy(item, Path.Combine(staging, item.Name));
    }

    /// <summary>Cargo reads unpacked crates, each with the checksum of its archive, which goes into Cargo.lock.</summary>
    private static void StageCrate(FileSystemInfo item, string staging)
    {
        RefuseLink(item);
        using (var archive = new GZipStream(File.OpenRead(item.FullName), CompressionMode.Decompress))
            TarFile.ExtractToDirectory(archive, staging, overwriteFiles: false);
        var crate = Path.Combine(staging, Path.GetFileNameWithoutExtension(item.Name));
        if (!File.Exists(Path.Combine(crate, "Cargo.toml"))) throw new ToolchainException($"{item.Name} does not hold {Path.GetFileName(crate)}/Cargo.toml.");
        foreach (var file in new DirectoryInfo(crate).EnumerateFileSystemInfos("*", SearchOption.AllDirectories)) RefuseLink(file);
        var checksum = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(item.FullName)));
        File.WriteAllText(Path.Combine(crate, ".cargo-checksum.json"), $$"""{"files":{},"package":"{{checksum}}"}""");
    }

    private static string ComposerEntry(string path)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(path));
        string Read(string property) => manifest.RootElement.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!
            : throw new ToolchainException($"The package's composer.json has no '{property}'.");
        var entry = $"{Read("name").Replace('/', '-')}-{Read("version")}";
        return EntryName().IsMatch(entry) ? entry : throw new ToolchainException($"'{entry}' is not the name and version of a package.");
    }

    private static void Replace(FileSystemInfo item, string target)
    {
        Delete(target);
        if (item is DirectoryInfo) Directory.Move(item.FullName, target);
        else File.Move(item.FullName, target);
    }

    private static void Copy(FileSystemInfo item, string target)
    {
        RefuseLink(item);
        if (item is not DirectoryInfo folder)
        {
            File.Copy(item.FullName, target);
            return;
        }
        Directory.CreateDirectory(target);
        foreach (var child in folder.EnumerateFileSystemInfos()) Copy(child, Path.Combine(target, child.Name));
    }

    private static void RefuseLink(FileSystemInfo item)
    {
        if (item.LinkTarget != null) throw new ToolchainException($"{item.FullName} is a link. A package must hold its own files.");
    }

    private static void Delete(string path)
    {
        if (File.Exists(path) || new FileInfo(path).LinkTarget != null && !Directory.Exists(path)) File.Delete(path);
        else if (Directory.Exists(path)) Directory.Delete(path, recursive: new DirectoryInfo(path).LinkTarget == null);
    }

    // Names that begin with a dot are not packages: .gitkeep, the .gitignore that uv writes, and .new- folders.
    private static IEnumerable<FileSystemInfo> Items(string folder) => !Directory.Exists(folder) ? [] :
        new DirectoryInfo(folder).EnumerateFileSystemInfos().Where(item => item.Name[0] != '.').OrderBy(item => item.Name, StringComparer.Ordinal);

    // result-0.1.0, rac-local-result-0.1.0.tgz or result-0.1.0-py3-none-any.whl.
    [GeneratedRegex(@"\A([A-Za-z0-9_][A-Za-z0-9_.-]*?)-([0-9]+\.[A-Za-z0-9_.+-]*?)(?:\.tgz|-[^-]+-[^-]+-[^-]+\.whl)?\z")]
    private static partial Regex EntryName();

    // Contracts.CSharp.0.1.0.nupkg: NuGet reads a folder of packages, each named by its ID, a dot and its version.
    [GeneratedRegex(@"\A([A-Za-z0-9_][A-Za-z0-9_.-]*?)\.([0-9]+\.[0-9]+\.[0-9]+(?:[-+][A-Za-z0-9_.+-]*)?)\.nupkg\z")]
    private static partial Regex NuGetName();
}
