using RaC.Scaffold;
using RaC.Templates.Python.Python315.Pytest;

[assembly: RacTemplatePack(typeof(RaC.Templates.Python.PythonPack))]

namespace RaC.Templates.Python;

/// <summary>What one Python version fixes in the files it generates.</summary>
/// <param name="Python">The Python version: requires-python, .python-version, and the version in rac.toolchain.json.</param>
/// <param name="Uv">The image that the workspace's image copies uv from.</param>
/// <param name="UvBuild">The requirement on uv's build backend, which builds the workspace's packages.</param>
public sealed record PythonVersion(string Name, string Generator, string Output, string Python, Image Image, Image Uv,
    string UvBuild, string Pytest) : PackVersion(Name, Generator, Output);

/// <summary>
/// A uv workspace with the product's package, a requirements package, which holds the catalogue of criterion IDs, and
/// pytest tests, one per criterion.
/// </summary>
public sealed class PythonPack : TemplatePack
{
    public static PythonVersion Python315 { get; } = new("python315", "1.3.0", "sha256:65057803940eb4565e4c06fe56cbf02d6957cb45f27b924f5fea9bfa56d78e91",
        Python: "3.15",
        new("docker.io/library/python:3.15-slim", "sha256:b70a7fb3e60ceaf202ec9643be7d05cfddd334840ec58c54cda64242d743e41d"),
        Uv: new("ghcr.io/astral-sh/uv:0.13", "sha256:492bbd8e3e2c99944a4c1d7b27710e89394d969552b744997797029223094c09"),
        UvBuild: "uv_build>=0.13.16,<0.14", Pytest: "9.2.0");

    private readonly IReadOnlyList<Profile> profiles;

    public PythonPack() : this([]) { }

    /// <summary>
    /// Adds profiles to the built-in ones, such as one for a Python version that RaC does not know yet. A profile with
    /// the version and name of a built-in one replaces it.
    /// </summary>
    public PythonPack(IEnumerable<PythonProfile> more)
    {
        var all = new List<Profile> { new Python315PytestProfile() };
        foreach (var profile in more)
        {
            all.RemoveAll(known => known.Version.Name == profile.Version.Name && known.Name == profile.Name);
            all.Add(profile);
        }
        profiles = all;
    }

    public override string Name => "python";
    public override IReadOnlyList<Profile> Profiles => profiles;
    public override string DefaultVersion => Python315.Name;
}
