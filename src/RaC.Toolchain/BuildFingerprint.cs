using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace RaC.Toolchain;

/// <summary>
/// A digest of what a .NET build of some projects reads in a workspace, so that a kept build can be skipped when none of it
/// changed. It covers the folders of those projects and of the projects that they reference, through a project reference
/// or a package that a project of the workspace makes; the Directory.*, global.json, nuget.config and .editorconfig files
/// of the folders above them; and the other files and folders that the caller names, such as a registry. It hashes the
/// path, size and time of each file and reads only the project files: an edit changes the time, even an edit that is undone
/// later.
/// </summary>
/// <param name="Value">16 hexadecimal digits.</param>
/// <param name="Files">How many files it covers.</param>
/// <param name="Projects">The projects that it covers, relative to the workspace, with / separators.</param>
public sealed record BuildFingerprint(string Value, int Files, IReadOnlyList<string> Projects)
{
    internal static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    // Folders that builds and installs fill, wherever they are, such as a project's bin and obj, which hold the host's
    // build and which a container ignores.
    private static readonly HashSet<string> Made = new(Target.All.SelectMany(target => target.Excluded), StringComparer.OrdinalIgnoreCase);

    // The files that MSBuild and NuGet find by themselves in the folders above a project.
    private static readonly HashSet<string> Settings = new(["global.json", "nuget.config", ".editorconfig"], StringComparer.OrdinalIgnoreCase);

    /// <param name="workspace">The workspace, as a full path.</param>
    /// <param name="projects">The project files that the build starts from, full or relative to the workspace.</param>
    /// <param name="inputs">Other files or folders that the build reads, relative to the workspace, such as Registries/.nuget. A missing one is left out.</param>
    /// <param name="skipped">Folders under those that the build does not read, relative to the workspace, such as a feed that the container replaces.</param>
    /// <param name="settings">What else the build depends on, such as its commands and its framework.</param>
    /// <exception cref="InvalidDataException">A project is missing or cannot be read, or names a project in a way that this cannot follow.</exception>
    public static BuildFingerprint Compute(string workspace, IEnumerable<string> projects, IEnumerable<string> inputs, IEnumerable<string> skipped,
        IEnumerable<string> settings)
    {
        workspace = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workspace));
        var closure = Closure(workspace, projects);
        var ignored = new HashSet<string>(skipped.Select(path => Path.GetFullPath(path, workspace)), PathComparer);
        var files = new SortedDictionary<string, FileInfo>(StringComparer.Ordinal);
        void Add(FileInfo file) => files.TryAdd(Relative(workspace, file.FullName), file);
        void Walk(DirectoryInfo folder)
        {
            foreach (var item in folder.EnumerateFileSystemInfos())
                if (item is FileInfo file) Add(file);
                // A linked folder may lead back up: the build of a container does not follow it either.
                else if (!item.Attributes.HasFlag(FileAttributes.ReparsePoint) && !Made.Contains(item.Name) && !ignored.Contains(item.FullName))
                    Walk((DirectoryInfo)item);
        }

        foreach (var folder in closure.Select(Path.GetDirectoryName).Distinct(PathComparer))
        {
            Walk(new DirectoryInfo(folder!));
            for (var above = Path.GetDirectoryName(folder); above != null && Inside(workspace, above); above = Path.GetDirectoryName(above))
                foreach (var file in new DirectoryInfo(above).EnumerateFiles())
                    if (file.Name.StartsWith("Directory.", StringComparison.OrdinalIgnoreCase) || Settings.Contains(file.Name)) Add(file);
        }
        foreach (var input in inputs)
        {
            var path = Path.GetFullPath(input, workspace);
            if (File.Exists(path)) Add(new FileInfo(path));
            else if (Directory.Exists(path)) Walk(new DirectoryInfo(path));
        }

        var text = new StringBuilder();
        foreach (var setting in settings) text.Append("setting\t").Append(setting).Append('\n');
        foreach (var (path, file) in files) text.Append(path).Append('\t').Append(file.Length).Append('\t').Append(file.LastWriteTimeUtc.Ticks).Append('\n');
        var value = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
        return new(value, files.Count, [.. closure.Select(project => Relative(workspace, project)).Order(StringComparer.Ordinal)]);
    }

    /// <summary>The projects that a .slnx solution lists, as full paths.</summary>
    /// <exception cref="InvalidDataException">The solution is missing, or is not a .slnx file that can be read.</exception>
    public static IReadOnlyList<string> SolutionProjects(string solution)
    {
        if (!solution.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException($"{solution} is not a .slnx solution, the only kind that rac reads.");
        var folder = Path.GetDirectoryName(Path.GetFullPath(solution))!;
        return [.. Load(solution).Descendants().Where(element => element.Name.LocalName == "Project")
            .Select(element => element.Attribute("Path")?.Value).OfType<string>()
            .Select(path => Path.GetFullPath(path.Replace('\\', Path.DirectorySeparatorChar), folder))];
    }

    // The projects and those that they reference, through a project reference or a package that a project of the workspace
    // makes, with the default package name: the project's file name. A reference out of the workspace is left out, as a
    // container does not see it. byName is the workspace's ProjectsByName, when the caller already has it.
    internal static List<string> Closure(string workspace, IEnumerable<string> projects, ILookup<string, string>? byName = null)
    {
        var found = new List<string>();
        var seen = new HashSet<string>(PathComparer);
        var queue = new Queue<string>(projects.Select(project => Path.GetFullPath(project, workspace)));
        while (queue.TryDequeue(out var project))
        {
            if (!seen.Add(project)) continue;
            found.Add(project);
            var folder = Path.GetDirectoryName(project)!;
            foreach (var element in Load(project).Descendants())
            {
                if (element.Name.LocalName is not ("ProjectReference" or "PackageReference")) continue;
                foreach (var include in (element.Attribute("Include")?.Value ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (include.IndexOfAny(['$', '@', '%', '*', '?']) >= 0)
                        throw new InvalidDataException($"{Relative(workspace, project)} names {include} through a property, an item or a wildcard, which rac cannot follow.");
                    if (element.Name.LocalName == "PackageReference")
                        foreach (var maker in (byName ??= ProjectsByName(workspace))[include]) queue.Enqueue(maker);
                    else if (Path.GetFullPath(include.Replace('\\', Path.DirectorySeparatorChar), folder) is var path && Inside(workspace, path))
                        queue.Enqueue(path);
                }
            }
        }
        return found;
    }

    // The project files of the workspace by name, outside the folders that builds and installs fill, hidden ones and links.
    internal static ILookup<string, string> ProjectsByName(string workspace)
    {
        var projects = new List<string>();
        void Walk(DirectoryInfo folder)
        {
            foreach (var item in folder.EnumerateFileSystemInfos())
                if (item is FileInfo file) { if (file.Extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase)) projects.Add(file.FullName); }
                else if (!item.Attributes.HasFlag(FileAttributes.ReparsePoint) && !item.Name.StartsWith('.') && !Made.Contains(item.Name))
                    Walk((DirectoryInfo)item);
        }
        Walk(new DirectoryInfo(workspace));
        return projects.ToLookup<string, string>(project => Path.GetFileNameWithoutExtension(project), StringComparer.OrdinalIgnoreCase);
    }

    internal static XDocument Load(string file)
    {
        try { return XDocument.Load(file); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or XmlException)
        {
            throw new InvalidDataException($"{file} cannot be read: {error.Message}", error);
        }
    }

    private static bool Inside(string workspace, string path) =>
        Path.GetRelativePath(workspace, path) is var relative && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathRooted(relative);

    private static string Relative(string workspace, string path) => Path.GetRelativePath(workspace, path).Replace('\\', '/');
}
