using RaC.Scaffold;
using RaC.Templates.TypeScript.Ts7.Vitest;

[assembly: RacTemplatePack(typeof(RaC.Templates.TypeScript.TypeScriptPack))]

namespace RaC.Templates.TypeScript;

/// <summary>What one TypeScript version fixes in the files it generates.</summary>
/// <param name="Node">The Node major version, which also names the version in rac.toolchain.json.</param>
/// <param name="Target">The tsconfig target.</param>
public sealed record TypeScriptVersion(string Name, string Generator, string Output, string Node, string Target, Image Image,
    string TypeScript, string Vitest) : PackVersion(Name, Generator, Output);

/// <summary>
/// npm workspaces with the product's package, a requirements package, which holds the catalogue of criterion IDs, and a
/// tests package with one test per criterion.
/// </summary>
public sealed class TypeScriptPack : TemplatePack
{
    public static TypeScriptVersion Ts7 { get; } = new("ts7", "1.3.0", "sha256:84432a9b3bb43af56b81babd7bf04630c3c7c85f30603309eed42ad2b4b2184a",
        Node: "26", Target: "esnext",
        new("docker.io/library/node:26-slim", "sha256:d1bc497dd8ceb2b022365a924f667bca16d1cfe64079911ede70f426a8346818"),
        TypeScript: "7.0.2", Vitest: "5.1.2");

    private readonly IReadOnlyList<Profile> profiles;

    public TypeScriptPack() : this([]) { }

    /// <summary>
    /// Adds profiles to the built-in ones, such as one for a TypeScript version that RaC does not know yet. A profile
    /// with the version and name of a built-in one replaces it.
    /// </summary>
    public TypeScriptPack(IEnumerable<TypeScriptProfile> more)
    {
        var all = new List<Profile> { new Ts7VitestProfile() };
        foreach (var profile in more)
        {
            all.RemoveAll(known => known.Version.Name == profile.Version.Name && known.Name == profile.Name);
            all.Add(profile);
        }
        profiles = all;
    }

    public override string Name => "typescript";
    public override string Folder => "TypeScript";
    public override IReadOnlyList<Profile> Profiles => profiles;
    public override string DefaultVersion => Ts7.Name;
}
