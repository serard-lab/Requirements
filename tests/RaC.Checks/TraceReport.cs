using System.Reflection;
using System.Text.Json;
using RaC.Compiler;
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

    public void Save()
    {
        var root = FindRoot();
        var config = typeof(TraceReport).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        var index = new SourceIndex(compiler, root, config, framework);
        foreach (var directoryName in new[] { "src", "tests" })
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, directoryName), "*.cs", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (!name.Contains("/obj/") && !name.Contains("/bin/"))
                    index.Sources.TryAdd(name, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file))));
            }
        var snapshot = compiler.Graph.Export(framework, started, index.Sources, index.Sites.ToArray());
        GraphChecks.Verify(snapshot);
        var directory = Directory.CreateDirectory(Path.Combine(root, ".rac")).FullName;
        var path = Path.Combine(directory, $"trace.{framework}.json");
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(snapshot, Snapshot.Json));
        File.Move(temp, path, overwrite: true);
        Console.WriteLine($"Trace: {path} ({snapshot.Nodes.Length} nodes, {snapshot.Edges.Length} edges, {snapshot.Sites.Length} sites)");
    }
}
