using RaC.Scaffold;
using RaC.Templates.PowerShell.PowerShell76.Pester;
using RaC.Templates.PowerShell.PowerShell77.Pester;

[assembly: RacTemplatePack(typeof(RaC.Templates.PowerShell.PowerShellPack))]

namespace RaC.Templates.PowerShell;

/// <summary>What one PowerShell version fixes in the files it generates.</summary>
/// <param name="PowerShell">The lowest PowerShell version, which build.ps1 requires and the source is written for.</param>
/// <param name="Runtimes">Every PowerShell line that rac test runs the workspace on, the lowest first. rac test --all runs each.</param>
/// <param name="Pester">The version of Pester that the images install and build.ps1 imports, exactly.</param>
/// <param name="ScriptAnalyzer">The version of PSScriptAnalyzer that the images install and build.ps1 imports, exactly.</param>
public sealed record PowerShellVersion(string Name, string Generator, string Output, string PowerShell, IReadOnlyList<Runtime> Runtimes,
    string Pester, string ScriptAnalyzer) : PackVersion(Name, Generator, Output);

/// <summary>
/// A workspace with a catalogue of criterion IDs in a data file, and Pester tests, one per criterion, which PSScriptAnalyzer
/// checks with its formatting rules.
/// </summary>
public sealed class PowerShellPack : TemplatePack<PowerShellProfile>
{
    // The .NET SDK images hold PowerShell: 7.6 in 10.0 and 7.7 in 11.0. The C# pack pins the same digests.
    private static readonly Runtime PowerShell76Runtime = new("7.6",
        new("mcr.microsoft.com/dotnet/sdk:10.0", "sha256:8e275ae10c1e25bad09a33afd15ae38a96fb8c7b7183b3a158a35d58e4dd46da"));
    private static readonly Runtime PowerShell77Runtime = new("7.7",
        new("mcr.microsoft.com/dotnet/sdk:11.0", "sha256:2a660309f71c98a08ed4f643fa97af262918c1ceb692121c05b08ad9b5e36e01"));

    /// <summary>Source for PowerShell 7.6, the LTS line, tested on 7.6 and on 7.7.</summary>
    public static PowerShellVersion PowerShell76 { get; } = new("powershell76", "1.1.0", "sha256:9cdea97a8bc2aafecd15b37f496b7de1b066441c6053d532ab3a0684abc1b4a6",
        PowerShell: "7.6", [PowerShell76Runtime, PowerShell77Runtime], Pester: "6.3.0", ScriptAnalyzer: "1.25.0");

    public static PowerShellVersion PowerShell77 { get; } = new("powershell77", "1.1.0", "sha256:9e53ba3355d0fe91aee3f1ef0bf3f62e6f34aec533b8d9a97824f49f4b246b8b",
        PowerShell: "7.7", [PowerShell77Runtime], Pester: "6.3.0", ScriptAnalyzer: "1.25.0");

    public PowerShellPack() : this([]) { }

    /// <summary>
    /// Adds profiles to the built-in ones, such as one for a PowerShell version that RaC does not know yet. A profile with
    /// the version and name of a built-in one replaces it.
    /// </summary>
    public PowerShellPack(IEnumerable<PowerShellProfile> more) : base([new PowerShell76PesterProfile(), new PowerShell77PesterProfile()], more) { }

    public override string Name => "powershell";
    public override string Folder => "PowerShell";
    public override string DefaultVersion => PowerShell77.Name;
}
