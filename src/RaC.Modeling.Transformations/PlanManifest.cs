using System.Text.RegularExpressions;
using RaC.Interchange.Sysml;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace RaC.Modeling.Transformations;

/// <summary>A persistent ID that the manifest names, with the place where it is written.</summary>
/// <param name="Location">As file(line,column).</param>
public sealed record ManifestEntry(string Id, string Location);

/// <summary>A library that the system imports, pinned by the digest of its bytes.</summary>
/// <param name="Path">Relative to the folder of the manifest, with / between folders.</param>
/// <param name="Sha256">64 hexadecimal digits, in lower case.</param>
public sealed record LibraryPin(string Path, string Sha256, string Location);

/// <summary>A UML package that several plans import: it owns each of its items once.</summary>
/// <param name="Name">The name of the package and of its file, such as Contracts.</param>
/// <param name="Items">The definitions that it owns.</param>
public sealed record SharedPackage(string Id, string Name, IReadOnlyList<ManifestEntry> Items, string Location);

/// <summary>The software design of one unit that is built and released on its own.</summary>
/// <param name="Id">Never changes: the trace links and the IDs of the derived elements start with it.</param>
/// <param name="Name">The name of the model and of its file, such as Orders. It can change.</param>
/// <param name="Usages">The part usages of the system that this software is.</param>
/// <param name="Imports">The shared packages that it uses.</param>
/// <param name="Targets">The languages that it is written in, such as csharp. None is a design without a build.</param>
public sealed record SoftwarePlan(string Id, string Name, IReadOnlyList<ManifestEntry> Usages, IReadOnlyList<ManifestEntry> Imports, IReadOnlyList<string> Targets, string Location)
{
    /// <summary>
    /// How the operations of a component get a class: <see cref="PlanManifest.RealizedByComponent"/>, or null when no
    /// choice was made, and the plan has a design but nothing that a language can write.
    /// </summary>
    public string? Realization { get; init; }
}

/// <summary>
/// models/plans.yaml: which usages of the system are which software, what is outside, and who owns what they share.
/// The allocations themselves stay in SysML: the manifest only groups their targets.
/// </summary>
/// <param name="Path">The manifest, as diagnostics name it.</param>
/// <param name="System">The first file of the system, relative to the folder of the manifest. Every .sysml file of its folder belongs to the system.</param>
/// <param name="External">The part usages that are not software of this workspace: another team's system, a device, a person.</param>
/// <param name="Deferred">The part usages that are left for later, on purpose.</param>
public sealed partial record PlanManifest(string Path, string System, IReadOnlyList<LibraryPin> Libraries, IReadOnlyList<ManifestEntry> External,
    IReadOnlyList<ManifestEntry> Deferred, IReadOnlyList<SharedPackage> Packages, IReadOnlyList<SoftwarePlan> Plans)
{
    public const int Schema = 1;

    /// <summary>The realization where a component is its own class: it implements what its ports provide, and is given what they require.</summary>
    public const string RealizedByComponent = "component";

    /// <summary>The languages that a plan can name, as the template packs name them.</summary>
    public static IReadOnlyList<string> KnownTargets { get; } = ["csharp", "php", "powershell", "python", "rust", "typescript"];

    [GeneratedRegex(@"\A[a-z][a-z0-9-]*\z")]
    private static partial Regex UnitId();

    [GeneratedRegex(@"\A[A-Z][A-Za-z0-9]*\z")]
    private static partial Regex UnitName();

    [GeneratedRegex(@"\A[0-9a-f]{64}\z")]
    private static partial Regex Digest();

    /// <summary>Reads the manifest. Everything that is wrong in it is a diagnostic at its place, and then there is no manifest.</summary>
    /// <param name="path">The manifest, as diagnostics name it, such as models/plans.yaml.</param>
    public static (PlanManifest? Manifest, IReadOnlyList<ModelDiagnostic> Diagnostics) Parse(string path, string yaml)
    {
        var problems = new List<ModelDiagnostic>();
        string At(YamlNode node) => $"{path}({node.Start.Line},{node.Start.Column})";
        void Error(YamlNode node, string message, string? resolution = null) =>
            problems.Add(new("manifest", DiagnosticSeverity.Error, message) { Location = At(node), Resolution = resolution });

        YamlMappingNode? root;
        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(yaml));
            root = stream.Documents.Count == 1 ? stream.Documents[0].RootNode as YamlMappingNode : null;
        }
        catch (YamlException error)
        {
            return (null, [new("manifest", DiagnosticSeverity.Error, $"The manifest is not YAML: {error.Message}") { Location = $"{path}({error.Start.Line},{error.Start.Column})" }]);
        }
        if (root == null) return (null, [new("manifest", DiagnosticSeverity.Error, "The manifest must be one YAML mapping, with schema, system, packages and plans.") { Location = $"{path}(1,1)" }]);

        // ---- Reading values, where a wrong one is reported once and then absent ----

        Dictionary<string, YamlNode> Keys(YamlMappingNode mapping, params string[] known)
        {
            var keys = new Dictionary<string, YamlNode>(StringComparer.Ordinal);
            foreach (var (key, value) in mapping.Children)
            {
                var name = (key as YamlScalarNode)?.Value ?? "";
                if (!known.Contains(name)) Error(key, $"'{name}' is not a key that RaC knows here.", $"Known: {string.Join(", ", known)}.");
                else if (!keys.TryAdd(name, value)) Error(key, $"'{name}' is given twice.");
            }
            return keys;
        }
        string? Text(Dictionary<string, YamlNode> keys, YamlNode owner, string key, bool required = true)
        {
            if (!keys.TryGetValue(key, out var node))
            {
                if (required) Error(owner, $"'{key}' is missing.");
                return null;
            }
            if (node is YamlScalarNode { Value: { Length: > 0 } value }) return value;
            Error(node, $"'{key}' must be a text.");
            return null;
        }
        IReadOnlyList<YamlNode> Items(Dictionary<string, YamlNode> keys, string key)
        {
            if (!keys.TryGetValue(key, out var node)) return [];
            if (node is YamlSequenceNode sequence) return [.. sequence.Children];
            Error(node, $"'{key}' must be a list.");
            return [];
        }
        IReadOnlyList<ManifestEntry> Ids(Dictionary<string, YamlNode> keys, string key)
        {
            var entries = new List<ManifestEntry>();
            foreach (var item in Items(keys, key))
            {
                if (item is not YamlScalarNode { Value: { } id } || !SysmlReader.IsId(id)) Error(item, $"An entry of '{key}' must be a persistent ID, such as part-orders.");
                else if (entries.Any(entry => entry.Id == id)) Error(item, $"'{id}' is listed twice in '{key}'.");
                else entries.Add(new(id, At(item)));
            }
            return entries;
        }

        // ---- The manifest ----

        var top = Keys(root, "schema", "system", "libraries", "external", "deferred", "packages", "plans");
        if (Text(top, root, "schema") is { } schema && schema != "1") Error(top["schema"], $"This RaC reads schema {Schema} of the manifest, not {schema}.");
        var system = Text(top, root, "system");
        if (system != null && (system.Contains('\\') || system.StartsWith('/') || system.Split('/').Contains("..") || !system.EndsWith(".sysml", StringComparison.Ordinal)))
        {
            Error(top["system"], "'system' must be a .sysml file under the folder of the manifest, with / between folders, such as system/Saga.sysml.");
            system = null;
        }

        var libraries = new List<LibraryPin>();
        foreach (var item in Items(top, "libraries"))
        {
            if (item is not YamlMappingNode mapping)
            {
                Error(item, "A library is a mapping with path and sha256.");
                continue;
            }
            var keys = Keys(mapping, "path", "sha256");
            var (file, digest) = (Text(keys, mapping, "path"), Text(keys, mapping, "sha256"));
            if (file != null && (file.Contains('\\') || file.StartsWith('/') || file.Split('/').Contains("..")))
                Error(keys["path"], "The path of a library is relative to the folder of the manifest, with / between folders, such as lib/Rac.sysml.");
            else if (digest != null && !Digest().IsMatch(digest)) Error(keys["sha256"], "'sha256' must be the 64 hexadecimal digits of a SHA-256 digest, in lower case.");
            else if (file != null && digest != null) libraries.Add(new(file, digest, At(mapping)));
        }

        var packages = new List<SharedPackage>();
        foreach (var item in Items(top, "packages"))
        {
            if (item is not YamlMappingNode mapping)
            {
                Error(item, "A package is a mapping with id, name and items.");
                continue;
            }
            var keys = Keys(mapping, "id", "name", "items");
            var (id, name, items) = (Unit(keys, mapping, "id", UnitId(), "lower case words with - between them, such as contracts"),
                Unit(keys, mapping, "name", UnitName(), "a name in Pascal case, such as Contracts"), Ids(keys, "items"));
            if (id != null && name != null) packages.Add(new(id, name, items, At(mapping)));
        }

        var plans = new List<SoftwarePlan>();
        foreach (var item in Items(top, "plans"))
        {
            if (item is not YamlMappingNode mapping)
            {
                Error(item, "A plan is a mapping with id, name, usage, imports and targets.");
                continue;
            }
            var keys = Keys(mapping, "id", "name", "usage", "usages", "imports", "targets", "realization");
            var (id, name) = (Unit(keys, mapping, "id", UnitId(), "lower case words with - between them, such as orders"), Unit(keys, mapping, "name", UnitName(), "a name in Pascal case, such as Orders"));
            var usages = new List<ManifestEntry>(Ids(keys, "usages"));
            if (keys.TryGetValue("usage", out var one))
            {
                if (usages.Count > 0) Error(one, "Give either 'usage' or 'usages', not both.");
                else if (one is YamlScalarNode { Value: { } usage } && SysmlReader.IsId(usage)) usages.Add(new(usage, At(one)));
                else Error(one, "'usage' must be the persistent ID of a part usage, such as part-orders.");
            }
            else if (usages.Count == 0) Error(mapping, "A plan needs 'usage', or 'usages': the part usages of the system that this software is.");
            var imports = Ids(keys, "imports");
            var targets = new List<string>();
            foreach (var target in Items(keys, "targets"))
            {
                if (target is not YamlScalarNode { Value: { } language } || !KnownTargets.Contains(language))
                    Error(target, $"'{(target as YamlScalarNode)?.Value}' is not a language that RaC writes.", $"Known: {string.Join(", ", KnownTargets)}.");
                else if (targets.Contains(language)) Error(target, $"'{language}' is listed twice in 'targets'.");
                else targets.Add(language);
            }
            var realization = Text(keys, mapping, "realization", required: false);
            if (realization is not (null or RealizedByComponent))
            {
                Error(keys["realization"], $"'{realization}' is not a realization that RaC knows.", $"Known: {RealizedByComponent}.");
                realization = null;
            }
            if (id != null && name != null && usages.Count > 0) plans.Add(new(id, name, usages, imports, targets, At(mapping)) { Realization = realization });
        }
        string? Unit(Dictionary<string, YamlNode> keys, YamlNode owner, string key, Regex pattern, string expected)
        {
            if (Text(keys, owner, key) is not { } value) return null;
            if (pattern.IsMatch(value)) return value;
            Error(keys[key], $"'{value}' cannot be the {key} of a plan or a package: use {expected}.");
            return null;
        }

        // A plan and a package share the names of the files that RaC derives, and the first part of the derived IDs.
        foreach (var same in plans.Select(plan => (plan.Id, plan.Name, plan.Location)).Concat(packages.Select(package => (package.Id, package.Name, package.Location))).GroupBy(unit => unit.Id).Where(same => same.Count() > 1))
            problems.Add(new("manifest", DiagnosticSeverity.Error, $"The ID '{same.Key}' names {same.Count()} plans or packages.") { Location = same.Last().Location });
        foreach (var same in plans.Select(plan => (plan.Name, plan.Location)).Concat(packages.Select(package => (package.Name, package.Location))).GroupBy(unit => unit.Name, StringComparer.OrdinalIgnoreCase).Where(same => same.Count() > 1))
            problems.Add(new("manifest", DiagnosticSeverity.Error, $"The name '{same.Key}' names {same.Count()} plans or packages, which would be one file.") { Location = same.Last().Location });

        var (external, deferred) = (Ids(top, "external"), Ids(top, "deferred"));
        if (problems.Count > 0 || system == null) return (null, problems);
        return (new(path, system, libraries, external, deferred, packages, plans), problems);
    }
}
