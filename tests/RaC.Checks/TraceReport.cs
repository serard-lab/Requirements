using System.Reflection;
using System.Text.Json;
using RaC.Compiler;
using RaC.Frontend;
using RaC.Graph;

internal sealed class TraceReport(NativeCompiler compiler)
{
    private readonly DateTimeOffset started = DateTimeOffset.UtcNow;
    private readonly string framework = $"net{Environment.Version.Major}.0";

    internal static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "RaC.slnx"))) return dir.FullName;
        throw new InvalidOperationException("Run the checks from a RaC solution build.");
    }

    /// <summary>
    /// Finds a project's bin or obj folder for the build that this process comes from. It is in the project, or under
    /// artifacts/ when the sources are read-only (see RaC.Toolchain).
    /// </summary>
    internal static string BuildFolder(string root, string directory, string project, string kind, string configuration, string framework)
    {
        var artifacts = Path.Combine(root, "artifacts");
        return AppContext.BaseDirectory.StartsWith(artifacts + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(artifacts, kind, project, $"{configuration.ToLowerInvariant()}_{framework}")
            : Path.Combine(root, directory, project, kind, configuration, framework);
    }

    public void Save()
    {
        var root = FindRoot();
        var config = typeof(TraceReport).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        // The structure comes from the sources, read without running them. It must match what reflection read.
        var (_, model) = StaticTrace.ReadAsync(root, config, framework, verify: true).GetAwaiter().GetResult();
        var graph = TraceBuilder.Merge(compiler.Graph, model);
        var sources = new Dictionary<string, string>(model.Sources, StringComparer.Ordinal);
        foreach (var directoryName in new[] { "src", "tests" })
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, directoryName), "*.cs", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (!name.Contains("/obj/") && !name.Contains("/bin/"))
                    sources.TryAdd(name, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file))));
            }
        var snapshot = graph.Export(framework, started, sources, model.Sites.ToArray()) with
        {
            Basis = EvidenceBasis.Record(graph, model.Digests)
        };
        GraphChecks.Verify(snapshot);
        var directory = Directory.CreateDirectory(Path.Combine(root, ".rac")).FullName;
        var path = Path.Combine(directory, $"trace.{framework}.json");
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(snapshot, Snapshot.Json));
        File.Move(temp, path, overwrite: true);
        Console.WriteLine($"Trace: {path} ({snapshot.Nodes.Length} nodes, {snapshot.Edges.Length} edges, {snapshot.Sites.Length} sites)");
    }
}
