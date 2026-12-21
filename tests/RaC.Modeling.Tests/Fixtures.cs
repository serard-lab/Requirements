using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Sysml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;

namespace RaC.Modeling.Tests;

internal static class Fixtures
{
    /// <summary>The Saga workspace: models/plans.yaml, the system in models/system and the library in models/lib.</summary>
    public static string Saga { get; } = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Saga");

    public const string SagaSystem = "models/system/Saga.sysml", SagaMessages = "models/system/SagaMessages.sysml", RacLibrary = "models/lib/Rac.sysml";

    /// <summary>A file of the Saga workspace, with LF line ends whatever Git wrote.</summary>
    public static string SagaText(string path) => File.ReadAllText(Path.Combine(Saga, path)).Replace("\r\n", "\n");

    /// <summary>The files of the Saga system, where <paramref name="edit"/> may change the text of one.</summary>
    public static SourceFile[] SagaFiles(string? edited = null, Func<string, string>? edit = null) =>
    [
        new(RacLibrary, SagaText(RacLibrary), IsLibrary: true),
        .. new[] { SagaSystem, SagaMessages }.Select(path => new SourceFile(path, path == edited ? edit!(SagaText(path)) : SagaText(path)))
    ];

    public const string SagaPlans = "models/plans.yaml";

    /// <summary>The manifest of the Saga workspace, where <paramref name="edit"/> may change its text. It must be sound.</summary>
    public static PlanManifest SagaManifest(Func<string, string>? edit = null)
    {
        var (manifest, problems) = PlanManifest.Parse(SagaPlans, (edit ?? (text => text))(SagaText(SagaPlans)));
        Assert.AreEqual("", string.Join("\n", problems));
        return manifest!;
    }

    /// <summary>The Saga system split by its manifest, where either may be edited. The system must resolve.</summary>
    public static SystemAllocation SagaAllocation(string? edited = null, Func<string, string>? edit = null, Func<string, string>? manifest = null)
    {
        var model = SysmlReader.Read(SagaFiles(edited, edit));
        Assert.AreEqual("", string.Join("\n", model.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => $"{diagnostic.Span}: {diagnostic.Message}")));
        return Allocator.Allocate(model, SagaManifest(manifest));
    }

    /// <summary>The designs of the Saga system. Nothing may block them.</summary>
    public static DesignSet SagaDesigns(string? edited = null, Func<string, string>? edit = null, Func<string, string>? manifest = null)
    {
        var designs = SysmlToUml.Derive(SagaAllocation(edited, edit, manifest));
        Assert.AreEqual("", string.Join("\n", designs.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        return designs;
    }

    /// <summary>The codes of the errors, in order.</summary>
    public static string[] Errors(this IEnumerable<ModelDiagnostic> diagnostics) => [.. diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Code)];

    /// <summary>A model of one file, which imports the Rac library and the scalar values.</summary>
    public static SysmlModel Read(string body) => SysmlReader.Read(
    [
        SysmlReader.RacLibrary(),
        new("Test.sysml", $"package Test {{\n    private import ScalarValues::*;\n    private import Rac::*;\n{body}\n}}\n")
    ]);

    /// <summary>Replaces a text that must be there exactly once, so that a test fails when the fixture changes under it.</summary>
    public static string ReplaceOnce(this string text, string old, string by)
    {
        var at = text.IndexOf(old, StringComparison.Ordinal);
        if (at < 0 || text.IndexOf(old, at + 1, StringComparison.Ordinal) >= 0) throw new InvalidOperationException($"'{old}' is not there exactly once.");
        return text[..at] + by + text[(at + old.Length)..];
    }
}

/// <summary>A directory in the test's output folder, deleted afterwards.</summary>
internal sealed class TestDirectory : IDisposable
{
    public string Root { get; } = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "test-directories", Guid.NewGuid().ToString("N"))).FullName;

    public string Write(string path, string content)
    {
        var file = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
        return file;
    }

    /// <summary>Copies a folder into the directory, under a name.</summary>
    public string Copy(string source, string name)
    {
        var target = Path.Combine(Root, name);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
        return target;
    }

    // A process that a test started, such as pwsh, may hold a file for a moment after it exits.
    public void Dispose()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(Root, recursive: true);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException && attempt < 10)
            {
                Thread.Sleep(200 * attempt);
            }
        }
    }
}

/// <summary>A copy of the Saga workspace that a test can change.</summary>
internal sealed class SagaCopy : IDisposable
{
    private readonly TestDirectory directory = new();

    public SagaCopy()
    {
        Root = directory.Copy(Fixtures.Saga, "Saga");
    }

    public string Root { get; }
    public string Manifest => Path.Combine(Root, "models", "plans.yaml");

    public DesignWorkspace Load() => DesignWorkspace.Load(Manifest);

    public void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Root, path))!);
        File.WriteAllText(Path.Combine(Root, path), text);
    }

    public void Edit(string path, Func<string, string> edit) => File.WriteAllText(Path.Combine(Root, path), edit(File.ReadAllText(Path.Combine(Root, path)).Replace("\r\n", "\n")));

    /// <summary>Every file of the workspace with its bytes, to tell whether anything moved.</summary>
    public Dictionary<string, string> Snapshot() => Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
        .ToDictionary(file => Path.GetRelativePath(Root, file).Replace('\\', '/'), file => Convert.ToHexString(File.ReadAllBytes(file)));

    /// <summary>Accepts the first binding, and returns the files as they are then.</summary>
    public Dictionary<string, string> Accept()
    {
        var workspace = Load();
        Assert.AreEqual(DesignStatus.Clean, workspace.Apply(workspace.Derive().Token).Status);
        return Snapshot();
    }

    public void Dispose() => directory.Dispose();

    public static void AssertSame(Dictionary<string, string> expected, Dictionary<string, string> actual)
    {
        CollectionAssert.AreEquivalent(expected.Keys.ToArray(), actual.Keys.ToArray());
        foreach (var (path, bytes) in expected) Assert.AreEqual(bytes, actual[path], path);
    }
}
