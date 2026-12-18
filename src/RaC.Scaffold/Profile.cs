using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Scaffold;

/// <summary>
/// The files that one version and profile of a pack generate, such as TypeScript 7 with Vitest. Its assembly embeds
/// the expected output in &lt;version&gt;/&lt;profile&gt;/Golden/&lt;fixture&gt;/, which
/// <see cref="Verification.PackVerifier"/> compares byte for byte.
/// </summary>
public abstract class Profile
{
    public abstract PackVersion Version { get; }

    /// <summary>Such as vitest or jest.</summary>
    public abstract string Name { get; }

    /// <summary>Whether the plan holds the product of <see cref="ScaffoldModel.Product"/>, and not only its tests.</summary>
    public virtual bool WritesProduct => false;

    /// <exception cref="InvalidDataException">The model cannot be written in this language. Nothing has been written.</exception>
    /// <exception cref="ArgumentException">A name of the model cannot be written in this language.</exception>
    public abstract FilePlan Plan(ScaffoldModel model);

    /// <summary>
    /// The assembly whose resources hold the golden files. A profile that changes another one's output embeds its own,
    /// so it keeps the default. A wrapper that only observes another profile returns that one's.
    /// </summary>
    protected internal virtual Assembly GoldenAssembly => GetType().Assembly;

    public override string ToString() => $"{Version.Name}/{Name}";
}

/// <summary>A profile made of templates, which all read the same workspace: the names a pack derives from the model.</summary>
public abstract class Profile<TWorkspace> : Profile
{
    /// <summary>One template per kind of file. A derived profile replaces, adds or removes templates.</summary>
    public abstract IReadOnlyList<FileTemplate<TWorkspace>> Templates { get; }

    protected abstract TWorkspace Workspace(ScaffoldModel model);

    public sealed override FilePlan Plan(ScaffoldModel model)
    {
        var workspace = Workspace(model);
        return new(Templates.SelectMany(template => template.Plan(workspace)));
    }

    /// <summary>The templates, with the one of type <typeparamref name="TOld"/> replaced.</summary>
    /// <exception cref="ArgumentException">No template, or more than one, is a <typeparamref name="TOld"/>.</exception>
    protected static IReadOnlyList<FileTemplate<TWorkspace>> Replace<TOld>(IReadOnlyList<FileTemplate<TWorkspace>> templates, FileTemplate<TWorkspace> by)
        where TOld : FileTemplate<TWorkspace>
    {
        var count = templates.Count(template => template is TOld);
        return count == 1 ? [.. templates.Select(template => template is TOld ? by : template)]
            : throw new ArgumentException($"{count} templates are a {typeof(TOld).Name}, so none can be replaced.", nameof(templates));
    }
}

/// <summary>One kind of file: one file, such as tsconfig.json, or one file per item, such as a test per criterion.</summary>
public abstract class FileTemplate<TWorkspace>
{
    public abstract IEnumerable<PlannedFile> Plan(TWorkspace workspace);

    /// <summary>A text file, which ends with one line feed.</summary>
    protected static PlannedFile File(string path, Code content, string? sourceId = null, FileOwnership ownership = FileOwnership.Scaffold) =>
        new(path, content.Text.TrimEnd('\n') + "\n", sourceId, ownership);

    /// <summary>A JSON file, written with a serializer.</summary>
    protected static PlannedFile Json(string path, JsonNode content, FileOwnership ownership = FileOwnership.Scaffold) =>
        new(path, Manifest.Json(content), null, ownership);

    /// <summary>A version number, such as 3.15 or 0.9.154, as a file or a command takes it.</summary>
    /// <exception cref="ArgumentException">The text is not made of numbers and dots.</exception>
    protected static Code VersionNumber(string version) => Regex.IsMatch(version, @"\A[0-9]+(\.[0-9]+)*\z") ? Code.Escaped(version)
        : throw new ArgumentException($"'{version}' is not a version number.", nameof(version));

    /// <summary>An XML file, such as a project, written with a serializer.</summary>
    protected static PlannedFile Xml(string path, XElement content, FileOwnership ownership = FileOwnership.Scaffold) =>
        new(path, Manifest.Xml(content), null, ownership);
}
