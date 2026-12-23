using System.Text.RegularExpressions;

namespace RaC.Toolchain;

/// <summary>A command whose output proves that an image holds a tool.</summary>
/// <param name="VersionOfTarget">The tool's version must match the name of the toolchain version, such as net11.0 or 8.5.</param>
/// <param name="Expected">Text that the output must contain.</param>
public sealed record ToolProbe(string Name, string[] Command, bool VersionOfTarget = false, string? Expected = null)
{
    /// <summary>Returns what is wrong, or null.</summary>
    public string? Check(string version, int exitCode, string output)
    {
        if (exitCode != 0) return $"{Name} is missing";
        if (Expected != null && !output.Contains(Expected, StringComparison.Ordinal)) return $"{Name} does not provide {Expected}";
        if (!VersionOfTarget || version == Toolchain.CustomVersion) return null;
        var wanted = Regex.Replace(version, "^net", "");
        var actual = Regex.Match(output, @"\d+(\.\d+)+").Value;
        return actual == wanted || actual.StartsWith(wanted + ".", StringComparison.Ordinal) ? null : $"{Name} is {(actual.Length == 0 ? "unknown" : actual)}, expected {wanted}";
    }
}

/// <summary>A package cache kept in a named volume between runs.</summary>
public sealed record PackageCache(string Volume, string Variable)
{
    public string Path => "/var/cache/rac/" + Volume;
}

/// <param name="IsCheck">False when the command only prepares the run, such as a build.</param>
public sealed record Step(bool IsCheck, params string[] Command)
{
    /// <summary>The command reads this process's standard input and writes its standard output, as a language server does.</summary>
    public bool Interactive { get; init; }

    /// <summary>What the log shows in place of the command, such as for a script that writes a file.</summary>
    public string? Label { get; init; }
}

/// <summary>What the runner must know about a language.</summary>
/// <param name="Install">
/// What installs the workspace's dependencies, such as npm install. The container makes its own dependency folders, so
/// the runner runs these before the steps of rac test and of rac run.
/// </param>
/// <param name="Test">The steps of rac test, after <paramref name="Install"/>.</param>
/// <param name="Excluded">Host folders at the top of a workspace that the container must not see, because it makes its own.</param>
/// <param name="Variables">Variables set in the container, as NAME=value.</param>
/// <param name="Scratch">Folders of the workspace that the steps write to. The container gets an empty one of its own in place of each.</param>
/// <param name="Registry">The local registry that products of this language are published to. C# has none here: its build does that.</param>
/// <param name="Installed">
/// The folders that <paramref name="Install"/> fills, such as node_modules. rac install writes them to the workspace on
/// the host, where editors read them. The other commands do not see them, as they are also <paramref name="Excluded"/>.
/// </param>
/// <param name="BuildOutput">
/// The folder of the workspace that the build writes to in the container, also <paramref name="Excluded"/>. A run can keep
/// it in a named volume, so that the next run builds only what changed.
/// </param>
/// <param name="BuildInputs">
/// Files and folders of the workspace that a kept build reads besides its projects and the Directory.* files above them,
/// such as the NuGet registry that Directory.Build.props names. A <see cref="BuildFingerprint"/> covers them, so that a run
/// skips the build when none of them changed. The <paramref name="Scratch"/> folders in them are left out.
/// </param>
public sealed record Target(string Name, string[] Excluded, PackageCache[] Caches, ToolProbe[] Tools, Step[] Install,
    Func<string?, Step[]>? Test = null, string[]? Variables = null, string[]? Scratch = null, RegistrySpec? Registry = null,
    string[]? Installed = null, string? BuildOutput = null, string[]? BuildInputs = null)
{
    private const string Artifacts = "artifacts";
    private static readonly string[] DotNet = ["bin", "obj", Artifacts];
    // Sources are read-only, so .NET puts bin and obj of every project in one folder of the container.
    private static readonly string[] DotNetOutput = ["UseArtifactsOutput=true", $"ArtifactsPath={WorkspaceMounts.Folder}/{Artifacts}"];
    private static readonly string[] NodeFolders = ["node_modules", "dist", "coverage"];
    // Sources are read-only, so a package is built in folders of the container. The script gets the product's name as $1.
    private static Step Pack(string product, string script) => new(true, "sh", "-ec", script, "pack", product);
    private static string Pwsh(string script) => "$ErrorActionPreference = 'Stop'; " + script;
    private static readonly PackageCache NuGet = new("rac-cache-nuget", "NUGET_PACKAGES");
    private static readonly PackageCache Npm = new("rac-cache-npm", "NPM_CONFIG_CACHE");
    private static readonly Step NpmInstall = new(false, "npm", "install", "--no-audit", "--no-fund", "--loglevel=error");

    public static IReadOnlyList<Target> All { get; } =
    [
        new("rac", [.. DotNet, .. NodeFolders], [NuGet, Npm],
            [new("dotnet", ["dotnet", "--version"], VersionOfTarget: true),
             new("dotnet", ["dotnet", "--list-runtimes"], Expected: "Microsoft.NETCore.App 10.0."),
             new("node", ["node", "--version"])],
            [new(false, "dotnet", "restore", "RaC.slnx", "--nologo", "-v", "quiet")],
            framework =>
            [
                new(false, "dotnet", "build", "RaC.slnx", "-c", "Release", "--no-restore", "--nologo", "-v", "quiet"),
                .. (framework == null ? ["net10.0", "net11.0"] : new[] { framework }).SelectMany(name => new Step[]
                {
                    new(true, "dotnet", "test", "tests/RaC.Toolchain.Tests", "-c", "Release", "--no-build", "--nologo", "-f", name),
                    new(true, "dotnet", "test", "tests/RaC.Scaffold.Tests", "-c", "Release", "--no-build", "--nologo", "-f", name),
                    new(true, "dotnet", "run", "--project", "tests/RaC.Checks", "-c", "Release", "--no-build", "-f", name)
                })
            ],
            DotNetOutput,
            // The build publishes products there, such as Result.CSharp, for the products that use them.
            ["Registries/.nuget/feed"],
            BuildOutput: Artifacts,
            // Its nuget.config, and Publish.targets, which Directory.Build.targets imports through a property.
            BuildInputs: ["Registries/.nuget"]),
        // The workspace's Directory.Build.props says where dotnet test writes its TRX report.
        new("csharp", DotNet, [NuGet], [new("dotnet", ["dotnet", "--version"], VersionOfTarget: true)],
            [new(false, "dotnet", "restore", "--nologo", "-v", "quiet")],
            _ =>
            [
                new(true, "dotnet", "build", "--no-restore", "--nologo", "-v", "quiet"),
                new(true, "dotnet", "test", "--no-build", "--nologo")
            ],
            DotNetOutput,
            // The product is the folder of its project, such as Contracts.CSharp. NuGet reads the packages of the copy of
            // the registry in .rac/registry, which the workspace's nuget.config names.
            Registry: new(".nuget", product => [new(true, "dotnet", "pack", product, "-c", "Release", "-o", PackageRegistry.Packed, "--nologo", "-v", "quiet")])),
        new("typescript", NodeFolders, [Npm], [new("node", ["node", "--version"], VersionOfTarget: true), new("npm", ["npm", "--version"])],
            [NpmInstall],
            _ =>
            [
                new(true, "npx", "--no-install", "tsc"),
                new(true, "npx", "--no-install", "vitest", "run")
            ],
            // npm links each package of the workspace in node_modules. Its prepack script compiles it, because Node loads no
            // TypeScript from node_modules.
            Registry: new(".npm", product =>
            [
                NpmInstall,
                Pack(product, $"mkdir stage && cp -R \"node_modules/$1/.\" stage && npm pack ./stage --loglevel=error --pack-destination {PackageRegistry.Packed}")
            ]),
            Installed: ["node_modules"]),
        // The workspace's phpunit.xml says where PHPUnit writes its JUnit report. Containers run as root, which Composer
        // otherwise warns about.
        new("php", ["vendor"], [new("rac-cache-composer", "COMPOSER_CACHE_DIR")],
            [new("php", ["php", "--version"], VersionOfTarget: true), new("composer", ["composer", "--version"])],
            [new(false, "composer", "install", "--no-interaction", "--no-progress")],
            _ => [new(true, "vendor/bin/phpunit")],
            ["COMPOSER_ALLOW_SUPERUSER=1"],
            // Composer reads packages from folders. vendor/name is in packages/name.
            Registry: new(".composer", product => [Pack(product, $"cp -R \"packages/${{1##*/}}\" {PackageRegistry.Packed}/")]),
            Installed: ["vendor"]),
        // The workspace's pyproject.toml says where pytest writes its JUnit report. uv uses the image's Python, copies
        // packages from its cache volume, which is another file system, and the sources are read-only, so Python writes
        // no bytecode beside them.
        new("python", [".venv"], [new("rac-cache-uv", "UV_CACHE_DIR")],
            [new("python", ["python", "--version"], VersionOfTarget: true), new("uv", ["uv", "--version"])],
            [new(false, "uv", "sync")],
            _ => [new(true, "uv", "run", "--no-sync", "pytest")],
            ["UV_PYTHON_DOWNLOADS=never", "UV_LINK_MODE=copy", "PYTHONDONTWRITEBYTECODE=1"],
            // uv takes a wheel for the one in its cache when the file name is the same, even after it was published again.
            Registry: new(".pypi", product => [new(true, "uv", "build", "--package", product, "--wheel", "--out-dir", PackageRegistry.Packed)],
                Refresh: (["uv", "sync"], "--refresh-package")),
            Installed: [".venv"]),
        // The workspace's .config/nextest.toml says where cargo-nextest writes its JUnit report. The image holds
        // cargo-nextest; the cache volume holds the downloaded crates.
        new("rust", ["target"], [new("rac-cache-cargo", "CARGO_HOME")],
            [new("cargo", ["cargo", "--version"], VersionOfTarget: true), new("cargo-nextest", ["cargo", "nextest", "--version"])],
            [new(false, "cargo", "fetch")],
            _ => [new(true, "cargo", "nextest", "run", "--no-fail-fast")],
            Registry: new(".cargo", product => [Pack(product,
                $"cargo package --package \"$1\" --no-verify --allow-dirty --target-dir /tmp/pack && cp /tmp/pack/package/*.crate {PackageRegistry.Packed}/")])),
        // The workspace's build.ps1 says where Pester writes its JUnit report. The image holds both modules.
        new("powershell", [], [],
            [new("pwsh", ["pwsh", "--version"], VersionOfTarget: true),
             new("Pester", ["pwsh", "-NoProfile", "-Command", "(Get-Module -ListAvailable Pester).Name"], Expected: "Pester"),
             new("PSScriptAnalyzer", ["pwsh", "-NoProfile", "-Command", "(Get-Module -ListAvailable PSScriptAnalyzer).Name"], Expected: "PSScriptAnalyzer")],
            // PowerShell needs no install: build.ps1 finds the modules of other products in the copy of the registry.
            [],
            _ =>
            [
                new(true, "pwsh", "-NoProfile", "-NonInteractive", "-File", "build.ps1", "-Task", "Analyze"),
                new(true, "pwsh", "-NoProfile", "-NonInteractive", "-File", "build.ps1", "-Task", "Test")
            ],
            ["POWERSHELL_TELEMETRY_OPTOUT=1"],
            // PowerShell finds a module in <name>/<version>. The manifest check needs the modules that this one requires.
            Registry: new(".powershell", product => [new(true, "pwsh", "-NoProfile", "-NonInteractive", "-Command", Pwsh(
                $"$env:PSModulePath = '{WorkspaceMounts.Folder}/{PackageRegistry.Local}:' + $env:PSModulePath; " +
                $"$module = Test-ModuleManifest 'modules/{product}/{product}.psd1'; " +
                $"$null = New-Item -ItemType Directory '{PackageRegistry.Packed}/{product}'; " +
                $"Copy-Item -Recurse 'modules/{product}' \"{PackageRegistry.Packed}/{product}/$($module.Version)\""))]))
    ];

    public static Target Get(string name) => All.SingleOrDefault(t => t.Name == name)
        ?? throw new ArgumentException($"Unknown target '{name}'. Available: {string.Join(", ", All.Select(t => t.Name))}.");
}
