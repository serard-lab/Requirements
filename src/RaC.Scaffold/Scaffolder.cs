using System.Reflection;
using System.Text.RegularExpressions;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;

namespace RaC.Scaffold;

/// <summary>Registers template packs.</summary>
public sealed class ScaffolderBuilder
{
    private readonly List<TemplatePack> packs = [];

    public ScaffolderBuilder AddPack(TemplatePack pack)
    {
        packs.Add(pack);
        return this;
    }

    public ScaffolderBuilder AddPack<T>() where T : TemplatePack, new() => AddPack(new T());

    /// <summary>Adds the packs that an assembly registers with [assembly: RacTemplatePack(typeof(...))].</summary>
    public ScaffolderBuilder AddPacks(Assembly assembly)
    {
        foreach (var registration in assembly.GetCustomAttributes<RacTemplatePackAttribute>())
            AddPack(registration.Pack.IsSubclassOf(typeof(TemplatePack)) && registration.Pack.GetConstructor(Type.EmptyTypes) != null
                ? (TemplatePack)Activator.CreateInstance(registration.Pack)!
                : throw new InvalidDataException($"{assembly.GetName().Name} registers {registration.Pack}, which is not a template pack with a public constructor without parameters."));
        return this;
    }

    /// <exception cref="InvalidDataException">A pack is invalid, or two have the same name.</exception>
    public Scaffolder Build() => new(packs);
}

/// <summary>Plans workspaces with the registered packs. Nothing here writes a file.</summary>
public sealed partial class Scaffolder
{
    private readonly SortedDictionary<string, TemplatePack> packs = new(StringComparer.Ordinal);

    internal Scaffolder(IEnumerable<TemplatePack> registered)
    {
        foreach (var pack in registered)
        {
            Check(pack);
            if (!packs.TryAdd(pack.Name, pack)) throw new InvalidDataException($"Two packs are named {pack.Name}: {packs[pack.Name].GetType()} and {pack.GetType()}.");
        }
    }

    public IReadOnlyList<TemplatePack> Packs => [.. packs.Values];

    public TemplatePack Pack(string name) => packs.TryGetValue(name, out var pack) ? pack
        : throw new ArgumentException($"Unknown pack '{name}'. Available: {string.Join(", ", packs.Keys)}.", nameof(name));

    /// <summary>The profile of a pack for a version and a variant. Null picks the pack's default.</summary>
    public Profile Profile(string pack, string? version = null, string? profile = null)
    {
        var chosen = Pack(pack);
        version ??= chosen.DefaultVersion;
        profile ??= chosen.DefaultProfile;
        if (chosen.Versions.All(known => known.Name != version))
            throw new ArgumentException($"Unknown version '{pack}/{version}'. Available: {string.Join(", ", chosen.Versions.Select(known => known.Name))}.", nameof(version));
        return chosen.Profiles.SingleOrDefault(known => known.Version.Name == version && known.Name == profile)
            ?? throw new ArgumentException($"Unknown profile '{pack}/{version}/{profile}'. Available: {string.Join(", ", chosen.Profiles.Where(known => known.Version.Name == version).Select(known => known.Name))}.", nameof(profile));
    }

    /// <exception cref="InvalidDataException">The model cannot be written with this profile. Nothing has been written.</exception>
    public FilePlan Plan(string pack, ScaffoldModel model, string? version = null, string? profile = null) => Profile(pack, version, profile).Plan(model);

    private static void Check(TemplatePack pack)
    {
        void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidDataException($"Pack {pack.GetType()}: {message}");
        }
        Require(Name().IsMatch(pack.Name), $"'{pack.Name}' is not a valid name.");
        Require(pack.Profiles.Count > 0, "it needs at least one profile.");
        foreach (var profile in pack.Profiles)
        {
            var version = profile.Version;
            Require(Name().IsMatch(version.Name), $"'{version.Name}' is not a valid version name.");
            Require(Name().IsMatch(profile.Name), $"'{profile.Name}' is not a valid profile name.");
            Require(SemanticVersion().IsMatch(version.Generator), $"the generator version of {version.Name}, '{version.Generator}', is not like 1.0.0.");
            Require(Digest().IsMatch(version.Output), $"the output of {version.Name} is not a sha256 digest.");
        }
        foreach (var same in pack.Profiles.GroupBy(profile => profile.Version.Name))
        {
            Require(same.Select(profile => profile.Name).Distinct().Count() == same.Count(), $"version {same.Key} has two profiles with the same name.");
            Require(same.Select(profile => profile.Version).Distinct().Count() == 1, $"the profiles of version {same.Key} give it different settings, generators or outputs.");
        }
        Require(pack.Versions.Any(version => version.Name == pack.DefaultVersion), $"the default version '{pack.DefaultVersion}' does not exist.");
        Require(pack.Profiles.Any(profile => profile.Version.Name == pack.DefaultVersion && profile.Name == pack.DefaultProfile),
            $"the default version '{pack.DefaultVersion}' has no profile '{pack.DefaultProfile}'.");
    }

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9.-]*\z")]
    private static partial Regex Name();

    [GeneratedRegex(@"\A[0-9]+\.[0-9]+\.[0-9]+\z")]
    private static partial Regex SemanticVersion();

    [GeneratedRegex(@"\Asha256:[0-9a-f]{64}\z")]
    private static partial Regex Digest();
}
