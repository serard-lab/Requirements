using System.Text.RegularExpressions;

namespace RaC.Ids;

internal enum RacIdKind { Specification, Requirement, Criterion, Other }

/// <summary>
/// Turns a marker's name into its stable ID. RaC.Sdk reads the name by reflection and RaC.Frontend reads it from the
/// sources: both compile this file, so the two can never give different IDs.
/// </summary>
internal static class RacIdRule
{
    public static string Format(string name, RacIdKind kind)
    {
        if (kind == RacIdKind.Specification && name.EndsWith("Specification", StringComparison.Ordinal))
            return name[..^"Specification".Length].ToUpperInvariant();

        var pattern = kind switch { RacIdKind.Requirement => @"REQ_[0-9]+", RacIdKind.Criterion => @"AC_[A-Z0-9]+_[0-9]+", _ => null };
        if (pattern is null)
            return name.Replace('_', '-');

        var match = Regex.Match(name, $@"^({pattern})_[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)*$");
        if (!match.Success)
            throw new ArgumentException($"Expected a numbered ID and descriptive suffix on {name}.", nameof(name));
        return match.Groups[1].Value.Replace('_', '-');
    }
}
