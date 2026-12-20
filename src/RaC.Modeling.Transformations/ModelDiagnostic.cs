using RaC.Interchange.Sysml;

namespace RaC.Modeling.Transformations;

/// <summary>
/// Something that a check or a transformation has to say about a system and its plans. An error blocks every write
/// for the plans that it names.
/// </summary>
/// <param name="Code">A stable name for the kind of problem, such as missing-owner.</param>
public sealed record ModelDiagnostic(string Code, DiagnosticSeverity Severity, string Message)
{
    /// <summary>Where the cause is written, as file(line,column), or null.</summary>
    public string? Location { get; init; }

    /// <summary>The rule that says so, with its version, such as flow-to-information-flow@1.0.0. Null for a problem of the input itself.</summary>
    public string? Rule { get; init; }

    /// <summary>The IDs of the plans and shared packages that it concerns, in order. Empty when it concerns the whole system.</summary>
    public IReadOnlyList<string> Plans { get; init; } = [];

    /// <summary>What to change so that it goes away, or null.</summary>
    public string? Resolution { get; init; }

    public static ModelDiagnostic From(SysmlDiagnostic diagnostic) => new(diagnostic.Code, diagnostic.Severity, diagnostic.Message) { Location = diagnostic.Span.ToString() };

    public override string ToString() =>
        $"{(Location == null ? "" : $"{Location}: ")}{Severity.ToString().ToLowerInvariant()}: {Code}: {Message}{(Resolution == null ? "" : $" {Resolution}")}";
}

/// <summary>The rules that turn a system into designs, and a design into a product model.</summary>
public static class Rules
{
    /// <summary>
    /// Raised whenever a rule gives another result for the same input. It is recorded with every result, so that a
    /// difference that comes from RaC is not taken for a change of the model.
    /// </summary>
    public const string Version = "1.1.0";

    /// <summary>A rule with the version of the rules, as a diagnostic and a correspondence name it.</summary>
    public static string Named(string rule) => $"{rule}@{Version}";
}
