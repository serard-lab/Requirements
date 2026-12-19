using System.Xml.Linq;

namespace RaC.Toolchain;

/// <summary>
/// The test projects of some specification projects, such as tests/Saga.Tests for examples/Saga/Saga.Rac: their tests name
/// the specifications' criteria, and their runs are the evidence that a diagram shows on the test boxes. A test project is
/// one of them when it references one of the specifications, through a project reference or a package that a project of
/// the workspace makes, and when everything else that it references, the specifications already do. So taking it adds only
/// itself to a build of the specifications. RaC's own tests that read the specifications, such as RaC.Scaffold.Tests, bring
/// RaC's projects and stay out, as do the projects that are not tests, such as RaC.Checks.
/// </summary>
public static class SpecificationTests
{
    /// <param name="workspace">The workspace, as a full path.</param>
    /// <param name="specifications">The specification projects, full or relative to the workspace.</param>
    /// <param name="warn">Told about each test project that references a specification but cannot be followed. It is left out.</param>
    /// <returns>The test projects, as full paths, in the order of their paths.</returns>
    /// <exception cref="InvalidDataException">A specification, or a project that it references, cannot be followed.</exception>
    public static IReadOnlyList<string> Find(string workspace, IReadOnlyCollection<string> specifications, Action<string>? warn = null)
    {
        if (specifications.Count == 0) return [];
        workspace = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workspace));
        var byName = BuildFingerprint.ProjectsByName(workspace);
        var named = specifications.Select(project => Path.GetFullPath(project, workspace)).ToHashSet(BuildFingerprint.PathComparer);
        var brought = BuildFingerprint.Closure(workspace, named, byName).ToHashSet(BuildFingerprint.PathComparer);
        var found = new List<string>();
        foreach (var project in byName.SelectMany(projects => projects).Where(project => !brought.Contains(project)))
        {
            XDocument document;
            // A project file that cannot be read is no test of these specifications that rac could build.
            try { document = BuildFingerprint.Load(project); }
            catch (InvalidDataException) { continue; }
            if (!IsTest(document) || !References(document, project, byName).Any(named.Contains)) continue;
            try
            {
                if (BuildFingerprint.Closure(workspace, [project], byName).All(reference => BuildFingerprint.PathComparer.Equals(reference, project) || brought.Contains(reference)))
                    found.Add(project);
            }
            catch (InvalidDataException error)
            {
                warn?.Invoke($"{Path.GetRelativePath(workspace, project)} tests a specification, but rac cannot follow what it references, so it leaves it out: {error.Message}");
            }
        }
        return [.. found.Order(StringComparer.Ordinal)];
    }

    // A test project, as MSBuild sets IsTestProject: in the project file itself, through Microsoft.NET.Test.Sdk, or with the
    // MSTest SDK.
    private static bool IsTest(XDocument document) =>
        document.Descendants().Any(element =>
            (element.Name.LocalName == "IsTestProject" && element.Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase)) ||
            (element.Name.LocalName == "PackageReference" && string.Equals(element.Attribute("Include")?.Value.Trim(), "Microsoft.NET.Test.Sdk", StringComparison.OrdinalIgnoreCase))) ||
        (document.Root?.Attribute("Sdk")?.Value ?? "").Split(';').Any(sdk => sdk.Trim().StartsWith("MSTest.Sdk", StringComparison.OrdinalIgnoreCase));

    // The projects of the workspace that a project references directly, through a project reference or a package.
    private static IEnumerable<string> References(XDocument document, string project, ILookup<string, string> byName)
    {
        var folder = Path.GetDirectoryName(project)!;
        foreach (var element in document.Descendants())
        {
            if (element.Name.LocalName is not ("ProjectReference" or "PackageReference")) continue;
            foreach (var include in (element.Attribute("Include")?.Value ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (element.Name.LocalName == "PackageReference")
                    foreach (var maker in byName[include]) yield return maker;
                else yield return Path.GetFullPath(include.Replace('\\', Path.DirectorySeparatorChar), folder);
            }
        }
    }
}
