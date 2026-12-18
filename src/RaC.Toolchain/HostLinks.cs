namespace RaC.Toolchain;

/// <summary>
/// The links that an install makes in the folders that rac install writes to the host, such as npm's links to the
/// packages of the workspace. A Linux container on Windows makes WSL links there, which Windows programs cannot follow,
/// so rac lists them in the container and makes them again on the host: a junction for a folder, a copy for a file.
/// </summary>
public static class HostLinks
{
    /// <summary>The list, relative to the workspace: one link a line, its path, a tab, then its target.</summary>
    public const string List = WorkspaceMounts.Output + "/install-links.tsv";

    /// <summary>The step that writes the list in the container. It finds nothing when a folder holds no link.</summary>
    public static Step ListStep(IReadOnlyList<string> folders) =>
        new(false, "sh", "-c", $"find {string.Join(' ', folders.Select(folder => $"'{folder}'"))} -type l -printf '%p\\t%l\\n' > {List}");

    /// <summary>The links of the list, each with the path of its target in the workspace, or null when it points outside.</summary>
    public static IEnumerable<(string Link, string? Target)> Read(string workspace)
    {
        var list = Path.Combine(workspace, List);
        if (!File.Exists(list)) yield break;
        var root = Path.GetFullPath(workspace);
        foreach (var line in File.ReadLines(list))
        {
            if (line.Split('\t') is not [var link, var target]) continue;
            var path = Path.GetFullPath(Path.Combine(root, link));
            if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
            // The container sees the workspace in /work.
            var resolved = target.StartsWith(WorkspaceMounts.Folder + "/", StringComparison.Ordinal)
                ? Path.GetFullPath(Path.Combine(root, target[(WorkspaceMounts.Folder.Length + 1)..]))
                : target.StartsWith('/') ? null : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, target));
            yield return (path, resolved != null && resolved.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? resolved : null);
        }
    }

    /// <summary>
    /// On Windows, replaces each listed link with a junction to its folder, or with a copy of its file. Returns the links
    /// that could not be made again, such as one whose target is outside the workspace. Elsewhere the links work as they are.
    /// </summary>
    public static async Task<IReadOnlyList<string>> RestoreAsync(string workspace, ICommands commands, CancellationToken cancel)
    {
        if (!OperatingSystem.IsWindows()) return [];
        var failed = new List<string>();
        foreach (var (link, target) in Read(workspace).ToList())
        {
            if (target == null || !Path.Exists(target)) { failed.Add(link); continue; }
            File.Delete(link);
            if (File.Exists(target)) { File.Copy(target, link); continue; }
            // A junction needs no privilege, which a symbolic link of Windows does.
            var made = await commands.RunAsync("cmd", ["/d", "/c", "mklink", "/J", link, target], cancel);
            if (made.ExitCode != 0) failed.Add(link);
        }
        return failed;
    }
}
