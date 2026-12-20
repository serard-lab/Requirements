using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Model;

namespace RaC.Scaffold.Tests;

/// <summary>
/// What a module of the PowerShell pack does when pwsh imports it: its loader compiles the C# types once per change, and
/// PowerShell uses them as the design of the pack expects (PLAN-PowerShell-Examples.md §2). The tests run pwsh, which the
/// .NET SDK images hold, with a cache of their own.
/// </summary>
[TestClass]
public sealed class PowerShellModuleTests
{
    private static readonly TypeRef Text = new BasicRef(BasicType.Text);

    // An abstract class with a callback and a task: C#, which a PowerShell class can extend.
    private static readonly ScaffoldModel Model = new("PROBE", [new("AC-PROBE-001", "Load the module.") { Kind = CriterionKind.Contract, Feature = "FEAT-PROBE" }])
    {
        Product = new("Probe",
        [
            new("Store", TypeShape.Class)
            {
                IsAbstract = true,
                IsOpen = true,
                Methods =
                [
                    new("Key", [], Text) { Inheritance = Inheritance.Abstract },
                    new("Run", [new("each", new CallbackRef([Text], Text))], Text),
                    new("Later", [], new AsyncRef(Text))
                ]
            }
        ]) { Version = "0.1.0" }
    };

    // What a developer would write in place of the scaffold's Store.cs.
    private const string Store = """
        namespace Probe.PowerShell;

        public abstract class Store
        {
            public abstract string Key();
            public string Run(Func<string, string> each) => each(Key());
            public async Task<string> Later()
            {
                await Task.Delay(10).ConfigureAwait(false);
                return Key();
            }
        }

        """;

    // Imports the module and says which DLL of the cache it loaded. With -Change, it then changes the C# and imports again.
    private const string Load = """
        param([switch]$Change)
        $ErrorActionPreference = 'Stop'
        Import-Module Probe
        $prefix = [IO.Path]::Combine($env:RAC_POWERSHELL_CACHE, 'Probe.PowerShell') + [IO.Path]::DirectorySeparatorChar
        $loaded = @([AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { -not $_.IsDynamic -and $_.Location.StartsWith($prefix) })
        "LOADED $($loaded.Count) $($loaded[0].Location)"
        if ($Change) {
            Add-Content -LiteralPath (Join-Path $PSScriptRoot 'modules/Probe/Types/Store.cs') -Value '// Changed.'
            try { Import-Module Probe -Force; 'LOADED AGAIN' } catch { "REFUSED $($_.Exception.Message)" }
        }
        """;

    // Probe 7: PowerShell resolves the base of a class when it parses the file, so the C# must be loaded by then. A file
    // that imports the module with using module and declares the class does not parse; a module whose manifest requires
    // the product does, since PowerShell imports the required modules before it parses the root module.
    private const string StoresManifest = """
        @{
            ModuleVersion   = '0.1.0'
            RootModule      = 'Stores.psm1'
            RequiredModules = @('Probe')
        }
        """;

    private const string Stores = """
        class KeyStore : Probe.PowerShell.Store {
            [string] Key() {
                return 'k'
            }
        }
        """;

    // Probe 6: C# calls the PowerShell method from the thread that continues after an await, through its runspace.
    private const string Derive = """
        using module ./Stores/Stores.psd1

        $store = [KeyStore]::new()
        "RUN $($store.Run([Func[string, string]] { param($key) "<$key>" }))"
        "LATER $($store.Later().GetAwaiter().GetResult())"
        """;

    [TestMethod]
    public void TheLoaderCompilesEachChangeOnceAndAsksForANewSession()
    {
        using var directory = new TestDirectory();
        var workspace = Workspace(directory);

        var first = Run(workspace, "load.ps1", "-Change");
        var loaded = Loaded(first);
        StringAssert.Contains(first, "REFUSED The C# of Probe changed after this session loaded it. Start a new session to load it again.");

        var second = Loaded(Run(workspace, "load.ps1"));
        Assert.AreNotEqual(loaded, second, "A new session loads the DLL of the changed C#.");
        Assert.HasCount(2, Dlls(workspace), "The change was compiled once, by the session that refused it.");
        Assert.AreEqual(second, Loaded(Run(workspace, "load.ps1")), "An unchanged module loads the DLL of the cache.");
    }

    [TestMethod]
    public void TwoProcessesThatCompileAtOnceLoadOneDll()
    {
        using var directory = new TestDirectory();
        var workspace = Workspace(directory);
        var runs = Task.WhenAll(Task.Run(() => Run(workspace, "load.ps1")), Task.Run(() => Run(workspace, "load.ps1"))).GetAwaiter().GetResult();
        Assert.AreEqual(Loaded(runs[0]), Loaded(runs[1]));
        // Each process compiles to Probe.PowerShell.<guid>.dll, which it renames or deletes.
        Assert.AreEqual("Probe.PowerShell.dll", Path.GetFileName(Dlls(workspace).Single()));
    }

    [TestMethod]
    public void AClassOfPowerShellExtendsTheCSharpAndRunsAfterAnAwait()
    {
        using var directory = new TestDirectory();
        var output = Run(Workspace(directory), "derive.ps1");
        StringAssert.Contains(output, "RUN <k>");
        StringAssert.Contains(output, "LATER k");
    }

    private static string Workspace(TestDirectory directory)
    {
        foreach (var file in Fixtures.BuiltIn.Plan("powershell", Model, "powershell76").Files) directory.Write(Path.Combine("workspace", file.Path), file.Content);
        directory.Write("workspace/modules/Probe/Types/Store.cs", Store).Write("workspace/load.ps1", Load).Write("workspace/derive.ps1", Derive)
            .Write("workspace/Stores/Stores.psd1", StoresManifest).Write("workspace/Stores/Stores.psm1", Stores);
        return Path.Combine(directory.Root, "workspace");
    }

    private static string Loaded(string output) =>
        output.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.StartsWith("LOADED 1 ", StringComparison.Ordinal))?["LOADED 1 ".Length..]
            ?? throw new AssertFailedException($"The module did not load one DLL of the cache:\n{output}");

    private static string[] Dlls(string workspace) => Directory.GetFiles(Path.Combine(workspace, "cache"), "*.dll", SearchOption.AllDirectories);

    /// <summary>Runs a script of the workspace with pwsh, which finds the workspace's modules and uses its cache.</summary>
    private static string Run(string workspace, string script, params string[] arguments)
    {
        var start = new ProcessStartInfo("pwsh") { WorkingDirectory = workspace, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in (string[])["-NoProfile", "-NonInteractive", "-File", Path.Combine(workspace, script), .. arguments]) start.ArgumentList.Add(argument);
        start.Environment["PSModulePath"] = Path.Combine(workspace, "modules") + Path.PathSeparator + Environment.GetEnvironmentVariable("PSModulePath");
        start.Environment["RAC_POWERSHELL_CACHE"] = Path.Combine(workspace, "cache");
        using var process = Process.Start(start) ?? throw new AssertFailedException("pwsh did not start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(2))) process.Kill(entireProcessTree: true);
        var text = output.Result + error.Result;
        Assert.AreEqual(0, process.ExitCode, $"pwsh {script} failed:\n{text}");
        return text;
    }
}
