using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RaC.Toolchain.Tests;

[TestClass]
public sealed class RunnerTests
{
    private static readonly Step[] OneCheck = [new(true, "phpunit")];
    private static readonly EngineSettings Podman = new(new("podman", "test"), new(null, "default"));

    private static Toolchain Php(TestWorkspace workspace, string options = "")
    {
        workspace.Write("rac.toolchain.json", $$"""{ "target": "php", {{options}} "versions": { "8.5": { "image": "docker.io/library/php:8.5-cli" } } }""");
        return Toolchain.Resolve(workspace.Root, null, null, new());
    }

    private static async Task<(RunResult Result, string Messages)> Run(FakeEngine fake, Toolchain toolchain, IReadOnlyList<Step>? steps = null, CancellationToken cancel = default)
    {
        var messages = new StringWriter();
        var engine = await ContainerEngine.ConnectAsync(fake, Podman, default);
        return (await new ToolchainRunner(engine, messages).RunAsync(toolchain, toolchain.Default.Value, steps ?? OneCheck, [], cancel), messages.ToString());
    }

    [TestMethod]
    public async Task TheDependenciesAreInstalledFirstWhenAsked()
    {
        using var workspace = new TestWorkspace();
        var toolchain = Php(workspace);
        string[] Commands(FakeEngine fake) => [.. fake.Calls.Where(call => call.Contains(" exec --workdir /work ")).Select(call => call[(call.IndexOf(" rac-php-", StringComparison.Ordinal) + 1)..].Split(' ', 2)[1])];

        var installing = new FakeEngine();
        await new ToolchainRunner(await ContainerEngine.ConnectAsync(installing, Podman, default), TextWriter.Null)
            .RunAsync(toolchain, toolchain.Default.Value, OneCheck, [], default, install: true);
        CollectionAssert.AreEqual(new[] { "composer install --no-interaction --no-progress", "phpunit" }, Commands(installing));

        var plain = new FakeEngine();
        await new ToolchainRunner(await ContainerEngine.ConnectAsync(plain, Podman, default), TextWriter.Null)
            .RunAsync(toolchain, toolchain.Default.Value, OneCheck, [], default);
        CollectionAssert.AreEqual(new[] { "phpunit" }, Commands(plain));
    }

    [TestMethod]
    public async Task InstallingWritesTheDependencyFolderToTheHost()
    {
        using var workspace = new TestWorkspace();
        var toolchain = Php(workspace);
        var fake = new FakeEngine();
        var run = await new ToolchainRunner(await ContainerEngine.ConnectAsync(fake, Podman, default), TextWriter.Null).InstallAsync(toolchain, toolchain.Default.Value, default);
        Assert.AreEqual(new(0, true), run);
        Assert.IsTrue(Directory.Exists(Path.Combine(workspace.Root, "vendor")), "An engine cannot mount a folder that does not exist.");
        StringAssert.Contains(fake.Calls.Single(call => call.StartsWith("podman create ")), $"--mount type=bind,source={Path.Combine(workspace.Root, "vendor")},target=/work/vendor ");
        Assert.AreEqual(1, fake.Calls.Count(call => call.EndsWith(" composer install --no-interaction --no-progress", StringComparison.Ordinal)));
        Assert.IsTrue(fake.Calls.Any(call => call.Contains("find 'vendor' -type l", StringComparison.Ordinal)), "The links are listed for the host.");
    }

    [TestMethod]
    public async Task AFailedInstallStopsTheRunBeforeTheChecks()
    {
        using var workspace = new TestWorkspace();
        var toolchain = Php(workspace);
        var fake = new FakeEngine((_, arguments) => arguments.Contains("install") ? new(2, "", "") : null);
        var run = await new ToolchainRunner(await ContainerEngine.ConnectAsync(fake, Podman, default), TextWriter.Null)
            .RunAsync(toolchain, toolchain.Default.Value, OneCheck, [], default, install: true);
        Assert.AreEqual(new(2, false), run);
        Assert.IsFalse(fake.Calls.Any(call => call.EndsWith(" phpunit", StringComparison.Ordinal)));
    }

    private static void AssertRemoved(FakeEngine fake) =>
        StringAssert.StartsWith(fake.Calls[^1], "podman rm --force --volumes rac-php-", "The container must be removed last.");

    [TestMethod]
    public async Task SourcesAreReadOnlyAndOnlyTheOutputFolderIsWritable()
    {
        using var workspace = new TestWorkspace();
        foreach (var path in new[] { "src/a.php", "vendor/library.php", "composer.json", ".rac/bin/rac" }) workspace.Write(path, "");
        var fake = new FakeEngine();
        Assert.AreEqual(new(0, true), (await Run(fake, Php(workspace))).Result);

        var create = fake.Calls.Single(call => call.StartsWith("podman create "));
        string Bind(string name) => $"--mount type=bind,source={Path.Combine(workspace.Root, name.Replace('/', Path.DirectorySeparatorChar))},target=/work/{name}";
        foreach (var name in new[] { "src", "composer.json", "rac.toolchain.json", ".rac/bin" }) StringAssert.Contains(create, Bind(name) + ",readonly ");
        StringAssert.Contains(create, Bind(".rac") + " ");
        Assert.AreEqual(5, create.Split("--mount ").Length - 1, "Neither .git nor the host's dependencies are visible.");
        AssertRemoved(fake);
    }

    [TestMethod]
    public async Task AFolderThatTheBuildWritesToIsReplacedByAnEmptyOne()
    {
        using var workspace = new TestWorkspace();
        workspace.Write("rac.toolchain.json", """{ "target": "rac", "versions": { "custom": { "image": "example.org/sdk:1" } } }""");
        var toolchain = Toolchain.Resolve(workspace.Root, null, null, new());
        const string volume = "--volume /work/Registries/.nuget/feed ";

        FakeEngine Sdk() => new((_, arguments) => arguments.Contains("--list-runtimes") ? new(0, "Microsoft.NETCore.App 10.0.1", "") : null);
        var fake = Sdk();
        await Run(fake, toolchain);
        Assert.IsFalse(fake.Calls.Any(call => call.Contains(volume)), "An engine cannot create the folder in read-only sources.");

        workspace.Write("Registries/.nuget/feed/Result.CSharp.0.1.0.nupkg", "");
        fake = Sdk();
        await Run(fake, toolchain);
        StringAssert.Contains(fake.Calls.Single(call => call.StartsWith("podman create ")), volume);
    }

    [TestMethod]
    public void ACommandCanBeAllowedToChangeChosenPaths()
    {
        using var workspace = new TestWorkspace();
        foreach (var path in new[] { "src/app/a.php", "docs/a.md", "a.txt" }) workspace.Write(path, "");
        string[] Writable(params string[] paths) =>
            [.. WorkspaceMounts.Create(workspace.Root, [], paths).Where(m => !m.ReadOnly).Select(m => m.Target)];

        CollectionAssert.AreEqual(new[] { "/work/src/app", "/work/a.txt", "/work/.rac" }, Writable("src/app", "a.txt"));
        var targets = WorkspaceMounts.Create(workspace.Root, [], ["docs", "src/app"]).Select(m => m.Target).ToArray();
        CollectionAssert.AllItemsAreUnique(targets, "An engine refuses two mounts on one path.");
        CollectionAssert.Contains(targets, "/work/src");
        foreach (var path in new[] { "", ".", "..", "src/../..", "/etc", "src\\app", ".git", ".git/hooks", ".rac/bin", "missing" })
            Assert.ThrowsExactly<ArgumentException>(() => Writable(path), path);
    }

    [TestMethod]
    [DataRow("NUL", true)]
    [DataRow("aux.txt", true)]
    [DataRow("null", false)]
    [DataRow("console", false)]
    public void WindowsDeviceNamesAreNotMounted(string name, bool device) => Assert.AreEqual(device, WorkspaceMounts.IsDeviceName(name));

    [TestMethod]
    public void APathThatEnginesCannotMountIsExplained() =>
        StringAssert.Contains(Assert.ThrowsExactly<ArgumentException>(() => new Mount("/a,b", "/work/a", true).Argument).Message, "comma");

    [TestMethod]
    public async Task HostProgramsAreRunAndMissingOnesReported()
    {
        var host = new HostCommands();
        var run = await host.RunAsync("dotnet", ["--version"], default);
        Assert.AreEqual(0, run.ExitCode);
        StringAssert.Matches(run.Output, new(@"^\d+\.\d+"));
        Assert.AreEqual(CommandResult.NotFound, (await host.RunAsync("rac-no-such-program", [], default)).ExitCode);
        Assert.AreEqual(CommandResult.NotFound, await host.ShowAsync("rac-no-such-program", [], default));
    }

    [TestMethod]
    public async Task AFailedCheckContinuesAndAFailedPreparationStops()
    {
        using var workspace = new TestWorkspace();
        var php = Php(workspace);
        var fake = new FakeEngine { OnStep = arguments => arguments[^1] == "bad" ? 5 : 0 };
        Assert.AreEqual(new(5, true), (await Run(fake, php, [new(true, "bad"), new(true, "later")])).Result);
        Assert.IsTrue(fake.Calls.Any(call => call.EndsWith(" later")));

        fake = new FakeEngine { OnStep = _ => 5 };
        Assert.AreEqual(new(5, false), (await Run(fake, php, [new(false, "build"), new(true, "later")])).Result);
        Assert.IsFalse(fake.Calls.Any(call => call.EndsWith(" later")));
        AssertRemoved(fake);
    }

    [TestMethod]
    public async Task AnEngineThatFailsDuringTheRunLeavesNoContainer()
    {
        using var workspace = new TestWorkspace();
        var php = Php(workspace);
        foreach (var failing in new[] { "create", "start" })
        {
            var fake = new FakeEngine((_, arguments) => arguments[0] == failing ? new(125, "", "broken\nmore") : null);
            var error = await Assert.ThrowsExactlyAsync<ToolchainException>(() => Run(fake, php));
            StringAssert.EndsWith(error.Message, "failed: broken");
            AssertRemoved(fake);
        }
    }

    [TestMethod]
    public async Task StoppingARunRemovesItsContainer()
    {
        using var workspace = new TestWorkspace();
        using var stop = new CancellationTokenSource();
        var fake = new FakeEngine { OnStep = _ => { stop.Cancel(); return 0; } };
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => Run(fake, Php(workspace), cancel: stop.Token));
        AssertRemoved(fake);
    }

    [TestMethod]
    public async Task AWrongOrMissingToolStopsBeforeTheFirstCommand()
    {
        using var workspace = new TestWorkspace();
        var php = Php(workspace);
        var old = new FakeEngine((_, arguments) => arguments.Contains("php") ? new(0, "PHP 8.4.2 (cli)", "") : null);
        StringAssert.Contains((await Assert.ThrowsExactlyAsync<ToolchainException>(() => Run(old, php))).Message, "php is 8.4.2, expected 8.5");
        var missing = new FakeEngine((_, arguments) => arguments.Contains("composer") ? new(127, "", "") : null);
        StringAssert.Contains((await Assert.ThrowsExactlyAsync<ToolchainException>(() => Run(missing, php))).Message, "composer is missing");
        Assert.IsFalse(missing.Calls.Any(call => call.Contains("phpunit")));
        AssertRemoved(missing);
    }

    [TestMethod]
    public void AVersionMatchesWholeNumbersOnly()
    {
        var probe = new ToolProbe("dotnet", [], VersionOfTarget: true);
        Assert.IsNull(probe.Check("net11.0", 0, "11.0.101"));
        Assert.IsNotNull(probe.Check("8.1", 0, "8.10.2"));
        Assert.IsNull(probe.Check("26", 0, "v26.15.0"));
        Assert.IsNull(probe.Check(Toolchain.CustomVersion, 0, "1.0"));
    }

    [TestMethod]
    public async Task ForwardedVariablesAreNamedButTheirValuesNeverShown()
    {
        using var workspace = new TestWorkspace();
        const string name = "RAC_TEST_SECRET", value = "hunter2-value";
        Environment.SetEnvironmentVariable(name, value);
        try
        {
            var fake = new FakeEngine();
            var (_, messages) = await Run(fake, Php(workspace, $"\"env\": [\"{name}\", \"RAC_TEST_UNSET\"],"));
            Assert.IsTrue(fake.Calls.Any(call => call.Contains($"--env {name} ")));
            Assert.IsFalse(fake.Calls.Append(messages).Any(text => text.Contains(value)));
            StringAssert.Contains(messages, "RAC_TEST_UNSET is not set");
        }
        finally { Environment.SetEnvironmentVariable(name, null); }
    }

    [TestMethod]
    public async Task NoEngineIsExplainedAndNothingElseIsTried()
    {
        var fake = new FakeEngine((program, _) => program == "podman" ? new(125, "", "cannot connect\ndetails") : new(CommandResult.NotFound, "", ""));
        var any = new EngineSettings(new(null, "default"), new(null, "default"));
        var error = await Assert.ThrowsExactlyAsync<ToolchainException>(() => ContainerEngine.ConnectAsync(fake, any, default));
        StringAssert.Contains(error.Message, "podman machine start");
        StringAssert.Contains(error.Message, "docker is not installed");
        CollectionAssert.AreEqual(new[] { "podman", "docker" }, fake.Calls.Select(call => call.Split(' ')[0]).ToArray());
        fake.Calls.Clear();
        await Assert.ThrowsExactlyAsync<ToolchainException>(() => ContainerEngine.ConnectAsync(fake, Podman, default));
        Assert.AreEqual(1, fake.Calls.Count, "A chosen engine has no substitute.");
    }

    [TestMethod]
    public void EngineInformationIsReadFromPodmanAndDocker()
    {
        Assert.AreEqual(("6.2.1", 4, 8589934592), ContainerEngine.ReadInfo(FakeEngine.PodmanInfo));
        Assert.AreEqual(("29.1.0", 2, 1024), ContainerEngine.ReadInfo("""{"ServerVersion":"29.1.0","NCPU":2,"MemTotal":1024}"""));
        Assert.AreEqual("", ContainerEngine.ReadInfo("""{"ServerErrors":["stopped"]}""").Version);
        Assert.AreEqual("", ContainerEngine.ReadInfo("""{"ServerVersion":"","NCPU":0,"MemTotal":0}""").Version);
    }

    [TestMethod]
    public void AMachineIsAPodmanConnectionOrADockerContext()
    {
        var machine = new MachineSettings { Name = "rac" };
        CollectionAssert.AreEqual(new[] { "--connection", "rac" }, ContainerEngine.Connection("podman", machine, linux: false));
        CollectionAssert.AreEqual(new[] { "--connection", "rac-root" }, ContainerEngine.Connection("podman", machine with { Rootful = true }, linux: false));
        CollectionAssert.AreEqual(Array.Empty<string>(), ContainerEngine.Connection("podman", machine, linux: true));
        CollectionAssert.AreEqual(new[] { "--context", "rac" }, ContainerEngine.Connection("docker", machine, linux: true));
    }

    [TestMethod]
    public async Task SetupMakesACachedImageFromThePinnedOne()
    {
        using var workspace = new TestWorkspace();
        var digest = "sha256:" + new string('b', 64);
        workspace.Write("rac.toolchain.json", $$"""
            { "target": "php", "versions": { "8.5": { "image": "registry:5000/php:8.5-cli", "digest": "{{digest}}", "setup": ["echo \"a b\" && true"] } } }
            """);
        var toolchain = Toolchain.Resolve(workspace.Root, null, null, new());
        var plan = ContainerEngine.Plan(toolchain, "8.5");
        Assert.AreEqual("registry:5000/php@" + digest, plan[0].Reference);
        Assert.AreEqual($"FROM {plan[0].Reference}\nUSER 0\nRUN [\"/bin/sh\",\"-ec\",\"echo \\u0022a b\\u0022 \\u0026\\u0026 true\"]\n", plan[1].Containerfile);

        var fake = new FakeEngine((_, arguments) => arguments is ["image", ..] ? new(1, "", "") : null);
        var engine = await ContainerEngine.ConnectAsync(fake, Podman, default);
        Assert.AreEqual(plan[1].Reference, await engine.PrepareImageAsync(toolchain, "8.5", default));
        Assert.AreEqual(1, fake.Calls.Count(call => call.StartsWith("podman pull ")));
        Assert.AreEqual(1, fake.Calls.Count(call => call.StartsWith("podman build ")));

        fake = new FakeEngine();
        await (await ContainerEngine.ConnectAsync(fake, Podman, default)).PrepareImageAsync(toolchain, "8.5", default);
        Assert.IsFalse(fake.Calls.Any(call => call.StartsWith("podman pull ") || call.StartsWith("podman build ")), "A finished image is reused.");
    }
}
