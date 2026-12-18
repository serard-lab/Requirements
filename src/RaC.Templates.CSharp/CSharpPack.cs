using RaC.Scaffold;
using RaC.Templates.CSharp.CSharp14.MSTest;
using RaC.Templates.CSharp.CSharp15.MSTest;

[assembly: RacTemplatePack(typeof(RaC.Templates.CSharp.CSharpPack))]

namespace RaC.Templates.CSharp;

/// <summary>What one C# version fixes in the files it generates.</summary>
/// <param name="LangVersion">The C# version that every project pins.</param>
/// <param name="Framework">The target framework, which also names the version in rac.toolchain.json.</param>
/// <param name="Sdk">The lowest .NET SDK, in global.json. Later patches and feature bands of its major version roll forward.</param>
/// <param name="MSTest">The version of MSTest.TestAdapter and MSTest.TestFramework.</param>
/// <param name="TestSdk">The version of Microsoft.NET.Test.Sdk.</param>
public sealed record CSharpVersion(string Name, string Generator, string Output, string LangVersion, string Framework, string Sdk,
    Image Image, string MSTest, string TestSdk) : PackVersion(Name, Generator, Output);

/// <summary>
/// A .NET solution with a requirements project, which holds the catalogue of criterion IDs, and a tests project with one
/// test class per criterion.
/// </summary>
public sealed class CSharpPack : TemplatePack
{
    public static CSharpVersion CSharp14 { get; } = new("csharp14", "1.2.0", "sha256:6824755d32ce8bf5a8ee2b97be5a2e0d25f23346675da9641d93a35cfdd88edf",
        LangVersion: "14", Framework: "net10.0", Sdk: "10.0.100",
        new("mcr.microsoft.com/dotnet/sdk:10.0", "sha256:8e275ae10c1e25bad09a33afd15ae38a96fb8c7b7183b3a158a35d58e4dd46da"),
        MSTest: "4.5.3", TestSdk: "18.13.0");

    public static CSharpVersion CSharp15 { get; } = new("csharp15", "1.2.0", "sha256:e96bba03a04541978c551eb3c734e8bf0b14973ff8f584fcaf5c79b83d11ba08",
        LangVersion: "15", Framework: "net11.0", Sdk: "11.0.100",
        new("mcr.microsoft.com/dotnet/sdk:11.0", "sha256:2a660309f71c98a08ed4f643fa97af262918c1ceb692121c05b08ad9b5e36e01"),
        MSTest: "4.5.3", TestSdk: "18.13.0");

    private readonly IReadOnlyList<Profile> profiles;

    public CSharpPack() : this([]) { }

    /// <summary>
    /// Adds profiles to the built-in ones, such as one for a C# version that RaC does not know yet. A profile with the
    /// version and name of a built-in one replaces it.
    /// </summary>
    public CSharpPack(IEnumerable<CSharpProfile> more)
    {
        var all = new List<Profile> { new CSharp14MSTestProfile(), new CSharp15MSTestProfile() };
        foreach (var profile in more)
        {
            all.RemoveAll(known => known.Version.Name == profile.Version.Name && known.Name == profile.Name);
            all.Add(profile);
        }
        profiles = all;
    }

    public override string Name => "csharp";
    public override string Folder => "CSharp";
    public override IReadOnlyList<Profile> Profiles => profiles;
    public override string DefaultVersion => CSharp15.Name;
}
