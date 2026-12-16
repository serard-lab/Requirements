using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using RaC.Scaffold.Files;

namespace RaC.Scaffold.Verification;

/// <summary>One golden case: a profile and a standard fixture.</summary>
public sealed record GoldenCase(string Version, string Profile, string Fixture)
{
    public override string ToString() => $"{Version}/{Profile}/{Fixture}";
}

/// <summary>
/// Checks each profile of a pack against the golden files its assembly embeds, in &lt;version&gt;/&lt;profile&gt;/Golden/&lt;fixture&gt;/.
/// Every generated file must equal its golden file byte for byte, every profile needs a case, and a version whose
/// output changed needs a new generator version.
/// </summary>
public static class PackVerifier
{
    /// <returns>What is wrong, or nothing.</returns>
    public static IReadOnlyList<string> Verify(TemplatePack pack)
    {
        var problems = new List<string>();
        var plans = new List<(GoldenCase Case, FilePlan Plan)>();
        var resources = new Dictionary<Assembly, Dictionary<string, string>>();

        foreach (var profile in pack.Profiles)
        {
            if (!resources.TryGetValue(profile.GoldenAssembly, out var golden))
                resources[profile.GoldenAssembly] = golden = Resources(profile.GoldenAssembly);
            var prefix = $"{profile.Version.Name}/{profile.Name}/Golden/";
            var fixtures = golden.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
                .GroupBy(key => key[prefix.Length..].Split('/', 2)[0], key => key[prefix.Length..].Split('/', 2)[1])
                .OrderBy(group => group.Key, StringComparer.Ordinal).ToArray();
            if (fixtures.Length == 0)
                problems.Add($"{pack.Name} {profile}: no golden case. Add {prefix}<fixture>/ to {profile.GoldenAssembly.GetName().Name}.");

            foreach (var fixture in fixtures)
            {
                var goldenCase = new GoldenCase(profile.Version.Name, profile.Name, fixture.Key);
                var name = $"{pack.Name} {goldenCase}";
                if (!StandardFixtures.All.TryGetValue(fixture.Key, out var model))
                {
                    problems.Add($"{name}: unknown fixture. Available: {string.Join(", ", StandardFixtures.All.Keys)}.");
                    continue;
                }
                FilePlan plan;
                try
                {
                    plan = profile.Plan(model);
                }
                catch (Exception error) when (error is InvalidDataException or ArgumentException)
                {
                    problems.Add($"{name}: {error.Message}");
                    continue;
                }
                plans.Add((goldenCase, plan));
                var expected = fixture.ToHashSet(StringComparer.Ordinal);
                foreach (var file in plan.Files)
                {
                    if (!expected.Remove(file.Path)) problems.Add($"{name}: {file.Path} is generated, but has no golden file.");
                    else if (Difference(Read(profile.GoldenAssembly, golden[$"{prefix}{fixture.Key}/{file.Path}"]), Encoding.UTF8.GetBytes(file.Content)) is { } difference)
                        problems.Add($"{name}: {file.Path} {difference}");
                }
                problems.AddRange(expected.Order(StringComparer.Ordinal).Select(path => $"{name}: {path} has a golden file, but is not generated."));
            }
        }

        foreach (var version in pack.Versions)
        {
            var mine = plans.Where(plan => plan.Case.Version == version.Name).ToArray();
            if (mine.Length == 0) continue;
            var output = Digest(mine);
            if (output != version.Output)
                problems.Add($"{pack.Name}: the output of version {version.Name} changed. Raise its generator version ({version.Generator}), then set its output to {output}.");
        }
        return problems;
    }

    /// <summary>The digest of the files that a version generates for its cases.</summary>
    public static string Digest(IEnumerable<(GoldenCase Case, FilePlan Plan)> plans)
    {
        var text = new StringBuilder();
        foreach (var (goldenCase, plan) in plans.OrderBy(plan => plan.Case.ToString(), StringComparer.Ordinal))
            foreach (var file in plan.Files)
                text.Append(goldenCase.Profile).Append('/').Append(goldenCase.Fixture).Append('/').Append(file.Path).Append('\0').Append(file.Content).Append('\0');
        return "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    // Resource names keep their folders, with the separator of the system that built the assembly.
    private static Dictionary<string, string> Resources(Assembly assembly) =>
        assembly.GetManifestResourceNames().ToDictionary(name => name.Replace('\\', '/'), name => name, StringComparer.Ordinal);

    private static byte[] Read(Assembly assembly, string resource)
    {
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    // Names the first line that differs, so that a whitespace or line-ending change is visible.
    private static string? Difference(byte[] expected, byte[] actual)
    {
        if (expected.AsSpan().SequenceEqual(actual)) return null;
        var at = 0;
        while (at < expected.Length && at < actual.Length && expected[at] == actual[at]) at++;
        var line = expected.AsSpan(0, at).Count((byte)'\n') + 1;
        static string Line(byte[] bytes, int at)
        {
            var start = Array.LastIndexOf(bytes, (byte)'\n', Math.Max(0, Math.Min(at, bytes.Length) - 1)) + 1;
            var end = Array.IndexOf(bytes, (byte)'\n', Math.Min(at, bytes.Length));
            return Encoding.UTF8.GetString(bytes, start, (end < 0 ? bytes.Length : end) - start).Replace("\r", "\\r");
        }
        return at >= expected.Length || at >= actual.Length
            ? $"differs at line {line}: {(actual.Length > expected.Length ? "the generated file is longer" : "the generated file is shorter")}."
            : $"differs at line {line}, byte {at}: expected '{Line(expected, at)}', generated '{Line(actual, at)}'.";
    }
}
