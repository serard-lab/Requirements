using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Templates.CSharp;
using RaC.Templates.PHP;
using RaC.Templates.PowerShell;
using RaC.Templates.Python;
using RaC.Templates.Rust;
using RaC.Templates.TypeScript;
using RaC.Toolchain;

/// <summary>
/// rac design: from a system written in SysML to one UML design per software unit, and from an accepted design to a
/// product in a language. Every command but apply only reads files. The exit code tells a clean result (0) from pending
/// changes (1), invalid inputs (2) and conflicts (3).
/// </summary>
internal static class DesignCommands
{
    public const string Help = """
        rac design check <manifest> [--json]          read the system that models/plans.yaml names, split it into plans and
                                                      derive their UML designs in memory. Says everything that blocks them
        rac design derive <manifest> [--diff] [--json] [--out <dir>]
                                                      show what the designs would change since the accepted baseline, and
                                                      the token of that proposal. --diff lists each field and each file.
                                                      --out also writes the UML files, the trace and the views to a folder
                                                      of your choice, for another tool, with .rac-uml.json, what they hold
        rac design generate <manifest> --plan <name> --target csharp [--diff] [--json] [--out <dir>]
                                                      show the files that an accepted design gives in a language: the product
                                                      of the plan, a failing test per verification case, and each shared
                                                      package that it imports as a product of its own. Nothing is written
        rac design inspect <manifest> --from csharp --plan <name> [--diff] [--json] [--out <dir>] [--decide <subject>=rename]...
                                                      read the C# that someone changed since it was generated, without
                                                      building it, and tell what it asks of the design: a proposal for the
                                                      owner of each fact, or a finding that names the decision. --diff adds
                                                      who else each change concerns and every file. --decide takes an
                                                      ambiguous finding as a rename, which keeps the ID. Nothing is written
        rac design inspect <manifest> --from uml --plan <name> --in <dir> [--diff] [--json]
                                                      the same for the UML files of a folder, such as those that rac design
                                                      derive --out wrote and another tool changed
        rac design patch <manifest> --plan <name> [--target csharp|typescript|python] [--diff] [--json] [--out <dir>]
                                                      make the code of a plan, and of the packages that it imports, follow
                                                      a change of the system that it did not, which rac design inspect
                                                      shows as out of sync: a rename with every use in every workspace of
                                                      the language, a new type at its declaration. C# with Roslyn, TypeScript
                                                      with its language service. --diff shows each changed line.
                                                      Nothing is written
        rac design export <manifest> --reqif <file> [--as-of <time>] [--json]
                                                      write the requirements of the system, what verifies and what satisfies
                                                      them, as a ReqIF file (.reqif, or .reqifz) for a requirements tool.
                                                      Only an accepted baseline is exported. --as-of fixes the time that the
                                                      file gives, so that the same requirements give the same bytes
        rac design inspect <manifest> --from reqif --in <file> [--diff] [--json]
                                                      read a ReqIF file that a requirements tool changed, and tell what it asks
                                                      of the system: a new name, text or classification of a requirement is a
                                                      proposal; anything else is a finding that names the decision
        rac design apply <manifest> [--proposal <token>] [--json] [--out <dir>] [--in <dir|file>] [--decide <subject>=rename]...
                                                      with the token of rac design derive, or none: write the derived files
                                                      under .rac/models, and accept them as the baseline. With the token of
                                                      rac design generate: write those workspaces. Your files are never changed.
                                                      With the token of rac design inspect: change the system text or the
                                                      refinement file of the plan where the proposals say, derive again and
                                                      accept the result, with the --decide of the inspection. With the token
                                                      of rac design patch: change the code, read it again, and move the
                                                      records of what it agrees with. A failure gives every file its bytes back
        rac design facts <manifest> [--uml]           the resolved facts of the system, or of the designs, one per line
        rac design serve <manifest> [--code <dir>] [--target rac [--discard-build] [--workspace <dir>]]
                                                      serve the designs to an editor over stdio, as rac design derive derives
                                                      them, unsaved SysML included: the views, the trace of each requirement
                                                      to the code and the tests of the workspaces under --code (the root of
                                                      the system workspace by default), and back, and renames, types and
                                                      multiplicities as reviewed proposals. It writes no file. With --target
                                                      rac, in the rac container, as rac lsp: the container builds rac from
                                                      the sources of --workspace, the folder of rac.toolchain.json above the
                                                      manifest by default, which it mounts at /work
          exit codes: 0 clean, 1 pending changes, 2 invalid inputs, 3 conflicts
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true, NewLine = "\n", DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static bool Handles(string command) => command == "design";

    public static int Run(string[] args)
    {
        var options = new Options(args[1..]);
        var command = options.Word() ?? throw new ArgumentException("Give a command: rac design check, derive, generate, inspect, patch, export, apply, facts or serve.");
        if (command is not ("check" or "derive" or "generate" or "inspect" or "patch" or "export" or "apply" or "facts" or "serve")) throw new ArgumentException($"'{command}' is not a command of rac design. See rac --help.");
        var manifest = options.Word() ?? throw new ArgumentException($"Give the manifest: rac design {command} models/plans.yaml.");
        var json = options.Flag("--json");
        return command switch
        {
            "check" => Check(options, manifest, json),
            "derive" => Derive(options, manifest, json),
            "generate" => Generate(options, manifest, json),
            "inspect" => Inspect(options, manifest, json),
            "patch" => Patch(options, manifest, json),
            "export" => Export(options, manifest, json),
            "apply" => Apply(options, manifest, json),
            "serve" => Serve(options, manifest, json),
            _ => Facts(options, manifest)
        };
    }

    // Standard output carries the protocol: everything else goes to standard error.
    private static int Serve(Options options, string manifest, bool json)
    {
        var code = options.Value("--code");
        var target = options.Value("--target");
        var keep = !options.Flag("--discard-build");
        var workspace = options.Value("--workspace");
        var framework = options.Value("--framework") ?? $"net{Environment.Version.Major}.0";
        var overrides = new Overrides(options.Value("--engine"), options.Value("--machine"));
        options.End();
        if (json) throw new ArgumentException("rac design serve speaks JSON-RPC: --json has no use there.");
        if (!File.Exists(manifest)) throw new FileNotFoundException($"There is no manifest at {manifest}. A system workspace has one, such as models/plans.yaml.", manifest);
        if (target != null)
        {
            if (target != "rac") throw new ArgumentException($"rac design serve runs on the host, or in the rac container with --target rac, not in '{target}'.");
            workspace = Path.GetFullPath(workspace ?? Toolchained(Path.GetDirectoryName(Path.GetFullPath(manifest))!)
                ?? throw new ArgumentException($"No folder above {manifest} has a rac.toolchain.json: give the workspace that the container builds rac from with --workspace."));
            string Mounted(string path, string what)
            {
                var relative = Path.GetRelativePath(workspace, Path.GetFullPath(path)).Replace('\\', '/');
                return relative.StartsWith("../", StringComparison.Ordinal) || relative == ".." || Path.IsPathRooted(relative)
                    ? throw new ArgumentException($"{what} {path} is outside {workspace}, which is all that the container sees.")
                    : relative == "." ? WorkspaceMounts.Folder : $"{WorkspaceMounts.Folder}/{relative}";
            }
            return EditorCommands.ContainerAsync(workspace, "Release", framework, overrides, keep, [], whole: false,
                ["design", "serve", Mounted(manifest, "The manifest"), .. code == null ? [] : new[] { "--code", Mounted(code, "--code") }]).GetAwaiter().GetResult();
        }
        if (workspace != null || !keep) throw new ArgumentException("--workspace and --discard-build go with --target rac: on the host, the server reads the files where they are.");
        var server = new RaC.Modeling.Design.Server.DesignServer(Console.OpenStandardInput(), Console.OpenStandardOutput(), Console.Error, manifest)
        {
            Code = code == null ? null : Path.GetFullPath(code)
        };
        server.RunAsync().GetAwaiter().GetResult();
        return 0;
    }

    // The nearest folder from this one up that has a rac.toolchain.json, or null.
    private static string? Toolchained(string? folder)
    {
        for (; folder != null; folder = Path.GetDirectoryName(folder))
            if (File.Exists(Path.Combine(folder, "rac.toolchain.json"))) return folder;
        return null;
    }

    private static int Check(Options options, string manifest, bool json)
    {
        options.End();
        var workspace = DesignWorkspace.Load(manifest);
        var status = workspace.IsInvalid ? DesignStatus.Invalid : DesignStatus.Clean;
        if (json) Print(new { status, diagnostics = workspace.Diagnostics, units = Units(workspace) });
        else
        {
            Report(workspace.Diagnostics);
            Console.WriteLine(workspace.IsInvalid ? "The designs are blocked." : Summary(workspace));
        }
        return (int)status;
    }

    private static int Derive(Options options, string manifest, bool json)
    {
        var diff = options.Flag("--diff");
        var output = options.Value("--out");
        options.End();
        var workspace = DesignWorkspace.Load(manifest);
        var derivation = workspace.Derive();
        var exported = output != null && derivation.Status != DesignStatus.Invalid ? workspace.Export(output) : null;
        if (json)
            Print(new
            {
                status = derivation.Status, token = derivation.Token, initial = derivation.IsInitial, rulesBefore = derivation.RulesBefore, diagnostics = derivation.Diagnostics,
                changes = derivation.Changes.Select(change => new
                {
                    kind = change.Change.Kind, change.Change.Element, change.Change.Metaclass, change.Change.Name, change.Change.Field, change.Change.Before, change.Change.After, change.Unit, change.Consumers
                }),
                files = derivation.FileChanges, exported
            });
        else
        {
            Report(derivation.Diagnostics);
            if (derivation.Status == DesignStatus.Invalid) Console.WriteLine("The designs are blocked: nothing is proposed.");
            else
            {
                Console.WriteLine(Summary(workspace));
                if (derivation.RulesBefore != null) Console.WriteLine($"The baseline was accepted with other versions of RaC's rules, reader and writer ({derivation.RulesBefore}): a difference may come from RaC.");
                if (derivation.IsInitial) Console.WriteLine($"There is no baseline yet: {derivation.Changes.Count} elements are proposed as the first binding.");
                else Console.WriteLine(derivation.Changes.Count == 0 ? "No change since the accepted baseline." : $"{derivation.Changes.Count} changes since the accepted baseline:");
                // The first binding is every element: only --diff lists them all.
                foreach (var change in derivation.Changes.Where(_ => diff || !derivation.IsInitial))
                    Console.WriteLine($"  {change.Change}  [{change.Unit}{(change.Consumers.Count == 0 ? "" : $"; used by {string.Join(", ", change.Consumers)}")}]");
                if (diff)
                    foreach (var file in derivation.FileChanges.Where(file => file.Action != "unchanged")) Console.WriteLine($"  {file.Action} {file.Path}");
                if (exported != null) Console.WriteLine($"{exported.Count} files were written to {output}, for another tool. The workspace was not changed.");
                Console.WriteLine($"proposal: {derivation.Token}");
                Console.WriteLine(derivation.Status == DesignStatus.Pending ? $"Nothing was accepted. Review, then: rac design apply {manifest} --proposal {derivation.Token}"
                    : derivation.FileChanges.Any(file => file.Action != "unchanged") ? $"The derived files are not up to date: rac design apply {manifest} makes them again." : "The derived files are up to date.");
            }
        }
        return (int)derivation.Status;
    }

    private static int Apply(Options options, string manifest, bool json)
    {
        var proposal = options.Value("--proposal");
        var output = options.Value("--out");
        var input = options.Value("--in");
        var decisions = options.Values("--decide");
        options.End();
        if (decisions.Count > 0 && (proposal == null || !DesignInspector.IsProposal(proposal))) throw new ArgumentException("--decide is for the token of rac design inspect, with the decisions that the inspection was given.");
        if (input != null && (proposal == null || DesignInspector.Selection(proposal)?.From is not (DesignInspector.Uml or DesignInspector.Reqif)))
            throw new ArgumentException($"--in is for the token of rac design inspect --from {DesignInspector.Uml} or --from {DesignInspector.Reqif}.");
        ApplyResult result;
        DesignWorkspace workspace;
        if (proposal != null && DesignInspector.IsProposal(proposal))
        {
            var (_, from) = DesignInspector.Selection(proposal) ?? throw new ArgumentException($"'{proposal}' is not a token of rac design inspect.");
            // This apply writes inputs: it reads them itself, after it has undone an apply that did not end.
            result = DesignInspector.Apply(manifest, proposal, Decided(Source(from, output, input), decisions));
            workspace = DesignWorkspace.Load(manifest);
        }
        else if (proposal != null && DesignPatcher.IsPatch(proposal))
        {
            var (_, language) = DesignPatcher.Selection(proposal) ?? throw new ArgumentException($"'{proposal}' is not a token of rac design patch.");
            result = language == "csharp" ? DesignPatcher.Apply(manifest, proposal, (CSharpCode)Source("csharp", output, null), CSharpTransformer.Written)
                : DesignPatcher.Apply(manifest, proposal, (ProductCode)Source(language, output, null), CodePatchers.For(language) ?? throw new ArgumentException($"rac design patch does not patch {language}: {CodePatchers.Missing(language)}."));
            workspace = DesignWorkspace.Load(manifest);
        }
        else if (proposal != null && DesignGenerator.IsProposal(proposal))
        {
            workspace = DesignWorkspace.Load(manifest);
            var (plan, target) = DesignGenerator.Selection(proposal) ?? throw new ArgumentException($"'{proposal}' is not a token of rac design generate.");
            result = DesignGenerator.Apply(proposal, Preview(workspace, plan, target, output));
        }
        else if (output != null) throw new ArgumentException("--out is for the token of rac design generate, inspect or patch. The derived files go to .rac/models.");
        else result = (workspace = DesignWorkspace.Load(manifest)).Apply(proposal);
        if (json) Print(new { status = result.Status, result.Message, written = result.Written, diagnostics = workspace.Diagnostics });
        else
        {
            Report(workspace.Diagnostics);
            foreach (var file in result.Written) Console.WriteLine($"  {file.Action} {file.Path}");
            (result.Status == DesignStatus.Clean ? Console.Out : Console.Error).WriteLine(result.Message);
        }
        return (int)result.Status;
    }

    private static int Generate(Options options, string manifest, bool json)
    {
        var diff = options.Flag("--diff");
        var plan = options.Value("--plan") ?? throw new ArgumentException("Give the plan with --plan, such as --plan Orders.");
        var target = options.Value("--target") ?? throw new ArgumentException("Give the language with --target, such as --target csharp.");
        var output = options.Value("--out");
        options.End();
        var workspace = DesignWorkspace.Load(manifest);
        var generation = Preview(workspace, plan, target, output);
        if (json)
            Print(new
            {
                status = generation.Status, token = generation.Token, generation.Message, diagnostics = generation.Diagnostics,
                workspaces = generation.Workspaces.Select(generated => new { generated.Unit, generated.Product, generated.Directory, files = generated.Changes })
            });
        else
        {
            Report(generation.Diagnostics);
            // A refusal is already one of the diagnostics.
            if (generation.Message != null && generation.Diagnostics.All(diagnostic => diagnostic.Message != generation.Message)) Console.Error.WriteLine(generation.Message);
            foreach (var generated in generation.Workspaces)
            {
                Console.WriteLine($"{generated.Product} ({generated.Unit}): {generated.Directory}");
                Console.WriteLine("  " + string.Join(", ", generated.Changes.CountBy(change => change.Action).OrderBy(pair => pair.Key).Select(pair => $"{pair.Key.ToString().ToLowerInvariant()} {pair.Value}")));
                foreach (var change in generated.Changes.Where(change => change.Action != FileAction.Preserve && (diff || change.Reason != null)))
                    Console.WriteLine($"  {change.Action.ToString().ToLowerInvariant()} {change.Path}{(change.Reason == null ? "" : ": " + change.Reason)}");
            }
            if (generation.Token != null)
            {
                Console.WriteLine($"proposal: {generation.Token}");
                Console.WriteLine(generation.Status switch
                {
                    DesignStatus.Clean => "The workspaces are up to date.",
                    DesignStatus.Conflict => "Nothing can be written: resolve the conflicts first.",
                    _ => $"Nothing was written. Review, then: rac design apply {manifest} --proposal {generation.Token}{(output == null ? "" : $" --out \"{output}\"")}"
                });
            }
        }
        return (int)generation.Status;
    }

    private static int Inspect(Options options, string manifest, bool json)
    {
        var diff = options.Flag("--diff");
        var given = options.Value("--plan");
        var from = options.Value("--from") ?? throw new ArgumentException($"Give the side to read with --from: csharp, {DesignInspector.Uml} or {DesignInspector.Reqif}.");
        var output = options.Value("--out");
        var input = options.Value("--in");
        var decisions = options.Values("--decide");
        options.End();
        // A requirements tool holds the requirements of the whole system, which no plan owns.
        if (from == DesignInspector.Reqif && given != null) throw new ArgumentException($"--plan is for csharp and {DesignInspector.Uml}: a ReqIF file holds the requirements of the whole system.");
        var plan = from == DesignInspector.Reqif ? DesignInspector.System : given ?? throw new ArgumentException("Give the plan with --plan, such as --plan Orders.");
        var source = Decided(Source(from, output, input), decisions);
        var inspection = DesignInspector.Preview(DesignWorkspace.Load(manifest), plan, source);
        if (json)
            Print(new
            {
                status = inspection.Status, token = inspection.Token, inspection.Message, diagnostics = inspection.Diagnostics,
                findings = inspection.Findings.Select(finding => new { kind = finding.KindName, finding.Unit, finding.Subject, finding.Message, finding.Element, finding.Owner, finding.Rule, finding.Resolution, finding.Location, finding.Impact }),
                edits = inspection.Edits,
                changes = inspection.Changes.Select(change => new
                {
                    kind = change.Change.Kind, change.Change.Element, change.Change.Metaclass, change.Change.Name, change.Change.Field, change.Change.Before, change.Change.After, change.Unit, change.Consumers
                }),
                files = inspection.Files
            });
        else
        {
            Report(inspection.Diagnostics);
            foreach (var finding in inspection.Findings)
            {
                Console.WriteLine(finding);
                if (!diff) continue;
                if (finding.Rule != null) Console.WriteLine($"    rule: {finding.Rule}");
                foreach (var line in finding.Impact) Console.WriteLine($"    {line}");
            }
            foreach (var edit in inspection.Edits) Console.WriteLine($"  edit {edit}");
            if (diff)
            {
                foreach (var change in inspection.Changes)
                    Console.WriteLine($"  {change.Change}  [{change.Unit}{(change.Consumers.Count == 0 ? "" : $"; used by {string.Join(", ", change.Consumers)}")}]");
                foreach (var file in inspection.Files) Console.WriteLine($"  {file.Action} {file.Path}");
            }
            if (inspection.Message != null && inspection.Diagnostics.All(diagnostic => diagnostic.Message != inspection.Message)) Console.Error.WriteLine(inspection.Message);
            if (inspection.Status == DesignStatus.Clean) Console.WriteLine(from == DesignInspector.Reqif ? $"{input} and the requirements of the system agree." : $"{from} and the design of {plan} agree.");
            else if (inspection.Token != null)
            {
                Console.WriteLine($"proposal: {inspection.Token}");
                Console.WriteLine($"Nothing was written. Review, then: rac design apply {manifest} --proposal {inspection.Token}{(output == null ? "" : $" --out \"{output}\"")}{(input == null ? "" : $" --in \"{input}\"")}{string.Concat(decisions.Select(decision => $" --decide {decision}"))}");
            }
            else if (inspection.Status != DesignStatus.Invalid) Console.WriteLine($"{inspection.Findings.Count} findings, and nothing that RaC can write: each one names what resolves it.");
        }
        return (int)inspection.Status;
    }

    private static int Patch(Options options, string manifest, bool json)
    {
        var diff = options.Flag("--diff");
        var plan = options.Value("--plan") ?? throw new ArgumentException("Give the plan with --plan, such as --plan Orders.");
        var target = options.Value("--target") ?? "csharp";
        var output = options.Value("--out");
        options.End();
        Patching patching;
        if (target == "csharp") patching = DesignPatcher.Preview(DesignWorkspace.Load(manifest), plan, (CSharpCode)Source("csharp", output, null), CSharpTransformer.Written);
        else if (CodePatchers.For(target) is { } patcher) patching = DesignPatcher.Preview(DesignWorkspace.Load(manifest), plan, (ProductCode)Source(target, output, null), patcher);
        else throw new ArgumentException($"rac design patch makes C# and TypeScript in this version of RaC, not {target}: {CodePatchers.Missing(target)}. rac design inspect --from {target} shows each change to make.");
        // The changed lines of each file. A patch renames and retypes, so a file keeps its count of lines.
        IEnumerable<(string Path, int Line, string? Before, string? After)> Lines() => patching.Texts.SelectMany(text =>
        {
            var before = (text.Before ?? "").Replace("\r\n", "\n").Split('\n');
            var after = (text.After ?? "").Replace("\r\n", "\n").Split('\n');
            return before.Length == after.Length
                ? Enumerable.Range(0, before.Length).Where(index => before[index] != after[index]).Select(index => (text.Path, index + 1, (string?)before[index], (string?)after[index]))
                : [(text.Path, 0, text.Before == null ? null : $"{before.Length} lines", text.After == null ? null : $"{after.Length} lines")];
        });
        object Finding(InspectionFinding finding) => new { kind = finding.KindName, finding.Unit, finding.Subject, finding.Message, finding.Element, finding.Resolution, finding.Location, fix = finding.Fix?.ToString() };
        if (json)
            Print(new
            {
                status = patching.Status, token = patching.Token, patching.Message, diagnostics = patching.Diagnostics,
                patched = patching.Patched.Select(Finding), left = patching.Left.Select(Finding), files = patching.Files,
                lines = diff ? Lines().Select(line => new { line.Path, line.Line, line.Before, line.After }) : null
            });
        else
        {
            Report(patching.Diagnostics);
            foreach (var finding in patching.Patched) Console.WriteLine($"patch {finding}");
            foreach (var finding in patching.Left) Console.WriteLine($"left {finding}");
            foreach (var file in patching.Files) Console.WriteLine($"  {file.Action} {file.Path}");
            if (diff)
                foreach (var (path, line, before, after) in Lines())
                {
                    if (before != null) Console.WriteLine($"  {path}({line}): - {before.Trim()}");
                    if (after != null) Console.WriteLine($"  {path}({line}): + {after.Trim()}");
                }
            if (patching.Message != null && patching.Diagnostics.All(diagnostic => diagnostic.Message != patching.Message)) Console.Error.WriteLine(patching.Message);
            if (patching.Token != null)
            {
                Console.WriteLine($"patch: {patching.Token}");
                Console.WriteLine($"Nothing was written. Review, then: rac design apply {manifest} --proposal {patching.Token}{(output == null ? "" : $" --out \"{output}\"")}");
            }
        }
        return (int)patching.Status;
    }

    private static int Export(Options options, string manifest, bool json)
    {
        var reqif = options.Value("--reqif") ?? throw new ArgumentException("Give the file to write with --reqif, such as --reqif saga.reqif. It is the only format of rac design export.");
        var asOf = options.Value("--as-of");
        options.End();
        var time = asOf == null ? DateTime.UtcNow : DateTime.TryParse(asOf, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed) ? parsed
            : throw new ArgumentException($"'{asOf}' is not a time: give one such as 2026-01-31T12:00:00Z.");
        var workspace = DesignWorkspace.Load(manifest);
        var result = SystemRequirements.Export(workspace, reqif, new DateTime(time.Ticks - time.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc));
        if (json) Print(new { status = result.Status, result.Message, written = result.Written, diagnostics = workspace.Diagnostics });
        else
        {
            Report(workspace.Diagnostics);
            foreach (var file in result.Written) Console.WriteLine($"  {file.Action} {file.Path}");
            (result.Status == DesignStatus.Clean ? Console.Out : Console.Error).WriteLine(result.Message);
        }
        return (int)result.Status;
    }

    // The renames that someone decided, as --decide <subject>=rename gives them.
    private static InspectionSource Decided(InspectionSource source, IReadOnlyList<string> decisions)
    {
        var renamed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var decision in decisions)
            renamed.Add(decision.Split('=') is [{ Length: > 0 } subject, "rename"] ? subject
                : throw new ArgumentException($"'{decision}' is not a decision that RaC takes: give --decide <subject>=rename, with the subject of an ambiguous finding."));
        return source with { Renamed = renamed };
    }

    // The sides that rac design inspect reads. The other languages come one at a time, each with its own evidence.
    private static InspectionSource Source(string from, string? output, string? input)
    {
        if (from == DesignInspector.Uml)
        {
            if (output != null) throw new ArgumentException("--out is for --from csharp: the folder that holds the workspaces. The UML files are read from --in.");
            return new UmlFiles(input ?? throw new ArgumentException("Give the folder of the UML files with --in, such as the one that rac design derive --out wrote."));
        }
        if (from == DesignInspector.Reqif)
        {
            if (output != null) throw new ArgumentException("--out is for --from csharp: the folder that holds the workspaces. The ReqIF file is read from --in.");
            return new ReqifFile(input ?? throw new ArgumentException("Give the ReqIF file with --in, such as the one that rac design export --reqif wrote."));
        }
        if (input != null) throw new ArgumentException($"--in is for --from {DesignInspector.Uml} and --from {DesignInspector.Reqif}. The workspaces of code are read from --out, or from the root of the system workspace.");
        if (!PlanManifest.KnownTargets.Contains(from))
            throw new ArgumentException($"'{from}' is not a side that rac design inspect reads: {string.Join(", ", Readable)}, {DesignInspector.Uml} or {DesignInspector.Reqif}.");
        var pack = Scaffolder().Pack(from);
        if (from == "csharp") return new CSharpCode(product => $"{product}.{pack.Folder}", CSharpTransformer.Suffix, output);
        return CodeReaders.For(from, product => $"{product}.{pack.Folder}", output)
            ?? throw new ArgumentException($"rac design inspect reads {string.Join(", ", Readable)}, {DesignInspector.Uml} and {DesignInspector.Reqif} in this version of RaC, not {from} yet. PLAN.RAC.MODELING.md adds the other languages one at a time.");
    }

    // The languages whose code rac design inspect reads.
    private static readonly string[] Readable = ["csharp", .. PlanManifest.KnownTargets.Where(target => CodeReaders.For(target, _ => "", null) != null)];

    // The profile of each language that rac design generates: the default one of its pack, which writes the product.
    // C# keeps rac scaffold's default, which writes only tests, and has a profile of its own for a product.
    private static Generation Preview(DesignWorkspace workspace, string plan, string target, string? output)
    {
        if (!PlanManifest.KnownTargets.Contains(target)) throw new ArgumentException($"'{target}' is not a language of RaC: {string.Join(", ", PlanManifest.KnownTargets)}.");
        var scaffolder = Scaffolder();
        var pack = scaffolder.Pack(target);
        var profile = target == "csharp" ? scaffolder.Profile(target, "csharp15", "product") : scaffolder.Profile(target);
        return DesignGenerator.Preview(workspace, plan, target, profile, product => $"{product}.{pack.Folder}", output);
    }

    private static Scaffolder Scaffolder() => new ScaffolderBuilder().AddPack<CSharpPack>().AddPack<PhpPack>().AddPack<PowerShellPack>().AddPack<PythonPack>()
        .AddPack<RustPack>().AddPack<TypeScriptPack>().Build();

    private static int Facts(Options options, string manifest)
    {
        var uml = options.Flag("--uml");
        options.End();
        var workspace = DesignWorkspace.Load(manifest);
        if (workspace.Model == null || (uml && workspace.IsInvalid))
        {
            Report(workspace.Diagnostics);
            return (int)DesignStatus.Invalid;
        }
        foreach (var line in uml ? UmlFacts.Lines(DesignFacts.Of(workspace.Designs!)) : SysmlFacts.Of(workspace.Model)) Console.WriteLine(line);
        // The facts of a system with errors are still what another tool is compared with: the errors go to the other stream.
        if (workspace.Model.HasErrors) Report(workspace.Diagnostics);
        return workspace.Model.HasErrors ? (int)DesignStatus.Invalid : 0;
    }

    private static string Summary(DesignWorkspace workspace)
    {
        var allocation = workspace.Designs!.Allocation;
        var outside = allocation.Dispositions.Count(pair => pair.Value != Disposition.Software);
        return $"{workspace.ManifestPath}: plans {allocation.Plans.Count}, shared packages {allocation.Packages.Count}, parts outside {outside}, " +
            $"UML resources {workspace.Designs.Resources.Count} ({string.Join(", ", workspace.Designs.Resources.Select(resource => resource.Name))}).";
    }

    private static object? Units(DesignWorkspace workspace) => workspace.Designs?.Allocation.BuildOrder;

    private static void Report(IEnumerable<ModelDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics.Where(diagnostic => diagnostic.Severity != DiagnosticSeverity.Information)) Console.Error.WriteLine(diagnostic);
    }

    private static void Print(object value) => Console.WriteLine(JsonSerializer.Serialize(value, Json));
}
