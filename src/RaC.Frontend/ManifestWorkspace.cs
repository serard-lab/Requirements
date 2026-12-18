using System.Reflection;
using System.Security.Cryptography;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;

namespace RaC.Frontend;

/// <summary>
/// One Roslyn workspace for every project that a build recorded in a rac.inputs manifest. A reference to the output of
/// another recorded project becomes a project reference, so that an edit to a product reaches its specification
/// without a build. The analyzers and source generators of the build run in this process: load only trusted builds.
/// </summary>
public sealed class ManifestWorkspace : IDisposable
{
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private readonly Dictionary<string, AnalyzerFileReference> analyzers = new(PathComparer);
    private readonly List<string> loadFailures = [];

    public AdhocWorkspace Workspace { get; }
    /// <summary>The workspace's root: graph paths are relative to it.</summary>
    public string Root { get; }
    public IReadOnlyDictionary<ProjectId, Manifest> Manifests { get; }

    private ManifestWorkspace(string root, IReadOnlyList<Manifest> manifests, bool verify)
    {
        Root = Path.GetFullPath(root);
        Workspace = new AdhocWorkspace(MefHostServices.DefaultHost);
        var ids = new Dictionary<string, ProjectId>(StringComparer.Ordinal);
        var outputs = new Dictionary<string, ProjectId>(PathComparer);
        var byId = new Dictionary<ProjectId, Manifest>();
        foreach (var manifest in manifests)
        {
            if (ids.ContainsKey(manifest.Name)) continue;
            var id = ProjectId.CreateNewId(manifest.Name);
            ids[manifest.Name] = id;
            byId[id] = manifest;
            foreach (var output in manifest.Outputs) outputs[output] = id;
        }
        var solution = Workspace.CurrentSolution;
        foreach (var (id, manifest) in byId)
        {
            var parse = new CSharpParseOptions(LanguageVersion.Preview, preprocessorSymbols: manifest.Symbols);
            var documents = new List<DocumentInfo>();
            foreach (var source in manifest.Sources)
            {
                var bytes = File.ReadAllBytes(source.Path);
                if (verify && Convert.ToHexString(SHA256.HashData(bytes)) != source.Digest)
                    throw new InvalidDataException($"Changed since compilation: {Relative(source.Path)}. Rebuild first.");
                using var stream = new MemoryStream(bytes);
                var text = SourceText.From(stream);
                documents.Add(DocumentInfo.Create(DocumentId.CreateNewId(id, source.Path), Path.GetFileName(source.Path),
                    loader: TextLoader.From(TextAndVersion.Create(text, VersionStamp.Create(), source.Path)), filePath: source.Path));
            }
            var references = new List<MetadataReference>();
            var projects = new List<ProjectReference>();
            foreach (var reference in manifest.References)
            {
                // A product of this repository that another one takes as a package: after it is packed again, its copy
                // in NuGet's cache is removed until the next restore (RefreshPublishedProduct). Its project stands in.
                if (!outputs.TryGetValue(reference, out var other) && !File.Exists(reference) &&
                    !ids.TryGetValue(Path.GetFileNameWithoutExtension(reference), out other))
                    throw new InvalidDataException($"{manifest.Name} references {reference}, which does not exist. Restore and build again.");
                if (other != null && other != id)
                {
                    if (projects.All(p => p.ProjectId != other)) projects.Add(new(other));
                }
                else references.Add(MetadataReference.CreateFromFile(reference));
            }
            var info = ProjectInfo.Create(id, VersionStamp.Create(), manifest.Name, manifest.Name, LanguageNames.CSharp,
                filePath: manifest.ProjectFile, documents: documents, projectReferences: projects, metadataReferences: references,
                analyzerReferences: manifest.Analyzers.Select(Analyzer).ToArray(), parseOptions: parse,
                compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            solution = solution.AddProject(info);
        }
        // A generator that does not load leaves its partial declarations incomplete, and the compilation would then
        // fail with an error that hides the cause, such as CS0115 on a member the generator writes.
        if (loadFailures.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, loadFailures));
        if (!Workspace.TryApplyChanges(solution)) throw new InvalidOperationException("The workspace refused its projects.");
        Manifests = byId;
    }

    /// <param name="verify">Refuse sources that changed since the build, as the trace does. rac lsp reads them as they are.</param>
    public static ManifestWorkspace Load(string root, IReadOnlyList<Manifest> manifests, bool verify) => new(root, manifests, verify);

    public Solution Solution => Workspace.CurrentSolution;

    /// <summary>A path relative to the root, with forward slashes, as the graph writes it.</summary>
    public string Relative(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

    /// <summary>A source of the repository, as opposed to a file that the build generated or a file outside the root.</summary>
    public bool IsRepositorySource(string? path)
    {
        if (path == null) return false;
        var relative = Relative(path);
        return !relative.StartsWith("../", StringComparison.Ordinal) && !Path.IsPathRooted(relative) &&
            !relative.Contains("/obj/") && !relative.StartsWith("obj/", StringComparison.Ordinal) &&
            !relative.StartsWith("artifacts/", StringComparison.Ordinal);
    }

    /// <summary>The compilations, with the output of the source generators, and the first error of each.</summary>
    public async Task<IReadOnlyList<(Project Project, Compilation Compilation)>> CompileAsync(bool requireNoErrors, CancellationToken cancel = default)
    {
        var result = new List<(Project, Compilation)>();
        foreach (var project in Solution.Projects.OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            var compilation = await project.GetCompilationAsync(cancel) ?? throw new InvalidOperationException($"No compilation for {project.Name}.");
            if (requireNoErrors && compilation.GetDiagnostics(cancel).FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException($"{project.Name}: {error}");
            result.Add((project, compilation));
        }
        return result;
    }

    private AnalyzerFileReference Analyzer(string path)
    {
        if (analyzers.TryGetValue(path, out var reference)) return reference;
        analyzers[path] = reference = new AnalyzerFileReference(path, AnalyzerLoader.Instance);
        reference.AnalyzerLoadFailed += (_, e) =>
        {
            if (e.ErrorCode != AnalyzerLoadFailureEventArgs.FailureErrorCode.NoAnalyzers) loadFailures.Add(LoadFailure(path, e));
        };
        reference.GetGenerators(LanguageNames.CSharp);
        return reference;
    }

    /// <summary>
    /// Describes an analyzer that Roslyn could not load. An assembly without analyzers, such as a library that generators
    /// share, is reported too (NoAnalyzers), but is not a failure.
    /// </summary>
    private static string LoadFailure(string path, AnalyzerLoadFailureEventArgs e)
    {
        var running = typeof(Compilation).Assembly.GetName().Version;
        var cause = e.ErrorCode == AnalyzerLoadFailureEventArgs.FailureErrorCode.ReferencesNewerCompiler
            ? $"it references Roslyn {e.ReferencedCompilerVersion}, newer than the Roslyn {running} of this process"
            : $"{e.ErrorCode}: {e.Message}" + (e.Exception == null ? "" : $" ({e.Exception.GetType().Name}: {e.Exception.Message})");
        return $"The analyzer {path} did not load{(e.TypeName == null ? "" : $" type {e.TypeName}")}: {cause}.";
    }

    /// <summary>Loads the analyzers of a build into this process. Only trusted builds are read, as for the specifications.</summary>
    private sealed class AnalyzerLoader : IAnalyzerAssemblyLoader
    {
        public static readonly AnalyzerLoader Instance = new();

        public void AddDependencyLocation(string fullPath) { }

        public Assembly LoadFromPath(string fullPath) => Assembly.LoadFrom(fullPath);
    }

    public void Dispose() => Workspace.Dispose();
}
