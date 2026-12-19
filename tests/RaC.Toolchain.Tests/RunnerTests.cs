using System.Text.RegularExpressions;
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

    private static void AssertRemoved(FakeEngine fake, string prefix = "rac-php-") =>
        StringAssert.StartsWith(fake.Calls[^1], "podman rm --force --volumes " + prefix, "The container must be removed last.");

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

    // The rac target, whose build a volume can keep. ps answers with this run's container, then with the given others in turn.
    private static (Toolchain Toolchain, FakeEngine Fake) KeptBuild(TestWorkspace workspace, params string[] others)
    {
        workspace.Write("rac.toolchain.json", """{ "target": "rac", "versions": { "custom": { "image": "example.org/sdk:1" } } }""");
        var ours = "";
        var checks = 0;
        var fake = new FakeEngine((_, arguments) =>
        {
            if (arguments is ["create", "--name", var name, ..]) ours = name;
            if (arguments is ["ps", ..]) return new(0, ours + "\n" + others[Math.Min(checks++, others.Length - 1)], "");
            return arguments.Contains("--list-runtimes") ? new(0, "Microsoft.NETCore.App 10.0.1", "") : null;
        });
        return (Toolchain.Resolve(workspace.Root, null, null, new()), fake);
    }

    private static async Task<string> RunKept(FakeEngine fake, Toolchain toolchain, string volume = "rac-build-test")
    {
        var messages = new StringWriter();
        var runner = new ToolchainRunner(await ContainerEngine.ConnectAsync(fake, Podman, default), messages) { VolumeChecks = 3, Pause = _ => Task.CompletedTask };
        Assert.AreEqual(new(0, true), await runner.RunAsync(toolchain, toolchain.Default.Value, OneCheck, [], default, buildVolume: volume));
        return messages.ToString();
    }

    [TestMethod]
    public async Task AKeptBuildIsMountedAtTheBuildFolderOnceAClosingServerReleasesIt()
    {
        using var workspace = new TestWorkspace();
        var (toolchain, fake) = KeptBuild(workspace, "closing-server", "");
        workspace.Write("Registries/.nuget/feed/.gitkeep", "");
        var messages = await RunKept(fake, toolchain);
        var create = fake.Calls.Single(call => call.StartsWith("podman create "));
        StringAssert.Contains(create, "--volume rac-build-test:/work/artifacts ");
        // The registry that the build publishes to is kept with it, or each run would publish and build again.
        StringAssert.Contains(create, "--volume rac-build-test-registries-nuget-feed:/work/Registries/.nuget/feed ");
        StringAssert.Contains(messages, "Waiting for closing-server to release the build volume rac-build-test.");
        Assert.AreEqual(2, fake.Calls.Count(call => call.StartsWith("podman ps --filter volume=rac-build-test ")), "This run's own container does not count.");
        Assert.IsTrue(fake.Calls.Any(call => call.EndsWith(" phpunit", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ABuildVolumeThatStaysInUseIsLeftToTheOtherServer()
    {
        foreach (var others in new[] { new[] { "other-server" }, null })
        {
            using var workspace = new TestWorkspace();
            var (toolchain, fake) = KeptBuild(workspace, others ?? [""]);
            if (others == null)
                fake = new FakeEngine((_, arguments) => arguments is ["ps", ..] ? new(125, "", "no ps here\nmore")
                    : arguments.Contains("--list-runtimes") ? new(0, "Microsoft.NETCore.App 10.0.1", "") : null);
            var messages = await RunKept(fake, toolchain);
            var creates = fake.Calls.Where(call => call.StartsWith("podman create ")).ToArray();
            Assert.AreEqual(2, creates.Length);
            StringAssert.Contains(creates[0], "--volume rac-build-test:");
            Assert.IsFalse(creates[1].Contains("rac-build-test"), "The second container builds in a folder of its own.");
            var removed = fake.Calls.FindIndex(call => call.StartsWith("podman rm --force --volumes "));
            Assert.IsTrue(removed > 0 && removed < fake.Calls.IndexOf(creates[1]), "The first container is removed before the second is made.");
            Assert.IsTrue(fake.Calls.FindIndex(call => call.EndsWith(" phpunit", StringComparison.Ordinal)) > fake.Calls.IndexOf(creates[1]));
            StringAssert.Contains(messages, others == null ? "A container that podman cannot list (no ps here) still uses" : "other-server still uses the build volume rac-build-test.");
            Assert.AreEqual(others == null ? 1 : 3, fake.Calls.Count(call => call.StartsWith("podman ps ")), "An engine that cannot list is not asked again.");
            AssertRemoved(fake, "rac-rac-");
        }
    }

    [TestMethod]
    public async Task AContainerWhoseServerEndedGoesAwayWithoutTheRunner()
    {
        using var workspace = new TestWorkspace();
        var fake = new FakeEngine();
        await Run(fake, Php(workspace), [new(false, "build"), new(true, "server", "--stdio") { Interactive = true }]);
        var create = fake.Calls.Single(call => call.StartsWith("podman create "));
        StringAssert.Contains(create, " --rm ");
        StringAssert.Contains(create, " --entrypoint sh docker.io/library/php:8.5-cli -c while sleep 1; do if [ -e /tmp/rac-ended ]; then sleep 10; exit 0; fi; done");
        // The server says that it ended, so that its container stops itself when no runner is left to remove it.
        StringAssert.EndsWith(fake.Calls.Single(call => call.Contains(" --interactive ")), " sh -c \"$@\"; code=$?; touch /tmp/rac-ended; exit $code sh server --stdio");
        StringAssert.EndsWith(fake.Calls.Single(call => call.StartsWith("podman exec ") && call.EndsWith(" build")), " build");
    }

    // A build and a server of the rac target, with the fingerprint 1a2b3c. The volume answers its check with an exit code.
    private static async Task<(RunResult Result, FakeEngine Fake, string Messages)> RunFingerprinted(int compared, int build = 0, string? volume = "rac-build-test")
    {
        using var workspace = new TestWorkspace();
        workspace.Write("rac.toolchain.json", """{ "target": "rac", "versions": { "custom": { "image": "example.org/sdk:1" } } }""");
        var toolchain = Toolchain.Resolve(workspace.Root, null, null, new());
        var fake = new FakeEngine((_, arguments) => arguments is ["ps", ..] ? new(0, "", "")
            : arguments.Contains("--list-runtimes") ? new(0, "Microsoft.NETCore.App 10.0.1", "")
            : arguments.Any(argument => argument.StartsWith("old=", StringComparison.Ordinal)) ? new(compared, "", compared > 2 ? "no such container\nmore" : "")
            : null) { OnStep = arguments => arguments[^1] == "build" ? build : 0 };
        var messages = new StringWriter();
        var runner = new ToolchainRunner(await ContainerEngine.ConnectAsync(fake, Podman, default), messages);
        var result = await runner.RunAsync(toolchain, toolchain.Default.Value, [new(false, "build"), new(true, "server") { Interactive = true }], [], default,
            buildVolume: volume, fingerprint: "1a2b3c");
        return (result, fake, messages.ToString());
    }

    private const string Fingerprint = " sh /work/artifacts/.rac-fingerprint 1a2b3c example.org/sdk:1";

    [TestMethod]
    public async Task AKeptBuildWhoseFingerprintIsTheSameIsSkipped()
    {
        var (result, fake, messages) = await RunFingerprinted(0);
        Assert.AreEqual(new(0, true), result);
        // The image that ran the build counts too.
        StringAssert.EndsWith(fake.Calls.Single(call => call.Contains(" old=$(cat ")), Fingerprint);
        Assert.IsFalse(fake.Calls.Any(call => call.EndsWith(" build", StringComparison.Ordinal)));
        Assert.IsFalse(fake.Calls.Any(call => call.Contains(" printf ")), "The volume holds it already.");
        Assert.IsTrue(fake.Calls.Any(call => call.EndsWith(" sh server", StringComparison.Ordinal)));
        StringAssert.Contains(messages, "Checked the tools and the last build in ");
        StringAssert.Contains(messages, "Nothing that the build reads changed since the last one (fingerprint 1a2b3c): its steps are skipped.");
    }

    [TestMethod]
    [DataRow(1, "What the build reads changed since the last one (fingerprint 1a2b3c now): it runs again.")]
    [DataRow(2, "The build volume holds no build that finished: the build runs.")]
    [DataRow(125, "The fingerprint of the last build cannot be read (no such container): the build runs.")]
    public async Task AnotherFingerprintIsKeptOnceTheBuildSucceeds(int compared, string message)
    {
        var (result, fake, messages) = await RunFingerprinted(compared);
        Assert.AreEqual(new(0, true), result);
        StringAssert.Contains(messages, message);
        var build = fake.Calls.FindIndex(call => call.EndsWith(" build", StringComparison.Ordinal));
        var kept = fake.Calls.FindIndex(call => call.Contains(" printf ") && call.EndsWith(Fingerprint, StringComparison.Ordinal));
        var server = fake.Calls.FindIndex(call => call.EndsWith(" sh server", StringComparison.Ordinal));
        // The server runs as long as the editor, so the fingerprint is kept before it starts.
        Assert.IsTrue(build >= 0 && build < kept && kept < server, string.Join('\n', fake.Calls));
        StringAssert.Contains(messages, "The build volume keeps the fingerprint of this build, for the next start.");
    }

    [TestMethod]
    public async Task AFailedBuildKeepsNoFingerprint()
    {
        var (result, fake, _) = await RunFingerprinted(1, build: 4);
        Assert.AreEqual(new(4, false), result);
        Assert.IsFalse(fake.Calls.Any(call => call.Contains(" printf ")));
        Assert.IsFalse(fake.Calls.Any(call => call.EndsWith(" sh server", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task OnlyAKeptBuildHasAFingerprint()
    {
        var (_, fake, messages) = await RunFingerprinted(0, volume: null);
        Assert.IsFalse(fake.Calls.Any(call => call.Contains(".rac-fingerprint")));
        Assert.IsTrue(fake.Calls.Any(call => call.EndsWith(" build", StringComparison.Ordinal)));
        StringAssert.Contains(messages, "Checked the tools in ");
    }

    [TestMethod]
    public async Task EachPhaseOfTheRunIsTimed()
    {
        using var workspace = new TestWorkspace();
        var messages = (await Run(new FakeEngine(), Php(workspace))).Messages;
        StringAssert.Matches(messages, new(@"^Image docker\.io/library/php:8\.5-cli ready in \d+[.,]\d s\.\r?$", RegexOptions.Multiline));
        StringAssert.Matches(messages, new(@"^Container rac-php-[0-9a-f]{32} started in \d+[.,]\d s\.\r?$", RegexOptions.Multiline));
        StringAssert.Matches(messages, new(@"^Checked the tools in \d+[.,]\d s\.\r?$", RegexOptions.Multiline));
        StringAssert.Matches(messages, new(@"^> phpunit\r?\n  \d+[.,]\d s\r?$", RegexOptions.Multiline));
    }

    [TestMethod]
    public async Task OnlyATargetWithABuildFolderKeepsItsBuild()
    {
        using var workspace = new TestWorkspace();
        var php = Php(workspace);
        var runner = new ToolchainRunner(await ContainerEngine.ConnectAsync(new FakeEngine(), Podman, default), TextWriter.Null);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => runner.RunAsync(php, php.Default.Value, OneCheck, [], default, buildVolume: "rac-build-php"));
    }

    [TestMethod]
    public void EachWorkspaceTargetAndVersionKeepsItsOwnBuild()
    {
        using var first = new TestWorkspace();
        using var second = new TestWorkspace();
        Toolchain Rac(TestWorkspace workspace)
        {
            workspace.Write("rac.toolchain.json", """{ "target": "rac", "versions": { "net11.0": { "image": "example.org/sdk:11" } } }""");
            return Toolchain.Resolve(workspace.Root, null, null, new());
        }
        var rac = Rac(first);
        var volume = ToolchainRunner.BuildVolume(rac, "net11.0");
        StringAssert.Matches(volume, new(@"^rac-build-rac-net11\.0-[0-9a-f]{12}$"));
        Assert.AreNotEqual(volume, ToolchainRunner.BuildVolume(Rac(second), "net11.0"));
        Assert.AreNotEqual(volume, ToolchainRunner.BuildVolume(rac, "net10.0"));
        Assert.AreNotEqual(volume, ToolchainRunner.BuildVolume(rac with { Target = "csharp" }, "net11.0"));
        Assert.AreEqual(volume, ToolchainRunner.BuildVolume(rac with { Workspace = rac.Workspace + Path.DirectorySeparatorChar }, "net11.0"));
        if (OperatingSystem.IsWindows())
            Assert.AreEqual(volume, ToolchainRunner.BuildVolume(rac with { Workspace = char.ToLowerInvariant(rac.Workspace[0]) + rac.Workspace[1..] }, "net11.0"));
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
    public async Task AFailedStepIsNamedAfterItsOutput()
    {
        using var workspace = new TestWorkspace();
        var fake = new FakeEngine { OnStep = arguments => arguments[^1] switch { "Analyze" => 1, "check" => 3, _ => 0 } };
        Step[] steps = [new(true, "build.ps1", "-Task", "Analyze"), new(true, "build.ps1", "-Task", "Test"), new(true, "check") { Label = "Check the files" }];
        var messages = (await Run(fake, Php(workspace), steps)).Messages;
        StringAssert.Matches(messages, new(@"^> build\.ps1 -Task Analyze\r?\n  \d+[.,]\d s\r?\nFailed with exit code 1: build\.ps1 -Task Analyze\r?\n> build\.ps1 -Task Test\r?$", RegexOptions.Multiline));
        StringAssert.Contains(messages, "Failed with exit code 3: Check the files", "A step with a label is named by it, as above its output.");
        Assert.AreEqual(2, Regex.Count(messages, "^Failed with exit code", RegexOptions.Multiline), "A step that succeeds is not reported.");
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
