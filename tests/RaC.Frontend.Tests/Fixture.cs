using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using RaC.Frontend;

namespace RaC.Frontend.Tests;

/// <summary>A specification project written to disk, with the rac.inputs manifest that a build would write.</summary>
internal sealed class Fixture : IDisposable
{
    public const string Usings = "using System;\nusing System.Collections.Generic;\nusing System.Linq.Expressions;\nusing RaC.Sdk;\n";

    public string Root { get; }
    public ManifestWorkspace Workspace { get; }

    public Fixture(params (string Path, string Text)[] files)
    {
        Root = Path.Combine(AppContext.BaseDirectory, "fixtures", Guid.NewGuid().ToString("N")[..12]);
        var project = Path.Combine(Root, "examples", "Fixture", "Fixture.Rac");
        Directory.CreateDirectory(project);
        var lines = new List<string> { "N|Fixture.Rac", $"P|{Path.Combine(project, "Fixture.Rac.csproj")}" };
        lines.AddRange(References().Select(reference => "R|" + reference));
        foreach (var (name, text) in files)
        {
            var path = Path.Combine(project, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
            lines.Add($"S|{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))}|{path}");
        }
        var manifest = Path.Combine(project, "obj", "Release", "net10.0", Manifest.FileName);
        Directory.CreateDirectory(Path.GetDirectoryName(manifest)!);
        File.WriteAllLines(manifest, lines);
        Workspace = ManifestWorkspace.Load(Root, [Manifest.Read(manifest)], verify: true);
    }

    public string PathOf(string name) => Path.Combine(Root, "examples", "Fixture", "Fixture.Rac", name);

    public Task<StaticModel> ReadAsync() => StaticReader.ReadAsync(Workspace, requireNoErrors: true);

    /// <summary>The repository's root: the folder that holds RaC.slnx above this test's output.</summary>
    public static string Repository()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "RaC.slnx"))) return dir.FullName;
        throw new InvalidOperationException("Run the tests from a RaC solution build.");
    }

    public static string Configuration => typeof(Fixture).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;

    public static string Framework => $"net{Environment.Version.Major}.0";

    // The runtime's own assemblies, and RaC.Sdk as the solution built it.
    private static IEnumerable<string> References()
    {
        var runtime = RuntimeEnvironment.GetRuntimeDirectory();
        foreach (var file in ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator))
            if (file.StartsWith(runtime, StringComparison.OrdinalIgnoreCase)) yield return file;
        var root = Repository();
        var artifacts = Path.Combine(root, "artifacts", "bin", "RaC.Sdk", $"{Configuration.ToLowerInvariant()}_{Framework}", "RaC.Sdk.dll");
        var local = Path.Combine(root, "src", "RaC.Sdk", "bin", Configuration, Framework, "RaC.Sdk.dll");
        yield return File.Exists(artifacts) ? artifacts : File.Exists(local) ? local : throw new InvalidOperationException($"Build RaC.Sdk first: {local}");
    }

    public void Dispose()
    {
        Workspace.Dispose();
        try { Directory.Delete(Root, recursive: true); } catch (IOException) { }
    }
}
