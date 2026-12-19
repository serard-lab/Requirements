using System.Text.Json;
using System.Text.Json.Serialization;
using RaC.Graph;
using RaC.Modeling;
using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Templates.CSharp;
using RaC.Templates.PHP;
using RaC.Templates.PowerShell;
using RaC.Templates.Python;
using RaC.Templates.Rust;
using RaC.Templates.TypeScript;

/// <summary>rac scaffold and model. They load a built specification, and none of them reads the trace.</summary>
internal static class ScaffoldCommands
{
    public const string Help = """
        rac scaffold --spec <project> --target <name>|all [--profile <target>/<version>/<profile>] [--out <dir>] [--diff] [--json]
                                                      create or update the workspace of a specification in other languages:
                                                      its failing tests and, in Rust, TypeScript and Python, the types of its product.
                                                      Your files are never changed. --diff shows what would happen
        rac model --spec <project>                    show the criteria and the C# product that a specification describes
          options: --configuration <name>  --framework <tfm>
        """;
    private const int Blocked = 1;
    private const string Source = "csharp";

    private static readonly JsonSerializerOptions Json = new(Snapshot.Json) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    public static bool Handles(string command) => command is "scaffold" or "model";

    public static int Run(string[] args)
    {
        var options = new Options(args[1..]);
        var spec = options.Value("--spec") ?? throw new ArgumentException("Give the specification with --spec, such as --spec examples/Builder/Builder.Rac/Builder.Rac.csproj.");
        var assembly = new Lazy<string>(() => SpecLoader.FindAssembly(spec, options.Value("--configuration") ?? "Release", options.Value("--framework")));
        return args[0] == "model" ? ShowModel(options, assembly) : Scaffold(options, spec, assembly);
    }

    private static int ShowModel(Options options, Lazy<string> assembly)
    {
        var path = assembly.Value;
        options.End();
        var specification = SpecLoader.Load(path);
        var model = ModelBuilder.Criteria(specification);
        Console.WriteLine($"specification {model.Id}\n");
        foreach (var criterion in model.Criteria)
        {
            var guards = string.Concat(criterion.Guards.Select(guard => $", when {guard.Key} is {(guard.Enabled ? "on" : "off")}"));
            Console.WriteLine($"{criterion.Kind.ToString().ToLowerInvariant()} {criterion.LocalId} of {criterion.Feature ?? "no feature"}{guards}");
            Console.WriteLine($"  {criterion.How}{(criterion.Missing == null ? "" : $" Missing: {criterion.Missing}.")}");
        }
        Console.Write("\n" + ModelBuilder.Product(specification).Describe());
        return 0;
    }

    private static int Scaffold(Options options, string spec, Lazy<string> assembly)
    {
        var scaffolder = new ScaffolderBuilder().AddPack<CSharpPack>().AddPack<PhpPack>().AddPack<PowerShellPack>().AddPack<PythonPack>().AddPack<RustPack>()
            .AddPack<TypeScriptPack>().Build();
        var preview = options.Flag("--diff");
        var json = options.Flag("--json");
        var output = options.Value("--out");
        var target = options.Value("--target") ?? throw new ArgumentException($"Give the language with --target: {string.Join(", ", scaffolder.Packs.Select(pack => pack.Name))} or all.");
        // C# is the language that the specification is written against, so 'all' means every other one.
        TemplatePack[] packs = target == "all" ? [.. scaffolder.Packs.Where(pack => pack.Name != Source)] : [scaffolder.Pack(target)];
        var profiles = Profiles(options, scaffolder, packs);
        var path = assembly.Value;
        options.End();

        var specification = SpecLoader.Load(path);
        // A pack that writes only tests does not need a product that can be modelled.
        var model = profiles.Values.Any(profile => profile.WritesProduct) ? ModelBuilder.Model(specification) : ModelBuilder.Criteria(specification);
        // Every plan and every conflict is known before the first write.
        var workspaces = packs.Select(pack =>
        {
            var profile = profiles[pack.Name];
            var name = $"{pack.Name}/{profile}";
            var directory = Path.GetFullPath(target != "all" && output != null ? output : Path.Combine(output ?? Parent(spec), $"{Component(spec)}.{pack.Folder}"));
            if (pack.Name == Source && output == null)
                throw new ArgumentException($"{Component(spec)}.{pack.Folder} is the product that the specification describes. Give another folder with --out.");
            var writer = new FileWriter(directory, new(model.Id, name, profile.Version.Generator, Specification(spec, directory)));
            var plan = profile.Plan(model);
            return (Profile: name, Directory: directory, Writer: writer, Plan: plan, Changes: writer.Preview(plan));
        }).ToArray();
        var blocked = workspaces.Any(workspace => workspace.Changes.Any(change => change.Action == FileAction.Conflict));
        if (!preview && !blocked)
            foreach (var workspace in workspaces) workspace.Writer.Apply(workspace.Plan);

        if (json)
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                component = model.Id, written = !preview && !blocked,
                workspaces = workspaces.Select(workspace => new { workspace.Profile, workspace.Directory, files = workspace.Changes })
            }, Json));
        else
        {
            foreach (var workspace in workspaces)
            {
                Console.WriteLine($"{workspace.Profile}: {workspace.Directory}");
                Console.WriteLine("  " + string.Join(", ", workspace.Changes.CountBy(change => change.Action).OrderBy(pair => pair.Key).Select(pair => $"{pair.Key.ToString().ToLowerInvariant()} {pair.Value}")));
                foreach (var change in workspace.Changes.Where(change => change.Action != FileAction.Preserve && (preview || change.Reason != null)))
                    Console.WriteLine($"  {change.Action.ToString().ToLowerInvariant()} {change.Path}{(change.Reason == null ? "" : ": " + change.Reason)}");
            }
            Console.WriteLine(blocked ? "Nothing was written: resolve the conflicts first." : preview ? "Nothing was written: this is a preview."
                : $"Next: rac test --workspace \"{workspaces[0].Directory}\". Each test fails until you write it.");
        }
        return blocked ? Blocked : 0;
    }

    private static Dictionary<string, Profile> Profiles(Options options, Scaffolder scaffolder, TemplatePack[] packs)
    {
        var profiles = packs.ToDictionary(pack => pack.Name, pack => scaffolder.Profile(pack.Name));
        foreach (var name in options.Values("--profile"))
        {
            var parts = name.Split('/');
            if (parts.Length != 3) throw new ArgumentException($"'{name}' is not a profile. Expected <target>/<version>/<profile>, such as rust/rust1100/nextest.");
            if (!profiles.ContainsKey(parts[0])) throw new ArgumentException($"--profile {name} is for a target that --target leaves out.");
            profiles[parts[0]] = scaffolder.Profile(parts[0], parts[1], parts[2]);
        }
        return profiles;
    }

    // examples/Builder/Builder.Rac/Builder.Rac.csproj gives Builder, and its workspaces go to examples/Builder.
    private static string Component(string spec)
    {
        var name = Path.GetFileNameWithoutExtension(spec);
        return name.EndsWith(".Rac", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    // The record names the specification's project from the workspace, so that rac lsp knows what to build for it.
    private static string? Specification(string spec, string directory) =>
        SpecLoader.FindProject(spec) is { } project ? Path.GetRelativePath(directory, project).Replace('\\', '/') : null;

    private static string Parent(string spec) => spec.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        ? Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(spec)))!
        : throw new ArgumentException("--spec is an assembly, so the place of the workspaces is unknown. Give it with --out.");
}
