using System.Text.RegularExpressions;

namespace RaC.Scaffold.Files;

/// <summary>Who owns a file once it exists.</summary>
public enum FileOwnership
{
    /// <summary>Created once, then the user's: it is never rewritten.</summary>
    Scaffold,
    /// <summary>RaC's: rewritten when the specification changes.</summary>
    Generated
}

/// <param name="Path">Relative to the workspace, with / separators.</param>
/// <param name="SourceId">The qualified ID that the file comes from, such as RESULT:AC-MAP-001.</param>
public sealed record PlannedFile(string Path, string Content, string? SourceId = null, FileOwnership Ownership = FileOwnership.Scaffold);

/// <summary>Files that can be created together on every supported system. No file system is read or written.</summary>
public sealed partial class FilePlan
{
    public IReadOnlyList<PlannedFile> Files { get; }

    /// <exception cref="InvalidDataException">Lists every path that cannot be used.</exception>
    public FilePlan(IEnumerable<PlannedFile> files)
    {
        Files = [.. files.OrderBy(file => file.Path, StringComparer.Ordinal)];
        var problems = Files.Select(file => Check(file.Path) is { } problem ? $"'{file.Path}' {problem}" : null).OfType<string>()
            .Concat(Collisions()).ToArray();
        if (problems.Length > 0) throw new InvalidDataException(string.Join(Environment.NewLine, problems));
    }

    // Windows and macOS ignore case, so two spellings of one file or folder are the same there.
    private IEnumerable<string> Collisions()
    {
        var entries = new Dictionary<string, (string Path, bool IsFile)>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Files)
            for (var end = file.Path.IndexOf('/'); ; end = file.Path.IndexOf('/', end + 1))
            {
                var entry = (Path: end < 0 ? file.Path : file.Path[..end], IsFile: end < 0);
                if (!entries.TryAdd(entry.Path, entry))
                {
                    var other = entries[entry.Path];
                    if (entry.IsFile && other.IsFile && entry.Path == other.Path) yield return $"'{entry.Path}' is planned twice";
                    else if (entry.Path != other.Path) yield return $"'{entry.Path}' and '{other.Path}' differ only by case";
                    else if (entry.IsFile != other.IsFile) yield return $"'{entry.Path}' is planned as a file and as a folder";
                }
                if (end < 0) break;
            }
    }

    private static string? Check(string path)
    {
        if (path.Length == 0) return "is empty";
        if (path[0] == '/' || Drive().IsMatch(path)) return "is absolute";
        foreach (var part in path.Split('/'))
        {
            if (part is "" or "." or "..") return "must not contain empty, '.' or '..' parts";
            if (Forbidden().IsMatch(part)) return $"contains a character that Windows does not allow, in '{part}'";
            if (part[^1] is '.' or ' ') return $"has a part that ends with a dot or a space, '{part}'";
            if (Reserved().IsMatch(part)) return $"uses a name that Windows reserves, '{part}'";
            if (part.Equals(".git", StringComparison.OrdinalIgnoreCase)) return "is inside a Git folder";
        }
        return null;
    }

    [GeneratedRegex("^[A-Za-z]:")]
    private static partial Regex Drive();

    [GeneratedRegex("[\\x00-\\x1F<>:\"\\\\|?*]")]
    private static partial Regex Forbidden();

    // Windows reserves these names with any extension: aux.rs cannot be created.
    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(COM|LPT)[0-9¹²³]) *(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Reserved();
}
