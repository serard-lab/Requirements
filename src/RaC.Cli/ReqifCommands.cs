using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using RaC.Frontend;
using RaC.Frontend.Exchange;

/// <summary>
/// rac reqif: the requirements of a C# specification as ReqIF, for a requirements tool, and what that tool changed back
/// into the sources as reviewed proposals. The sources are read as they are, with the references of the last build. The
/// exit codes are those of rac design: 0 clean, 1 pending, 2 invalid inputs, 3 conflicts.
/// </summary>
internal static class ReqifCommands
{
    public const string Help = """
        rac reqif export --spec <prefix> --out <file> [--as-of <time>] [--json]
                                                      write the requirements of a specification, such as SAGA, with what
                                                      verifies and what satisfies them, as a ReqIF file (.reqif, or .reqifz)
                                                      for a requirements tool, and record them as agreed in .rac-reqif.json
                                                      beside its project. --as-of fixes the time that the file gives
        rac reqif inspect --spec <prefix> --in <file> [--diff] [--json]
                                                      read a ReqIF file that a requirements tool changed, and tell what it
                                                      asks of the sources: a new title, statement, classification, lifecycle
                                                      or reason of a requirement, the text of a criterion, or a relation that
                                                      the diagram edits too, is a proposal; anything else is a finding that
                                                      names the decision. --diff adds each edit and each file. Nothing is
                                                      written
        rac reqif apply --spec <prefix> --in <file> --proposal <token> [--json]
                                                      write what rac reqif inspect proposed: only the characters of each
                                                      value. A failure gives every file its bytes back
          options: --workspace <dir>  --framework <tfm>  --configuration <c>
          exit codes: 0 clean, 1 pending changes, 2 invalid inputs, 3 conflicts
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true, NewLine = "\n", DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static bool Handles(string command) => command == "reqif";

    public static async Task<int> RunAsync(string[] args)
    {
        var options = new Options(args[1..]);
        var command = options.Word() ?? throw new ArgumentException("Give a command: rac reqif export, inspect or apply.");
        if (command is not ("export" or "inspect" or "apply")) throw new ArgumentException($"'{command}' is not a command of rac reqif. See rac --help.");
        var root = Path.GetFullPath(options.Value("--workspace") ?? Environment.CurrentDirectory);
        var framework = options.Value("--framework") ?? $"net{Environment.Version.Major}.0";
        var configuration = options.Value("--configuration") ?? "Release";
        var spec = options.Value("--spec") ?? throw new ArgumentException($"Give the specification with --spec, such as --spec SAGA.");
        var json = options.Flag("--json");
        return command switch
        {
            "export" => await ExportAsync(options, root, configuration, framework, spec, json),
            "inspect" => await InspectAsync(options, root, configuration, framework, spec, json),
            _ => await ApplyAsync(options, root, configuration, framework, spec, json)
        };
    }

    private static async Task<int> ExportAsync(Options options, string root, string configuration, string framework, string spec, bool json)
    {
        var output = options.Value("--out") ?? throw new ArgumentException("Give the file to write with --out, such as --out saga.reqif.");
        var asOf = options.Value("--as-of");
        options.End();
        var time = asOf == null ? DateTime.UtcNow : DateTime.TryParse(asOf, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed) ? parsed
            : throw new ArgumentException($"'{asOf}' is not a time: give one such as 2026-01-31T12:00:00Z.");
        var (workspace, model) = await StaticTrace.OpenAsync(root, configuration, framework, verify: false);
        using (workspace)
        {
            var result = await SpecificationExchange.ExportAsync(workspace, model, spec, output, new DateTime(time.Ticks - time.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc));
            return Report(result, json);
        }
    }

    private static async Task<int> InspectAsync(Options options, string root, string configuration, string framework, string spec, bool json)
    {
        var input = options.Value("--in") ?? throw new ArgumentException("Give the ReqIF file with --in, such as the one that rac reqif export --out wrote.");
        var diff = options.Flag("--diff");
        options.End();
        var (workspace, model) = await StaticTrace.OpenAsync(root, configuration, framework, verify: false);
        using (workspace)
        {
            var inspection = await SpecificationExchange.PreviewAsync(workspace, model, spec, input);
            if (json)
                Print(new
                {
                    status = inspection.Status, token = inspection.Token, inspection.Message, diagnostics = inspection.Diagnostics,
                    findings = inspection.Findings.Select(finding => new { kind = finding.KindName, finding.Subject, finding.Message, finding.Rule, finding.Resolution, finding.Location }),
                    edits = inspection.Edits, files = inspection.Files
                });
            else
            {
                foreach (var diagnostic in inspection.Diagnostics.Where(diagnostic => diagnostic.Severity != "information")) Console.Error.WriteLine(diagnostic);
                foreach (var finding in inspection.Findings)
                {
                    Console.WriteLine(finding);
                    if (diff && finding.Rule != null) Console.WriteLine($"    rule: {finding.Rule}");
                }
                if (diff)
                {
                    foreach (var edit in inspection.Edits) Console.WriteLine($"  edit {edit}");
                    foreach (var file in inspection.Files) Console.WriteLine($"  {file.Action} {file.Path}");
                }
                if (inspection.Message != null) Console.Error.WriteLine(inspection.Message);
                if (inspection.Status == ExchangeStatus.Clean) Console.WriteLine($"{input} and the requirements of {spec} agree.");
                else if (inspection.Token != null && inspection.Status == ExchangeStatus.Pending)
                {
                    Console.WriteLine($"proposal: {inspection.Token}");
                    Console.WriteLine($"Nothing was written. Review, then: rac reqif apply --spec {spec} --in \"{input}\" --proposal {inspection.Token}");
                }
                else if (inspection.Status == ExchangeStatus.Pending) Console.WriteLine($"{inspection.Findings.Count} findings, and nothing that RaC can write: each one names what resolves it.");
            }
            return (int)inspection.Status;
        }
    }

    private static async Task<int> ApplyAsync(Options options, string root, string configuration, string framework, string spec, bool json)
    {
        var input = options.Value("--in") ?? throw new ArgumentException("Give the ReqIF file that rac reqif inspect read, with --in.");
        var proposal = options.Value("--proposal") ?? throw new ArgumentException("Give the token of rac reqif inspect with --proposal.");
        options.End();
        if (SpecificationExchange.SpecOf(proposal) != spec) throw new ArgumentException($"'{proposal}' is not a token of rac reqif inspect --spec {spec}.");
        // This apply writes sources: it undoes an apply that did not end before it reads them.
        foreach (var restored in SpecificationExchange.Recover(root)) Console.Error.WriteLine($"An apply that did not end was undone: {restored} has its bytes back.");
        var (workspace, model) = await StaticTrace.OpenAsync(root, configuration, framework, verify: false);
        using (workspace) return Report(await SpecificationExchange.ApplyAsync(workspace, model, spec, input, proposal), json);
    }

    private static int Report(ExchangeResult result, bool json)
    {
        if (json) Print(new { status = result.Status, result.Message, written = result.Written });
        else
        {
            foreach (var file in result.Written) Console.WriteLine($"  {file.Action} {file.Path}");
            (result.Status == ExchangeStatus.Clean ? Console.Out : Console.Error).WriteLine(result.Message);
        }
        return (int)result.Status;
    }

    private static void Print(object value) => Console.WriteLine(JsonSerializer.Serialize(value, Json));
}
