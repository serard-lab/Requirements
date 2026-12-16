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
public sealed record Step(bool IsCheck, params string[] Command);

/// <summary>What the runner must know about a language.</summary>
/// <param name="Excluded">Host folders at the top of a workspace that the container must not see, because it makes its own.</param>
/// <param name="Variables">Variables set in the container, as NAME=value.</param>
public sealed record Target(string Name, string[] Excluded, PackageCache[] Caches, ToolProbe[] Tools,
    Func<string?, Step[]>? Test = null, string[]? Variables = null)
{
    private static readonly string[] DotNet = ["bin", "obj", "artifacts"];
    // Sources are read-only, so .NET puts bin and obj of every project in one folder of the container.
    private static readonly string[] DotNetOutput = ["UseArtifactsOutput=true", $"ArtifactsPath={WorkspaceMounts.Folder}/artifacts"];
    private static readonly string[] NodeFolders = ["node_modules", "dist", "coverage"];
    private static readonly PackageCache NuGet = new("rac-cache-nuget", "NUGET_PACKAGES");
    private static readonly PackageCache Npm = new("rac-cache-npm", "NPM_CONFIG_CACHE");

    public static IReadOnlyList<Target> All { get; } =
    [
        new("rac", [.. DotNet, .. NodeFolders], [NuGet, Npm],
            [new("dotnet", ["dotnet", "--version"], VersionOfTarget: true),
             new("dotnet", ["dotnet", "--list-runtimes"], Expected: "Microsoft.NETCore.App 10.0."),
             new("node", ["node", "--version"])],
            framework =>
            [
                new(false, "dotnet", "build", "RaC.slnx", "-c", "Release", "--nologo", "-v", "quiet"),
                .. (framework == null ? ["net10.0", "net11.0"] : new[] { framework }).SelectMany(name => new Step[]
                {
                    new(true, "dotnet", "test", "tests/RaC.Toolchain.Tests", "-c", "Release", "--no-build", "--nologo", "-f", name),
                    new(true, "dotnet", "test", "tests/RaC.Scaffold.Tests", "-c", "Release", "--no-build", "--nologo", "-f", name),
                    new(true, "dotnet", "run", "--project", "tests/RaC.Checks", "-c", "Release", "--no-build", "-f", name)
                })
            ],
            DotNetOutput),
        // The workspace's Directory.Build.props says where dotnet test writes its TRX report.
        new("csharp", DotNet, [NuGet], [new("dotnet", ["dotnet", "--version"], VersionOfTarget: true)],
            _ =>
            [
                new(false, "dotnet", "restore", "--nologo", "-v", "quiet"),
                new(true, "dotnet", "build", "--no-restore", "--nologo", "-v", "quiet"),
                new(true, "dotnet", "test", "--no-build", "--nologo")
            ],
            DotNetOutput),
        new("typescript", NodeFolders, [Npm], [new("node", ["node", "--version"], VersionOfTarget: true), new("npm", ["npm", "--version"])],
            _ =>
            [
                new(false, "npm", "install", "--no-audit", "--no-fund", "--loglevel=error"),
                new(true, "npx", "--no-install", "tsc"),
                new(true, "npx", "--no-install", "vitest", "run")
            ]),
        // The workspace's phpunit.xml says where PHPUnit writes its JUnit report. Containers run as root, which Composer
        // otherwise warns about.
        new("php", ["vendor"], [new("rac-cache-composer", "COMPOSER_CACHE_DIR")],
            [new("php", ["php", "--version"], VersionOfTarget: true), new("composer", ["composer", "--version"])],
            _ =>
            [
                new(false, "composer", "install", "--no-interaction", "--no-progress"),
                new(true, "vendor/bin/phpunit")
            ],
            ["COMPOSER_ALLOW_SUPERUSER=1"]),
        // The workspace's pyproject.toml says where pytest writes its JUnit report. uv uses the image's Python, copies
        // packages from its cache volume, which is another file system, and the sources are read-only, so Python writes
        // no bytecode beside them.
        new("python", [".venv"], [new("rac-cache-uv", "UV_CACHE_DIR")],
            [new("python", ["python", "--version"], VersionOfTarget: true), new("uv", ["uv", "--version"])],
            _ =>
            [
                new(false, "uv", "sync"),
                new(true, "uv", "run", "--no-sync", "pytest")
            ],
            ["UV_PYTHON_DOWNLOADS=never", "UV_LINK_MODE=copy", "PYTHONDONTWRITEBYTECODE=1"]),
        // The workspace's .config/nextest.toml says where cargo-nextest writes its JUnit report. The image holds
        // cargo-nextest; the cache volume holds the downloaded crates.
        new("rust", ["target"], [new("rac-cache-cargo", "CARGO_HOME")],
            [new("cargo", ["cargo", "--version"], VersionOfTarget: true), new("cargo-nextest", ["cargo", "nextest", "--version"])],
            _ =>
            [
                new(false, "cargo", "fetch"),
                new(true, "cargo", "nextest", "run", "--no-fail-fast")
            ])
    ];

    public static Target Get(string name) => All.SingleOrDefault(t => t.Name == name)
        ?? throw new ArgumentException($"Unknown target '{name}'. Available: {string.Join(", ", All.Select(t => t.Name))}.");
}
