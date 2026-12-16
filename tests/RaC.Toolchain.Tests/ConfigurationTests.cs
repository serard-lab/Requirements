using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RaC.Toolchain.Tests;

[TestClass]
public sealed class ConfigurationTests
{
    private const string Digest = "sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private static EngineSettings Engine(string directory, Overrides? overrides = null, params (string Name, string Value)[] environment) =>
        EngineSettings.Resolve(directory, overrides ?? new(), name => environment.FirstOrDefault(v => v.Name == name).Value);

    [TestMethod]
    [DataRow("engine: podman", "podman")]
    [DataRow("\"engine\": \"docker\"", "docker")]
    [DataRow("{ \"engine\": \"docker\", \"machine\": { \"cpus\": 2 } }", "docker")]
    public void ContainerFileNamesTheEngine(string text, string engine) => Assert.AreEqual(engine, ContainerFile.Parse(text, "x").Engine);

    [TestMethod]
    [DataRow("", "'engine' is missing")]
    [DataRow("machine:\n  name: a", "'engine' is missing")]
    [DataRow("engine: auto", "unknown engine 'auto'")]
    [DataRow("engine: podman\nimage: a", "x:2: ")]
    [DataRow("engine: podman\nengine: docker", "x:2: ")]
    [DataRow("engine: podman\nmachine:\n  memory: 8 GB", "is not a size")]
    [DataRow("engine: podman\nmachine:\n  cpus: 0", "at least 1")]
    [DataRow("engine: podman\nmachine:\n  name: --all", "not a valid name")]
    [DataRow("engine: podman\nmachine: --all", "not a valid name")]
    [DataRow("schema: 2\nengine: podman", "written for schema 2, but this RaC reads schema 1")]
    public void ContainerFileMistakesAreExplained(string text, string message) =>
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => ContainerFile.Parse(text, "x")).Message, message);

    [TestMethod]
    public void EngineOrderIsCommandLineThenEnvironmentThenNearestFile()
    {
        using var repository = new TestWorkspace();
        var root = repository.Write(".container.yaml", "engine: podman\nmachine:\n  name: shared\n  cpus: 3");
        var own = repository.Write("targets/php/.container.yaml", "engine: docker");
        var php = Path.GetDirectoryName(own)!;

        Assert.AreEqual(new("podman", root), Engine(repository.Root).Engine);
        Assert.AreEqual(new("docker", own), Engine(php).Engine);
        Assert.IsNull(Engine(php).Machine.Value, "A workspace's file replaces the shared one as a whole.");
        Assert.AreEqual(new("docker", "RAC_ENGINE"), Engine(repository.Root, null, ("RAC_ENGINE", "docker")).Engine);
        Assert.AreEqual(new("podman", "--engine"), Engine(php, new(Engine: "podman"), ("RAC_ENGINE", "docker")).Engine);
        Assert.ThrowsExactly<InvalidDataException>(() => Engine(repository.Root, new(Engine: "nerdctl")));
    }

    [TestMethod]
    public void MachineGoesWithTheEngineOfItsFile()
    {
        using var repository = new TestWorkspace();
        repository.Write(".container.yaml", "engine: podman\nmachine:\n  name: shared\n  cpus: 3");
        Assert.AreEqual("shared", Engine(repository.Root).Machine.Value!.Name);
        Assert.IsNull(Engine(repository.Root, new(Engine: "docker")).Machine.Value);
        var other = Engine(repository.Root, null, ("RAC_MACHINE", "mine")).Machine;
        Assert.AreEqual(new("mine", "RAC_MACHINE"), new Setting<string?>(other.Value!.Name, other.Source));
        Assert.AreEqual(3, other.Value.Cpus);
    }

    [TestMethod]
    public void AMachineCanBeNamedAlone()
    {
        var file = ContainerFile.Parse("schema: 1\nengine: podman\nmachine: lab", "x");
        Assert.AreEqual("lab", file.Machine!.Name);
        Assert.IsNull(file.Machine.Cpus);
    }

    [TestMethod]
    public void ALocalFileChangesTheSharedOneKeyByKey()
    {
        using var repository = new TestWorkspace();
        var shared = repository.Write(".container.yaml", "engine: podman\nmachine:\n  name: shared\n  cpus: 3");
        var local = repository.Write(".container.local.yaml", "# Mine\nschema: 1\nmachine: lab");
        var settings = Engine(Path.Combine(repository.Root, "targets"));
        Assert.AreEqual(new("podman", shared), settings.Engine);
        Assert.AreEqual(local, settings.Machine.Source);
        Assert.AreEqual(new MachineSettings { Name = "lab", Cpus = 3 }, settings.Machine.Value);

        repository.Write(".container.local.yaml", "engine: docker");
        settings = Engine(repository.Root);
        Assert.AreEqual(new("docker", local), settings.Engine);
        Assert.IsNull(settings.Machine.Value, "A Podman machine means nothing to Docker.");
    }

    [TestMethod]
    public void ALocalFileAloneNeedsAnEngine()
    {
        using var repository = new TestWorkspace();
        var local = repository.Write(".container.local.yaml", "machine: lab");
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => Engine(repository.Root)).Message, "'engine' is missing");
        repository.Write(".container.local.yaml", "engine: docker");
        Assert.AreEqual(new("docker", local), Engine(repository.Root).Engine);
    }

    [TestMethod]
    public void SearchStopsAtTheRepository()
    {
        using var outside = new TestWorkspace();
        outside.Write(".container.yaml", "engine: docker");
        Directory.CreateDirectory(Path.Combine(outside.Root, "inner", ".git"));
        Assert.IsNull(Engine(Path.Combine(outside.Root, "inner")).Engine.Value);
    }

    [TestMethod]
    public void EachSettingComesFromTheNearestLayer()
    {
        using var repository = new TestWorkspace();
        var root = repository.Write("rac.toolchain.json", $$"""
            { "pull": "never", "env": ["PROXY"], "targets": { "php": { "arch": "arm64", "default": "8.5",
              "versions": { "8.4": { "image": "docker.io/library/php:8.4-cli", "digest": "{{Digest}}" }, "8.5": { "build": "php.Containerfile" } } } } }
            """);
        var own = repository.Write("one/rac.toolchain.json", """{ "target": "php", "default": "8.4", "pull": "always" }""");
        var alone = repository.Write("two/rac.toolchain.json", """{ "target": "php", "versions": { "8.4": { "build": "mine.Containerfile" } } }""");

        var one = Toolchain.Resolve(Path.GetDirectoryName(own)!, null, null, new());
        Assert.AreEqual(new("8.4", own), one.Default);
        Assert.AreEqual(new("always", own), one.Pull);
        Assert.AreEqual(new("arm64", $"{root} (php)"), one.Arch);
        Assert.AreEqual(root, one.Env.Source);
        Assert.AreEqual(2, one.Versions.Value.Count);
        Assert.AreEqual(repository.Root, one.BuildDirectory, "An inherited Containerfile is relative to the file that names it.");

        var two = Toolchain.Resolve(repository.Root, Path.GetDirectoryName(alone), null, new());
        Assert.AreEqual("8.4", two.Default.Value, "The inherited default is about the versions that were replaced.");
        Assert.AreEqual(1, two.Versions.Value.Count);
        Assert.AreEqual(Path.GetDirectoryName(alone), two.BuildDirectory);

        Assert.AreEqual(new("8.5", "--version"), Toolchain.Resolve(Path.GetDirectoryName(own)!, null, null, new(Version: "8.5")).Default);
        var image = Toolchain.Resolve(Path.GetDirectoryName(own)!, null, null, new(Image: "docker.io/library/composer:2"));
        Assert.AreEqual(Toolchain.CustomVersion, image.Default.Value);
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => Toolchain.Resolve(Path.GetDirectoryName(own)!, null, null, new(Version: "7.4"))).Message, "8.4, 8.5");
    }

    [TestMethod]
    public void ADirectoryMustSayWhatItIs()
    {
        using var repository = new TestWorkspace();
        repository.Write("rac.toolchain.json", """{ "targets": { "rac": { "versions": { "net11.0": { "image": "a.b/sdk:11.0" } } } } }""");
        repository.Write("plain/file.txt", "");
        Assert.AreEqual("rac", Toolchain.Resolve(Path.Combine(repository.Root, "plain"), null, null, new()).Target);
        Assert.AreEqual(repository.Root, Toolchain.Resolve(Path.Combine(repository.Root, "plain"), null, null, new()).Workspace);
        Assert.ThrowsExactly<ArgumentException>(() => Toolchain.Resolve(repository.Root, Path.Combine(repository.Root, "plain"), null, new()));
        Assert.ThrowsExactly<ArgumentException>(() => Toolchain.Resolve(repository.Root, null, "php", new()));
    }

    [TestMethod]
    [DataRow("""{ "versions": {} }""", "'target'")]
    [DataRow("""{ "target": "php", "targets": {} }""", "'target'")]
    [DataRow("""{ "target": "php", "engine": "podman" }""", "engine")]
    [DataRow("""{ "target": "php", "target": "php" }""", "target")]
    [DataRow("""{ "target": "php", "versions": { "8.5": { } } }""", "either 'image' or 'build'")]
    [DataRow("""{ "target": "php", "versions": { "8.5": { "image": "a:1", "build": "b" } } }""", "either 'image' or 'build'")]
    [DataRow("""{ "target": "php", "versions": { "8.5": { "image": "php" } } }""", "with a tag")]
    [DataRow("""{ "target": "php", "versions": { "8.5": { "image": "--privileged:1" } } }""", "with a tag")]
    [DataRow("""{ "target": "php", "versions": { "8.5": { "image": "a:1", "digest": "sha256:1" } } }""", "not a digest")]
    [DataRow("""{ "target": "php", "env": ["TOKEN=secret"] }""", "'TOKEN' is not a name")]
    public void ToolchainFileMistakesAreExplained(string text, string message)
    {
        var error = Assert.ThrowsExactly<InvalidDataException>(() => ToolchainFile.Parse(text, "x")).Message;
        StringAssert.Contains(error, message);
        Assert.IsFalse(error.Contains("secret"), "A value written by mistake must not be repeated.");
    }

    /// <summary>The schemas guide editors, and the records decide. A field in one only would mislead someone.</summary>
    [TestMethod]
    [DataRow("rac-container", "", typeof(ContainerFile))]
    [DataRow("rac-container", "$defs/machine", typeof(MachineSettings))]
    [DataRow("rac-toolchain", "$defs/options", typeof(ToolchainOptions))]
    [DataRow("rac-toolchain", "$defs/options/properties/versions/additionalProperties", typeof(ImageSpec))]
    public void SchemasListTheFieldsThatAreRead(string schema, string path, Type type)
    {
        var directory = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(directory, "RaC.slnx"))) directory = Path.GetDirectoryName(directory) ?? throw new InvalidOperationException("Run the tests from a RaC build.");
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "meta", schema + ".schema.json")));
        var node = path.Split('/', StringSplitOptions.RemoveEmptyEntries).Aggregate(document.RootElement, (element, name) => element.GetProperty(name));
        CollectionAssert.AreEquivalent(
            type.GetProperties().Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)).ToArray(),
            node.GetProperty("properties").EnumerateObject().Select(p => p.Name).ToArray());
    }
}
