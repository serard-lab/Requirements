using RaC.Scaffold;
using RaC.Templates.PHP.Php84.PHPUnit;
using RaC.Templates.PHP.Php85.PHPUnit;

[assembly: RacTemplatePack(typeof(RaC.Templates.PHP.PhpPack))]

namespace RaC.Templates.PHP;

/// <summary>A PHP line that a workspace can run on, such as 8.5, with its image.</summary>
/// <param name="Version">The PHP version, which also names the version in rac.toolchain.json.</param>
public sealed record PhpRuntime(string Version, Image Image);

/// <summary>What one PHP version fixes in the files it generates.</summary>
/// <param name="Php">The lowest PHP version, which composer.json requires and the source is written for.</param>
/// <param name="Runtimes">Every PHP line that rac test runs the workspace on, the lowest first. rac test --all runs each.</param>
/// <param name="Composer">The image that the workspace's images copy Composer from.</param>
public sealed record PhpVersion(string Name, string Generator, string Output, string Php, IReadOnlyList<PhpRuntime> Runtimes,
    Image Composer, string PhpUnit) : PackVersion(Name, Generator, Output);

/// <summary>
/// A Composer workspace with a requirements package, which holds the catalogue of criterion IDs, and PHPUnit tests, one
/// per criterion.
/// </summary>
public sealed class PhpPack : TemplatePack
{
    private static readonly PhpRuntime Php84Runtime = new("8.4",
        new("docker.io/library/php:8.4-cli", "sha256:150f2510d8d74a01a9dffa2fcaf1ec59050b9b8d6cf5c29ffa32b668f4fa0f01"));
    private static readonly PhpRuntime Php85Runtime = new("8.5",
        new("docker.io/library/php:8.5-cli", "sha256:e33c9c494e41d56e18c4e9609b98dbdeac68682916cd7d2917582492a6e15618"));
    private static readonly Image ComposerImage =
        new("docker.io/library/composer:2", "sha256:25dd5de7533c436451493efa4f12e49773629edd1e695d3f5d57d01933ff4ce4");

    /// <summary>Source for PHP 8.4, tested on 8.4 and on 8.5.</summary>
    public static PhpVersion Php84 { get; } = new("php84", "1.1.0", "sha256:2fd9018be0fcff9be88be9e8b39d83327ec333fc027d2a4d625c38c0e19a08c4",
        Php: "8.4", [Php84Runtime, Php85Runtime], ComposerImage, PhpUnit: "13.5.3");

    public static PhpVersion Php85 { get; } = new("php85", "1.1.0", "sha256:bd7c1f97dbd491373b42c9683c19ca311becd1202f60ade28a874096ac4f55b9",
        Php: "8.5", [Php85Runtime], ComposerImage, PhpUnit: "13.5.3");

    private readonly IReadOnlyList<Profile> profiles;

    public PhpPack() : this([]) { }

    /// <summary>
    /// Adds profiles to the built-in ones, such as one for a PHP version that RaC does not know yet. A profile with the
    /// version and name of a built-in one replaces it.
    /// </summary>
    public PhpPack(IEnumerable<PhpProfile> more)
    {
        var all = new List<Profile> { new Php84PHPUnitProfile(), new Php85PHPUnitProfile() };
        foreach (var profile in more)
        {
            all.RemoveAll(known => known.Version.Name == profile.Version.Name && known.Name == profile.Name);
            all.Add(profile);
        }
        profiles = all;
    }

    public override string Name => "php";
    public override string Folder => "PHP";
    public override IReadOnlyList<Profile> Profiles => profiles;
    public override string DefaultVersion => Php85.Name;
}
