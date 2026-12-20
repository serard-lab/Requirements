namespace RaC.Frontend;

/// <summary>A compiled source file, with the SHA-256 that the build recorded.</summary>
public sealed record ManifestSource(string Path, string Digest);

/// <summary>
/// The rac.inputs file that the build writes next to each product, specification and test project
/// (Directory.Build.targets): what the compiler saw, so that Roslyn can compile the project again without MSBuild.
/// </summary>
/// <param name="File">The rac.inputs file itself.</param>
/// <param name="Name">The assembly name.</param>
/// <param name="ProjectFile">The project file, or null in a manifest written before the build recorded it.</param>
/// <param name="Outputs">The assembly and reference assembly that the project produces, which other projects reference.</param>
/// <param name="References">The metadata references, as full paths.</param>
/// <param name="Analyzers">The analyzer and source generator assemblies, as full paths.</param>
/// <param name="Symbols">The preprocessor symbols.</param>
public sealed record Manifest(string File, string Name, string? ProjectFile, IReadOnlyList<string> Outputs,
    IReadOnlyList<string> References, IReadOnlyList<ManifestSource> Sources, IReadOnlyList<string> Analyzers,
    IReadOnlyList<string> Symbols)
{
    public const string FileName = "rac.inputs";

    public static Manifest Read(string file)
    {
        string? name = null, project = null;
        List<string> outputs = [], references = [], analyzers = [], symbols = [];
        List<ManifestSource> sources = [];
        foreach (var line in System.IO.File.ReadAllLines(file))
        {
            if (line.Length == 0) continue;
            var parts = line.Split('|');
            switch (parts[0])
            {
                case "N" when parts.Length == 2: name = parts[1]; break;
                case "P" when parts.Length == 2: project = parts[1]; break;
                case "O" when parts.Length == 2: outputs.Add(parts[1]); break;
                case "R" when parts.Length == 2: references.Add(parts[1]); break;
                case "A" when parts.Length == 2: analyzers.Add(parts[1]); break;
                case "S" when parts.Length == 3: sources.Add(new(parts[2], parts[1])); break;
                default:
                    if (parts.Length != 1) throw new InvalidDataException($"{file}: unknown line '{line}'.");
                    symbols.Add(line);
                    break;
            }
        }
        return new(file, name ?? NameFromPath(file), project, outputs, references, sources, analyzers, symbols);
    }

    /// <summary>
    /// The manifests of one build: every project/obj/&lt;Configuration&gt;/&lt;framework&gt;/rac.inputs under the root, or,
    /// when .NET writes its build files to one folder, as in the rac container, artifacts/obj/&lt;project&gt;/&lt;configuration&gt;_&lt;framework&gt;/rac.inputs.
    /// </summary>
    public static IReadOnlyList<Manifest> Discover(string root, string configuration, string framework)
    {
        var found = new List<string>();
        var artifacts = Path.Combine(root, "artifacts", "obj");
        if (Directory.Exists(artifacts))
            foreach (var project in Directory.EnumerateDirectories(artifacts))
            {
                var file = Path.Combine(project, $"{configuration.ToLowerInvariant()}_{framework}", FileName);
                if (System.IO.File.Exists(file)) found.Add(file);
            }
        // The container also sees the host's nested obj folders through the source mounts.
        // Each build has its own paths, references and generators. Never mix them.
        if (found.Count != 0) return found.Order(StringComparer.Ordinal).Select(Read).ToArray();
        void Walk(string directory, int depth)
        {
            var file = Path.Combine(directory, "obj", configuration, framework, FileName);
            if (System.IO.File.Exists(file)) found.Add(file);
            if (depth == 0) return;
            foreach (var child in Directory.EnumerateDirectories(directory))
                if (Path.GetFileName(child) is not (".git" or ".rac" or ".vs" or ".vscode" or ".claude_tmp" or "node_modules" or "bin" or "obj"
                    or "artifacts" or "vendor" or ".venv" or "Registries"))
                    Walk(child, depth - 1);
        }
        foreach (var top in new[] { "examples", "src", "tests" })
            if (Directory.Exists(Path.Combine(root, top))) Walk(Path.Combine(root, top), 5);
        return found.Order(StringComparer.Ordinal).Select(Read).ToArray();
    }

    /// <summary>
    /// The projects that take part in a specification: those that reference RaC.Sdk, such as the .Rac projects and the
    /// tests that name criteria, and the projects they reference, such as the products. Others are left out.
    /// </summary>
    /// <param name="projects">
    /// The projects to start from instead, as full paths, such as the specifications that the workspaces' records name
    /// and their test projects. Empty: every project that references RaC.Sdk.
    /// </param>
    public static IReadOnlyList<Manifest> ForSpecifications(IReadOnlyList<Manifest> all, IReadOnlyCollection<string>? projects = null)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var byOutput = new Dictionary<string, Manifest>(comparer);
        var byName = all.GroupBy(m => m.Name, comparer).ToDictionary(g => g.Key, g => g.First(), comparer);
        foreach (var manifest in all)
            foreach (var output in manifest.Outputs) byOutput.TryAdd(output, manifest);
        var chosen = new HashSet<Manifest>();
        var named = new HashSet<string>(projects ?? [], comparer);
        var queue = new Queue<Manifest>(named.Count > 0
            ? all.Where(m => m.ProjectFile != null && named.Contains(m.ProjectFile))
            : all.Where(m => m.References.Any(r => Path.GetFileName(r).Equals("RaC.Sdk.dll", StringComparison.OrdinalIgnoreCase))));
        while (queue.TryDequeue(out var manifest))
        {
            if (!chosen.Add(manifest)) continue;
            foreach (var reference in manifest.References)
                if (byOutput.TryGetValue(reference, out var other) || byName.TryGetValue(Path.GetFileNameWithoutExtension(reference), out other))
                    queue.Enqueue(other);
        }
        return all.Where(chosen.Contains).ToArray();
    }

    // obj/Release/net10.0/rac.inputs is in the project's folder, artifacts/obj/Saga.Rac/release_net10.0/rac.inputs is in a
    // folder named after it.
    private static string NameFromPath(string file)
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(file)!);
        return folder.Parent?.Parent?.Name == "obj" && folder.Parent.Parent.Parent?.Name == "artifacts"
            ? folder.Parent.Name
            : folder.Parent?.Parent?.Parent?.Name ?? throw new InvalidDataException($"Cannot name the project of {file}.");
    }
}
