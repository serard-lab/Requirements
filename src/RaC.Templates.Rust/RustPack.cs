using RaC.Scaffold;
using RaC.Templates.Rust.Rust1100.Nextest;

[assembly: RacTemplatePack(typeof(RaC.Templates.Rust.RustPack))]

namespace RaC.Templates.Rust;

/// <summary>What one Rust version fixes in the files it generates.</summary>
/// <param name="Rust">The Rust version: the workspace's rust-version, and the version in rac.toolchain.json.</param>
/// <param name="Nextest">The version of cargo-nextest that the image builds.</param>
public sealed record RustVersion(string Name, string Generator, string Output, string Rust, string Edition, Image Image,
    string Nextest) : PackVersion(Name, Generator, Output);

/// <summary>
/// A Cargo workspace with the product's crate, a requirements crate, which holds the catalogue of criterion IDs, and an acceptance crate with
/// one test per criterion, in a single test binary.
/// </summary>
public sealed class RustPack : TemplatePack
{
    public static RustVersion Rust1100 { get; } = new("rust1100", "1.2.0", "sha256:136d8d26567a76053865c004665106dcdbc23dc389701048c018771fa46173d1",
        Rust: "1.100", Edition: "2024",
        new("docker.io/library/rust:1.100-slim", "sha256:391b75c3f92c9be38199a8c5b93a4e05394f1b33e288aac99f327706f918a578"),
        Nextest: "0.9.154");

    private readonly IReadOnlyList<Profile> profiles;

    public RustPack() : this([]) { }

    /// <summary>
    /// Adds profiles to the built-in ones, such as one for a Rust version that RaC does not know yet. A profile with the
    /// version and name of a built-in one replaces it.
    /// </summary>
    public RustPack(IEnumerable<RustProfile> more)
    {
        var all = new List<Profile> { new Rust1100NextestProfile() };
        foreach (var profile in more)
        {
            all.RemoveAll(known => known.Version.Name == profile.Version.Name && known.Name == profile.Name);
            all.Add(profile);
        }
        profiles = all;
    }

    public override string Name => "rust";
    public override IReadOnlyList<Profile> Profiles => profiles;
    public override string DefaultVersion => Rust1100.Name;
}
