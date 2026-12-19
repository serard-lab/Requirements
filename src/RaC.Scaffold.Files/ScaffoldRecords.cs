using System.Text.Json;

namespace RaC.Scaffold.Files;

/// <summary>A specification project that workspaces were generated from.</summary>
/// <param name="Project">The project, as a full path.</param>
/// <param name="Workspaces">The workspaces whose records name it, as full paths, in order.</param>
public sealed record NamedSpecification(string Project, IReadOnlyList<string> Workspaces);

/// <summary>Reads the records that rac scaffold leaves in the workspaces that it writes (<see cref="FileWriter.RecordFile"/>).</summary>
public static class ScaffoldRecords
{
    // Folders of dependencies and build files, which hold no workspace of RaC and can be large.
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase)
        { "bin", "obj", "artifacts", "node_modules", "vendor", "target", "dist", "coverage", "Registries" };

    /// <summary>
    /// The specification projects that the workspaces under a folder were generated from, as their records name them,
    /// such as examples/Builder/Builder.Rac/Builder.Rac.csproj for examples/Builder/Builder.PHP: the projects that rac lsp
    /// builds. Each once, in the order of their paths. A record that names none, as one written by an older rac or for a
    /// specification given as an assembly, adds nothing.
    /// </summary>
    /// <param name="warn">Told about each record that cannot be read, and each project that is missing or outside the folder. Such a record is skipped.</param>
    /// <param name="depth">How deep under the folder a workspace can be: examples/Builder/Builder.PHP is 3.</param>
    public static IReadOnlyList<NamedSpecification> Specifications(string root, Action<string>? warn = null, int depth = 4)
    {
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var found = new SortedDictionary<string, List<string>>(comparer);
        void Walk(string directory, int left)
        {
            var record = Path.Combine(directory, FileWriter.RecordFile);
            if (File.Exists(record) && Read(root, record, warn) is { } project)
            {
                if (!found.TryGetValue(project, out var workspaces)) found[project] = workspaces = [];
                workspaces.Add(directory);
            }
            if (left == 0) return;
            foreach (var child in Directory.EnumerateDirectories(directory))
                if (Path.GetFileName(child) is var name && !name.StartsWith('.') && !Skipped.Contains(name)
                    && new DirectoryInfo(child).LinkTarget == null)
                    Walk(child, left - 1);
        }
        Walk(root, depth);
        return [.. found.Select(pair => new NamedSpecification(pair.Key, [.. pair.Value.Order(comparer)]))];
    }

    private static string? Read(string root, string record, Action<string>? warn)
    {
        string? relative;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(record));
            relative = document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("specification", out var value)
                ? value.ValueKind == JsonValueKind.String ? value.GetString() : throw new InvalidDataException("'specification' is not a path.")
                : null;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            warn?.Invoke($"{record} cannot be read: {error.Message}");
            return null;
        }
        if (relative == null) return null;
        var project = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(record)!, relative));
        if (!File.Exists(project))
            warn?.Invoke($"{record} names the specification {relative}, but {project} does not exist.");
        else if (!project.StartsWith(root + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            warn?.Invoke($"{record} names the specification {project}, which is outside {root}.");
        else return project;
        return null;
    }
}
