using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RaC.Toolchain.Tests;

[TestClass]
public sealed class RegistryTests
{
    private static RegistrySpec Spec(string target) => Target.Get(target).Registry!;
    private static string[] Names(PackageRegistry registry) => [.. registry.Packages.Select(package => $"{package.Name} {package.Version}")];

    private static PackageRegistry Open(TestWorkspace workspace, string target)
    {
        Directory.CreateDirectory(Path.Combine(workspace.Root, "Registries"));
        return PackageRegistry.Find(Path.Combine(workspace.Root, "app"), Spec(target))!;
    }

    /// <summary>Writes a file as a pack step would, and publishes it.</summary>
    private static PackageRegistry Publish(TestWorkspace workspace, string target, params (string Path, string Content)[] packed)
    {
        var registry = Open(workspace, target);
        PackageRegistry.Recreate(Path.Combine(workspace.Root, "app"), PackageRegistry.Packed);
        foreach (var (path, content) in packed) workspace.Write($"app/{PackageRegistry.Packed}/{path}", content);
        registry.Add(Path.Combine(workspace.Root, "app"));
        return registry;
    }

    private static void WriteCrate(string path, params (string Name, string Content)[] files)
    {
        using var archive = new TarWriter(new GZipStream(File.Create(path), CompressionMode.Compress));
        foreach (var (name, content) in files)
            archive.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(content)) });
    }

    [TestMethod]
    public void TheNearestRegistryIsFoundWithoutLeavingTheRepository()
    {
        using var workspace = new TestWorkspace();
        var inner = Path.Combine(workspace.Root, "examples", "App");
        Directory.CreateDirectory(inner);
        Assert.IsNull(PackageRegistry.Find(inner, Spec("rust")));

        Directory.CreateDirectory(Path.Combine(workspace.Root, "Registries"));
        var registry = PackageRegistry.Find(inner, Spec("rust"))!;
        Assert.AreEqual(Path.Combine(workspace.Root, "Registries", ".cargo", "feed"), registry.Feed);
        Assert.IsEmpty(registry.Packages, "The folder of a language is made by its first package.");

        Directory.CreateDirectory(Path.Combine(inner, ".git"));
        Assert.IsNull(PackageRegistry.Find(inner, Spec("rust")));
    }

    [TestMethod]
    [DataRow("typescript", "rac-local-result-0.1.0.tgz", "rac-local-result 0.1.0")]
    [DataRow("python", "rac_result-0.1.0-py3-none-any.whl", "rac_result 0.1.0")]
    [DataRow("python", "rac_result-1.0.0rc1-py3-none-any.whl", "rac_result 1.0.0rc1")]
    [DataRow("csharp", "Contracts.CSharp.0.1.0.nupkg", "Contracts.CSharp 0.1.0")]
    [DataRow("csharp", "RaC.Sdk.0.1.0-local.20261216003742.nupkg", "RaC.Sdk 0.1.0-local.20261216003742")]
    public void APackageInOneFileKeepsItsName(string target, string file, string expected)
    {
        using var workspace = new TestWorkspace();
        var registry = Publish(workspace, target, (file, "content"), (".gitignore", "*"));
        CollectionAssert.AreEqual(new[] { expected }, Names(registry));
        Assert.AreEqual("content", File.ReadAllText(Path.Combine(registry.Feed, file)));
        Assert.IsFalse(File.Exists(Path.Combine(registry.Feed, ".gitignore")), "uv writes it beside the wheel.");
    }

    [TestMethod]
    public void AComposerPackageIsNamedByItsManifest()
    {
        using var workspace = new TestWorkspace();
        var registry = Publish(workspace, "php", ("result/composer.json", """{ "name": "rac-local/result", "version": "0.1.0" }"""), ("result/src/Result.php", "<?php"));
        CollectionAssert.AreEqual(new[] { "rac-local-result 0.1.0" }, Names(registry));
        Assert.IsTrue(File.Exists(Path.Combine(registry.Feed, "rac-local-result-0.1.0", "src", "Result.php")));

        Assert.ThrowsExactly<ToolchainException>(() => Publish(workspace, "php", ("result/composer.json", """{ "name": "rac-local/result" }""")), "It has no version.");
        Assert.ThrowsExactly<ToolchainException>(() => Publish(workspace, "php", ("result/composer.json", """{ "name": "../../result", "version": "0.1.0" }""")));
        CollectionAssert.AreEqual(new[] { "rac-local-result 0.1.0" }, Names(registry), "A failure changes nothing.");
        Assert.HasCount(1, Directory.GetFileSystemEntries(registry.Feed), "No unfinished package is left.");
    }

    [TestMethod]
    public void AModuleCanHaveSeveralVersions()
    {
        using var workspace = new TestWorkspace();
        Publish(workspace, "powershell", ("Result/0.1.0/Result.psd1", "old"), ("Result/0.1.0/Old.ps1", ""));
        Publish(workspace, "powershell", ("Result/0.2.0/Result.psd1", ""));
        var registry = Publish(workspace, "powershell", ("Result/0.1.0/Result.psd1", "new"));
        CollectionAssert.AreEqual(new[] { "Result 0.1.0", "Result 0.2.0" }, Names(registry));
        Assert.AreEqual("new", workspace.Read("Registries/.powershell/feed/Result/0.1.0/Result.psd1"));
        Assert.IsFalse(File.Exists(Path.Combine(registry.Feed, "Result", "0.1.0", "Old.ps1")), "The whole version is replaced.");
    }

    [TestMethod]
    public void ACrateIsUnpackedWithItsChecksum()
    {
        using var workspace = new TestWorkspace();
        var registry = Open(workspace, "rust");
        var packed = PackageRegistry.Recreate(Path.Combine(workspace.Root, "app"), PackageRegistry.Packed);
        WriteCrate(Path.Combine(packed, "result-0.1.0.crate"), ("result-0.1.0/Cargo.toml", "[package]"), ("result-0.1.0/src/lib.rs", ""));
        registry.Add(Path.Combine(workspace.Root, "app"));
        CollectionAssert.AreEqual(new[] { "result 0.1.0" }, Names(registry));
        StringAssert.Matches(workspace.Read("Registries/.cargo/feed/result-0.1.0/.cargo-checksum.json"), new("""^\{"files":\{\},"package":"[0-9a-f]{64}"\}$"""));

        WriteCrate(Path.Combine(packed, "result-0.1.0.crate"), ("../outside.txt", ""));
        try
        {
            registry.Add(Path.Combine(workspace.Root, "app"));
            Assert.Fail("The archive writes outside its folder.");
        }
        catch (Exception error) when (error is IOException or ToolchainException) { }
        Assert.IsFalse(File.Exists(Path.Combine(registry.Feed, "outside.txt")));
        CollectionAssert.AreEqual(new[] { "result 0.1.0" }, Names(registry));
    }

    [TestMethod]
    public void AWorkspaceGetsAnExactCopy()
    {
        using var workspace = new TestWorkspace();
        var app = Path.Combine(workspace.Root, "app");
        var registry = Publish(workspace, "powershell", ("Result/0.1.0/Result.psd1", "published"));
        workspace.Write($"app/{PackageRegistry.Local}/Removed/0.1.0/Removed.psd1", "");
        PackageRegistry.CopyTo(app, registry);
        Assert.AreEqual("published", workspace.Read($"app/{PackageRegistry.Local}/Result/0.1.0/Result.psd1"));
        Assert.IsFalse(Directory.Exists(Path.Combine(app, PackageRegistry.Local, "Removed")));

        workspace.Write($"app/{PackageRegistry.Local}/Result/0.1.0/Result.psd1", "changed in a container");
        Assert.AreEqual("published", workspace.Read("Registries/.powershell/feed/Result/0.1.0/Result.psd1"));
        PackageRegistry.CopyTo(app, null);
        Assert.IsEmpty(Directory.GetFileSystemEntries(Path.Combine(app, PackageRegistry.Local)));
    }

    [TestMethod]
    public void ALinkMadeByAContainerIsNeverFollowed()
    {
        using var workspace = new TestWorkspace();
        var app = Path.Combine(workspace.Root, "app");
        var secret = workspace.Write("outside/secret.txt", "secret");
        var registry = Open(workspace, "php");
        workspace.Write($"app/{PackageRegistry.Packed}/result/composer.json", """{ "name": "rac-local/result", "version": "0.1.0" }""");
        try
        {
            File.CreateSymbolicLink(Path.Combine(app, PackageRegistry.Packed, "result", "stolen.txt"), secret);
            Directory.CreateSymbolicLink(Path.Combine(app, PackageRegistry.Local), Path.GetDirectoryName(secret)!);
        }
        catch (IOException) { Assert.Inconclusive("This computer does not let the user create links."); }
        catch (UnauthorizedAccessException) { Assert.Inconclusive("This computer does not let the user create links."); }

        StringAssert.Contains(Assert.ThrowsExactly<ToolchainException>(() => registry.Add(app)).Message, "is a link");
        PackageRegistry.CopyTo(app, registry);
        Assert.IsNull(new DirectoryInfo(Path.Combine(app, PackageRegistry.Local)).LinkTarget);
        Assert.IsTrue(File.Exists(secret));
    }

    [TestMethod]
    public void AnEmptyResultIsAnError()
    {
        using var workspace = new TestWorkspace();
        Assert.ThrowsExactly<ToolchainException>(() => Publish(workspace, "rust"));
    }

    [TestMethod]
    public async Task ARunGetsTheRegistryAndReadsItsPackagesAgain()
    {
        using var workspace = new TestWorkspace();
        Publish(workspace, "python", ("rac_result-0.1.0-py3-none-any.whl", ""));
        workspace.Write("app/rac.toolchain.json", """{ "target": "python", "versions": { "custom": { "image": "example.org/python:1" } } }""");
        var toolchain = Toolchain.Resolve(workspace.Root, Path.Combine(workspace.Root, "app"), null, new());
        var fake = new FakeEngine();
        var engine = await ContainerEngine.ConnectAsync(fake, new(new("podman", "test"), new(null, "default")), default);
        await new ToolchainRunner(engine, TextWriter.Null).RunAsync(toolchain, "custom", Target.Get("python").Test!(null), [], default, install: true);
        Assert.IsTrue(File.Exists(Path.Combine(workspace.Root, "app", PackageRegistry.Local, "rac_result-0.1.0-py3-none-any.whl")));
        Assert.HasCount(1, fake.Calls.Where(call => call.EndsWith(" uv sync --refresh-package rac_result")).ToArray());
        Assert.HasCount(1, fake.Calls.Where(call => call.EndsWith(" uv run --no-sync pytest")).ToArray());
    }

    [TestMethod]
    public void EveryLanguageHasItsOwnRegistry()
    {
        var registries = Target.All.Where(target => target.Registry != null).ToDictionary(target => target.Name, target => target.Registry!);
        // rac itself publishes through its build: Registries/.nuget/Publish.targets.
        CollectionAssert.AreEquivalent(new[] { "csharp", "typescript", "php", "python", "rust", "powershell" }, registries.Keys);
        CollectionAssert.AllItemsAreUnique(registries.Values.Select(spec => spec.Folder).ToArray());
        foreach (var (target, spec) in registries)
        {
            var command = string.Join(' ', spec.Pack("result")[^1].Command);
            StringAssert.Contains(command, "result", target);
            StringAssert.Contains(command, PackageRegistry.Packed, target);
        }
    }

    [TestMethod]
    public void OnlyAWorkspaceNamesProductsToPublish()
    {
        const string versions = "\"versions\": { \"1\": { \"image\": \"example.org/a:1\" } }";
        ToolchainFile Parse(string text) => ToolchainFile.Parse(text, "rac.toolchain.json");
        CollectionAssert.AreEqual(new[] { "@rac-local/result" }, Parse($$"""{ "target": "typescript", {{versions}}, "publish": ["@rac-local/result"] }""").Publish);
        Assert.ThrowsExactly<InvalidDataException>(() => Parse($$"""{ "targets": { "rust": { {{versions}} } }, "publish": ["result"] }"""));
        foreach (var name in new[] { "--all", "a b", "", "'; exit", "../result", "a/b/c", "result\\n" })
            Assert.ThrowsExactly<InvalidDataException>(() => Parse($$"""{ "target": "rust", {{versions}}, "publish": ["{{name}}"] }"""), name);
    }
}
