using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Frontend.Server;

namespace RaC.Frontend.Tests;

[TestClass]
public sealed class ManifestChangesTests
{
    // examples/Shop: Shop.Rac compiles its own sources and Shared/Names.cs of Shop.Core, and runs the generator of
    // Shop.Generator; Shop.Core is a loaded product. Golden holds a project that nothing loads.
    private sealed class Workspace : IDisposable
    {
        public string Root { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "fixtures", Guid.NewGuid().ToString("N")[..12]);

        public Workspace()
        {
            foreach (var file in new[]
            {
                "examples/Shop/Shop.Rac/Shop.Rac.csproj", "examples/Shop/Shop.Rac/Spec/Order.cs",
                "examples/Shop/Shop.Core/Shop.Core.csproj", "examples/Shop/Shop.Core/Shared/Names.cs",
                "examples/Shop/Shop.Generator/Shop.Generator.csproj", "examples/Shop/Shop.Generator/Generator.cs",
                "examples/Golden/result/result.csproj", "examples/Golden/result/Result.cs"
            })
                Write(file);
        }

        public string Path(string relative) => System.IO.Path.GetFullPath(System.IO.Path.Combine(Root, relative));

        public void Write(string relative)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path(relative))!);
            File.WriteAllText(Path(relative), "");
        }

        public Manifest Record(string name, string project, string[]? sources = null, string[]? references = null, string[]? analyzers = null) =>
            new(Path($"artifacts/obj/{name}/release_net10.0/rac.inputs"), name, Path(project), [Path($"artifacts/bin/{name}/release_net10.0/{name}.dll")],
                references ?? [], (sources ?? []).Select(s => new ManifestSource(Path(s), "00")).ToArray(), analyzers ?? [], ["NET"]);

        public Manifest[] Loaded() =>
        [
            Record("Shop.Rac", "examples/Shop/Shop.Rac/Shop.Rac.csproj", ["examples/Shop/Shop.Rac/Spec/Order.cs", "examples/Shop/Shop.Core/Shared/Names.cs"],
                [Path("artifacts/bin/Shop.Core/release_net10.0/Shop.Core.dll"), "/usr/share/dotnet/packs/System.Runtime.dll"],
                [Path("artifacts/bin/Shop.Generator/release/Shop.Generator.dll"), "/usr/share/dotnet/sdk/analyzers/Microsoft.CodeAnalysis.NetAnalyzers.dll"]),
            Record("Shop.Core", "examples/Shop/Shop.Core/Shop.Core.csproj", ["examples/Shop/Shop.Core/Shared/Names.cs"])
        ];

        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); } catch (IOException) { }
        }
    }

    private static string[] Projects(Workspace workspace, string changed) =>
        ManifestChanges.Projects(workspace.Loaded(), workspace.Root, workspace.Path(changed))
            .Select(project => Path.GetRelativePath(workspace.Root, project).Replace('\\', '/')).ToArray();

    [TestMethod]
    public void ASourceBuildsItsProjectAndEachLoadedProjectThatCompilesIt()
    {
        using var workspace = new Workspace();
        CollectionAssert.AreEqual(new[] { "examples/Shop/Shop.Rac/Shop.Rac.csproj" }, Projects(workspace, "examples/Shop/Shop.Rac/Spec/Order.cs"));
        CollectionAssert.AreEquivalent(new[] { "examples/Shop/Shop.Core/Shop.Core.csproj", "examples/Shop/Shop.Rac/Shop.Rac.csproj" },
            Projects(workspace, "examples/Shop/Shop.Core/Shared/Names.cs"), "A linked source builds the project that links it too.");
        // A new or deleted file belongs to the project above it, which no manifest says yet.
        CollectionAssert.AreEqual(new[] { "examples/Shop/Shop.Rac/Shop.Rac.csproj" }, Projects(workspace, "examples/Shop/Shop.Rac/Spec/Added.cs"));
        CollectionAssert.AreEqual(new[] { "examples/Shop/Shop.Rac/Shop.Rac.csproj" }, Projects(workspace, "examples/Shop/Shop.Rac/Shop.Rac.csproj"));
    }

    [TestMethod]
    public void AProjectThatALoadedProjectTakesIsBuiltButNotOneThatNothingLoads()
    {
        using var workspace = new Workspace();
        CollectionAssert.AreEqual(new[] { "examples/Shop/Shop.Generator/Shop.Generator.csproj" }, Projects(workspace, "examples/Shop/Shop.Generator/Generator.cs"));
        CollectionAssert.AreEqual(Array.Empty<string>(), Projects(workspace, "examples/Golden/result/Result.cs"));
        CollectionAssert.AreEqual(Array.Empty<string>(), Projects(workspace, "examples/Golden/result/result.csproj"));
    }

    [TestMethod]
    public void WhatABuildWritesBuildsNothing()
    {
        using var workspace = new Workspace();
        foreach (var output in new[] { "examples/Shop/Shop.Rac/obj/Release/net10.0/Shop.Rac.AssemblyInfo.cs", "artifacts/obj/Shop.Rac/release_net10.0/Shop.Rac.GlobalUsings.g.cs",
            "examples/Shop/Shop.Rac/bin/Release/net10.0/Shop.Rac.csproj" })
        {
            Assert.IsTrue(ManifestChanges.IsBuildOutput(workspace.Root, workspace.Path(output)), output);
            CollectionAssert.AreEqual(Array.Empty<string>(), Projects(workspace, output), output);
        }
        Assert.IsTrue(ManifestChanges.IsBuildOutput(workspace.Root, Path.GetFullPath(Path.Combine(workspace.Root, "..", "Other.cs"))));
        Assert.IsFalse(ManifestChanges.IsBuildOutput(workspace.Root, workspace.Path("examples/Shop/Shop.Rac/Spec/Order.cs")));
    }

    [TestMethod]
    public void ADirectoryFileBuildsTheLoadedProjectsUnderItsFolder()
    {
        using var workspace = new Workspace();
        CollectionAssert.AreEqual(new[] { "examples/Shop/Shop.Core/Shop.Core.csproj", "examples/Shop/Shop.Rac/Shop.Rac.csproj" }, Projects(workspace, "Directory.Build.props"));
        CollectionAssert.AreEqual(new[] { "examples/Shop/Shop.Rac/Shop.Rac.csproj" }, Projects(workspace, "examples/Shop/Shop.Rac/Directory.Build.targets"));
        CollectionAssert.AreEqual(Array.Empty<string>(), Projects(workspace, "examples/Golden/Directory.Build.props"));
    }

    [TestMethod]
    public void TheShapeChangesWithTheProjectsButNotWithTheDigests()
    {
        using var workspace = new Workspace();
        var loaded = workspace.Loaded();
        var shape = ManifestChanges.Shape(loaded, workspace.Root);
        var digests = loaded.Select(m => m with { Sources = m.Sources.Select(s => s with { Digest = "FF" }).ToArray() }).ToArray();
        Assert.AreEqual(shape, ManifestChanges.Shape(digests, workspace.Root), "The server reads the text of the sources itself.");
        var added = loaded.Select(m => m.Name == "Shop.Rac" ? m with { Sources = [.. m.Sources, new ManifestSource(workspace.Path("examples/Shop/Shop.Rac/Spec/Added.cs"), "00")] } : m);
        Assert.AreNotEqual(shape, ManifestChanges.Shape(added, workspace.Root));
        var symbol = loaded.Select(m => m with { Symbols = ["NET", "DEBUG"] });
        Assert.AreNotEqual(shape, ManifestChanges.Shape(symbol, workspace.Root));
    }

    [TestMethod]
    public void ARebuiltReferenceOfTheWorkspaceChangesTheShapeAndARebuiltAnalyzerIsReported()
    {
        using var workspace = new Workspace();
        var sdk = workspace.Path("artifacts/obj/RaC.Sdk/release_net10.0/ref/RaC.Sdk.dll");
        var generator = workspace.Path("artifacts/bin/Shop.Generator/release/Shop.Generator.dll");
        var core = workspace.Path("artifacts/bin/Shop.Core/release_net10.0/Shop.Core.dll");
        foreach (var file in new[] { sdk, generator, core })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "");
            File.SetLastWriteTimeUtc(file, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        }
        var loaded = workspace.Loaded().Select(m => m.Name == "Shop.Rac" ? m with { References = [.. m.References, sdk] } : m).ToArray();
        var shape = ManifestChanges.Shape(loaded, workspace.Root);
        var analyzers = ManifestChanges.Analyzers(loaded, workspace.Root);
        CollectionAssert.AreEqual(new[] { generator }, analyzers.Keys.ToArray(), "The SDK's analyzers are outside the workspace.");

        // A loaded project's output is read from its sources: its build changes nothing.
        File.SetLastWriteTimeUtc(core, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.AreEqual(shape, ManifestChanges.Shape(loaded, workspace.Root));
        File.SetLastWriteTimeUtc(sdk, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.AreNotEqual(shape, ManifestChanges.Shape(loaded, workspace.Root));
        File.SetLastWriteTimeUtc(generator, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.AreNotEqual(analyzers[generator], ManifestChanges.Analyzers(loaded, workspace.Root)[generator]);
    }
}
