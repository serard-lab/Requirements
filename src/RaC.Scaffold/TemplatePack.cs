using System.Text.RegularExpressions;
using RaC.Scaffold.Languages;
using RaC.Scaffold.Rendering;

namespace RaC.Scaffold;

/// <summary>
/// One version of a pack's output, such as TypeScript 7. A pack derives its own record with what the version fixes:
/// images, package versions, language settings.
/// </summary>
/// <param name="Name">Such as ts7 or net11.</param>
/// <param name="Generator">Raised whenever the generated files of this version change, and recorded in each workspace it makes.</param>
/// <param name="Output">Digest of the files that this version generates for its golden cases. <see cref="Verification.PackVerifier"/> recomputes it.</param>
public record PackVersion(string Name, string Generator, string Output);

/// <summary>A container image, pinned by digest, that rac test runs a generated workspace in.</summary>
/// <param name="Name">The image with its registry and tag, such as docker.io/library/node:26-slim.</param>
public sealed partial record Image(string Name, string Digest)
{
    /// <summary>name@digest, as a Containerfile's FROM or COPY --from takes it.</summary>
    /// <exception cref="ArgumentException">The name has no tag, or the digest is not a SHA-256 digest.</exception>
    public Code Reference => ImageName().IsMatch(Name) && DigestPattern().IsMatch(Digest) ? Code.Escaped($"{Name}@{Digest}")
        : throw new ArgumentException($"'{Name}@{Digest}' is not an image with a tag, pinned by a sha256 digest.");

    // The pattern that rac.toolchain.json accepts for 'image'.
    [GeneratedRegex(@"\A[a-z0-9][A-Za-z0-9._:/-]*:[A-Za-z0-9_][A-Za-z0-9_.-]*\z")]
    private static partial Regex ImageName();

    [GeneratedRegex(@"\Asha256:[0-9a-f]{64}\z")]
    private static partial Regex DigestPattern();
}

/// <summary>A line of a language that a workspace runs on, such as PHP 8.5, with its image.</summary>
/// <param name="Version">The line, such as 8.5 or net11.0. It names the version in rac.toolchain.json, and the Containerfile of its image.</param>
public sealed record Runtime(string Version, Image Image);

/// <summary>
/// The conventions of one target, such as typescript: its profiles, one for each version and variant. A pack only
/// plans files: the engine checks, previews and writes them.
/// </summary>
public abstract class TemplatePack
{
    /// <summary>The target, in lower case, such as typescript.</summary>
    public abstract string Name { get; }

    /// <summary>The target as the end of a workspace's folder, such as TypeScript in Builder.TypeScript.</summary>
    public virtual string Folder => Naming.Pascal(Name);

    /// <summary>Every version and variant, such as ts7/vitest and ts8/vitest.</summary>
    public abstract IReadOnlyList<Profile> Profiles { get; }

    /// <summary>The versions of the profiles, in their order.</summary>
    public IReadOnlyList<PackVersion> Versions => [.. Profiles.Select(profile => profile.Version).DistinctBy(version => version.Name)];

    public virtual string DefaultVersion => Versions[^1].Name;

    public virtual string DefaultProfile => Profiles[0].Name;
}

/// <summary>A pack whose built-in profiles a team completes with its own, such as one for a version that RaC does not know yet.</summary>
public abstract class TemplatePack<TProfile> : TemplatePack where TProfile : Profile
{
    private readonly IReadOnlyList<Profile> profiles;

    /// <param name="builtIn">The pack's own profiles, in order.</param>
    /// <param name="more">Profiles added to them. A profile with the version and name of a built-in one replaces it.</param>
    protected TemplatePack(IEnumerable<TProfile> builtIn, IEnumerable<TProfile> more)
    {
        var all = new List<Profile>(builtIn);
        foreach (var profile in more)
        {
            all.RemoveAll(known => known.Version.Name == profile.Version.Name && known.Name == profile.Name);
            all.Add(profile);
        }
        profiles = all;
    }

    public sealed override IReadOnlyList<Profile> Profiles => profiles;
}

/// <summary>Registers the packs of an assembly, so that <see cref="ScaffolderBuilder.AddPacks"/> finds them without scanning every type.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class RacTemplatePackAttribute(Type pack) : Attribute
{
    public Type Pack => pack;
}
