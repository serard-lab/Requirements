using System.Text.RegularExpressions;

namespace RaC.Toolchain;

/// <param name="Source">A path on the host.</param>
/// <param name="Target">A path in the container.</param>
public sealed record Mount(string Source, string Target, bool ReadOnly)
{
    /// <summary>The --mount form works with Windows drive letters, which the shorter --volume form confuses with its separator.</summary>
    public string Argument => Source.Contains(',')
        ? throw new ArgumentException($"Container engines cannot mount {Source}, because its path has a comma.")
        : $"type=bind,source={Source},target={Target}{(ReadOnly ? ",readonly" : "")}";
}

/// <summary>
/// Shows a workspace to a container. Its files are read-only and only .rac, the output folder, is writable.
/// The folder that holds them belongs to the container, so dependencies and build files stay there and never
/// mix with those of the host.
/// </summary>
public static class WorkspaceMounts
{
    /// <summary>The workspace's folder in the container.</summary>
    public const string Folder = "/work";
    /// <summary>The writable output folder, relative to the workspace.</summary>
    public const string Output = ".rac";

    /// <param name="excluded">Names at the top of the workspace that the container must not see, such as node_modules.</param>
    /// <param name="writable">Files or folders of the workspace that the command may change.</param>
    public static List<Mount> Create(string workspace, IReadOnlyList<string> excluded, IReadOnlyList<string> writable)
    {
        var mounts = new List<Mount>();
        foreach (var item in new DirectoryInfo(workspace).EnumerateFileSystemInfos().OrderBy(i => i.Name, StringComparer.Ordinal))
            if (item.Name is not (".git" or Output) && !excluded.Contains(item.Name) && !writable.Contains(item.Name) && !IsDeviceName(item.Name))
                mounts.Add(new(item.FullName, $"{Folder}/{item.Name}", ReadOnly: true));

        // A writable folder can also be inside a read-only one.
        mounts.AddRange(writable.Select(path => new Mount(Locate(workspace, path), $"{Folder}/{path}", ReadOnly: false)));

        var output = Directory.CreateDirectory(Path.Combine(workspace, Output)).FullName;
        mounts.Add(new(output, $"{Folder}/{Output}", ReadOnly: false));
        // The host runs rac from here, so a container must not be able to replace it.
        var programs = Path.Combine(output, "bin");
        if (Directory.Exists(programs)) mounts.Add(new(programs, $"{Folder}/{Output}/bin", ReadOnly: true));
        return mounts;
    }

    /// <summary>Unix tools on Windows can leave a file called NUL, which no Windows program can open or mount.</summary>
    internal static bool IsDeviceName(string name) => Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\..*)?$", RegexOptions.IgnoreCase);

    private static string Locate(string workspace, string path)
    {
        if (path.Contains('\\') || Path.IsPathRooted(path) || path.Split('/') is var parts && (parts.Any(part => part is "" or "." or "..") || parts[0] is ".git" or Output))
            throw new ArgumentException($"--write needs a file or folder of the workspace, written like src/app. '{path}' is not one.");
        var full = Path.GetFullPath(Path.Combine(workspace, path));
        if (!Path.Exists(full)) throw new ArgumentException($"--write {path}: {full} does not exist. Create it first.");
        for (var item = full; item.Length > workspace.Length; item = Path.GetDirectoryName(item)!)
            if (new FileInfo(item).LinkTarget != null) throw new ArgumentException($"--write {path}: {item} is a link, which could lead outside the workspace.");
        return full;
    }
}
