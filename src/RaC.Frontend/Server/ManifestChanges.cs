using System.Text;

namespace RaC.Frontend.Server;

/// <summary>
/// What a change on disk means for the build that rac lsp reads: which projects to build again, and whether the
/// manifests that a build wrote differ from those that the server loaded.
/// </summary>
public static class ManifestChanges
{
    private static readonly StringComparer PathComparer = LanguageServer.PathComparer;
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>A file that no change to the sources is: outside the root, or under bin, obj, artifacts or a tool's folder.</summary>
    public static bool IsBuildOutput(string root, string path)
    {
        var relative = Relative(root, path);
        return relative == null ||
            relative.Split('/').Any(part => part is "bin" or "obj" or "artifacts" or ".git" or ".rac" or ".claude_tmp" or "node_modules");
    }

    /// <summary>
    /// The project files to build again after a source, a project file or a Directory.* file changed. A project counts
    /// when the server loads it, or when a loaded project takes its output as a reference or an analyzer, such as a source
    /// generator. A source belongs to the nearest project file above it, and to each loaded project that compiles it, such
    /// as a file linked from another folder. A Directory.* file belongs to every loaded project under its folder. A project
    /// that nothing loads is left out, such as the golden output of a template.
    /// </summary>
    public static IReadOnlyList<string> Projects(IEnumerable<Manifest> loaded, string root, string path)
    {
        root = Path.GetFullPath(root);
        path = Path.GetFullPath(path);
        if (IsBuildOutput(root, path)) return [];
        var manifests = loaded.Where(m => m.ProjectFile != null).ToArray();
        var projects = manifests.Select(m => Path.GetFullPath(m.ProjectFile!)).ToHashSet(PathComparer);
        // The workspace's own outputs that a loaded project takes, by assembly name.
        var used = manifests.SelectMany(m => m.References.Concat(m.Analyzers))
            .Where(file => Relative(root, file) != null).Select(Path.GetFileNameWithoutExtension).ToHashSet(PathComparer);
        var name = Path.GetFileName(path);
        var owners = new List<string>();
        if (name.StartsWith("Directory.", StringComparison.OrdinalIgnoreCase))
        {
            var folder = Path.GetDirectoryName(path)! + Path.DirectorySeparatorChar;
            owners.AddRange(projects.Where(project => project.StartsWith(folder, PathComparison)));
        }
        else if (name.EndsWith("proj", StringComparison.OrdinalIgnoreCase)) owners.Add(path);
        else
        {
            owners.AddRange(manifests.Where(m => m.Sources.Any(s => PathComparer.Equals(Path.GetFullPath(s.Path), path)))
                .Select(m => Path.GetFullPath(m.ProjectFile!)));
            if (Nearest(root, Path.GetDirectoryName(path)!) is { } project) owners.Add(project);
        }
        return owners.Where(project => projects.Contains(project) || used.Contains(Path.GetFileNameWithoutExtension(project)))
            .Distinct(PathComparer).Order(PathComparer).ToArray();
    }

    /// <summary>
    /// What the server reads from the manifests, but the digests of the sources, whose text it reads itself: the
    /// projects, their sources, references, analyzers and symbols, and the time of each reference that a build of this
    /// workspace writes and that is not the output of a loaded project, such as the reference assembly of RaC.Sdk. Two
    /// equal shapes give the same workspace.
    /// </summary>
    public static string Shape(IEnumerable<Manifest> manifests, string root)
    {
        var all = manifests.OrderBy(m => m.Name, StringComparer.Ordinal).ToArray();
        var names = all.Select(m => m.Name).ToHashSet(PathComparer);
        var text = new StringBuilder();
        foreach (var manifest in all)
        {
            text.Append("N|").AppendLine(manifest.Name).Append("P|").AppendLine(manifest.ProjectFile);
            foreach (var output in manifest.Outputs) text.Append("O|").AppendLine(output);
            foreach (var reference in manifest.References)
            {
                text.Append("R|").Append(reference);
                if (!names.Contains(Path.GetFileNameWithoutExtension(reference)) && Relative(root, reference) != null && File.Exists(reference))
                    text.Append('|').Append(File.GetLastWriteTimeUtc(reference).Ticks);
                text.AppendLine();
            }
            foreach (var source in manifest.Sources) text.Append("S|").AppendLine(source.Path);
            foreach (var analyzer in manifest.Analyzers) text.Append("A|").AppendLine(analyzer);
            foreach (var symbol in manifest.Symbols) text.AppendLine(symbol);
        }
        return text.ToString();
    }

    /// <summary>
    /// The analyzers and source generators that a build of this workspace writes, with their times. The server loads an
    /// analyzer once: a newer build of it runs only after the server starts again.
    /// </summary>
    public static IReadOnlyDictionary<string, DateTime> Analyzers(IEnumerable<Manifest> manifests, string root)
    {
        var result = new Dictionary<string, DateTime>(PathComparer);
        foreach (var analyzer in manifests.SelectMany(m => m.Analyzers))
            if (Relative(root, analyzer) != null && File.Exists(analyzer)) result[analyzer] = File.GetLastWriteTimeUtc(analyzer);
        return result;
    }

    // The path relative to the root with forward slashes, or null outside it, such as a package in NuGet's cache.
    private static string? Relative(string root, string path)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(path)).Replace('\\', '/');
        return relative == ".." || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? null : relative;
    }

    // The project file in the folder or the nearest folder above it, up to the root.
    private static string? Nearest(string root, string folder)
    {
        for (var directory = new DirectoryInfo(folder); directory != null && Relative(root, directory.FullName) != null; directory = directory.Parent)
            if (directory.Exists && directory.EnumerateFiles("*.csproj").FirstOrDefault() is { } project) return project.FullName;
        return null;
    }
}
