using System.Text.Json;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Templates.Python;
using RaC.Templates.TypeScript;

/// <summary>
/// The semantic renames of the languages other than C#, which rac design patch runs on a copy of the workspaces. Each is
/// the language's own, run as its parser is: by the tool that this computer has when it runs Windows, otherwise in the
/// container of the language.
/// </summary>
internal static class CodePatchers
{
    private const string Folder = ".rac/inspect";

    /// <summary>The patcher of a language, or null when RaC has none for it yet.</summary>
    public static FilePatcher? For(string language) => language switch
    {
        "typescript" => TypeScript,
        "python" => Python,
        _ => null
    };

    /// <summary>Why a language has no patcher yet, for the message of rac design patch.</summary>
    public static string Missing(string language) => language switch
    {
        "rust" => "rust-analyzer renames by meaning only through its language server, which RaC does not drive yet",
        "php" => "phpactor renames by meaning only through its language server, which RaC does not drive yet",
        "powershell" => "PowerShell scripts use members by name at run time, so no tool can tell which uses of a name a rename must follow",
        _ => $"RaC has no patcher of {language}"
    };

    // TypeScript's language service, from the typescript package that the reader pins, over every TypeScript workspace.
    private static IReadOnlyList<string> TypeScript(string root, IReadOnlyList<PatchedProduct> products, IReadOnlyList<CodeChange> changes, string tools)
    {
        var refused = new List<string>();
        var requested = new List<object>();
        // Retypes first, then members, then types: a rename never hides what a later change names.
        foreach (var change in changes.OrderBy(change => change.Fix switch { CodeRetype => 0, CodeRename { Member: not null } => 1, _ => 2 }))
        {
            switch (change.Fix)
            {
                case CodeRetype retype when TypeScriptTransformer.Written(retype.To) is { } to:
                    requested.Add(new { kind = "retype", file = change.File, type = retype.Type, member = TypeScriptTransformer.MemberName(retype.Member), to });
                    break;
                case CodeRetype retype:
                    refused.Add($"{retype.Type}.{retype.Member}: {retype.To} names a type of a product, which the file would import. The patch does not write imports.");
                    break;
                case CodeRename { Member: { } member } rename:
                    requested.Add(new { kind = "rename", file = change.File, type = rename.Type, member = TypeScriptTransformer.MemberName(member), name = TypeScriptTransformer.MemberName(rename.Name) });
                    break;
                case CodeRename rename:
                    requested.Add(new { kind = "rename", file = change.File, type = rename.Type, member = (string?)null, name = rename.Name,
                        from = TypeScriptTransformer.ModuleOf(rename.Type), module = TypeScriptTransformer.ModuleOf(rename.Name) });
                    break;
                default:
                    refused.Add($"{change.Fix}: no change of TypeScript makes it.");
                    break;
            }
        }
        if (requested.Count == 0) return refused;

        var request = new
        {
            folders = products.Select(product => $"{product.Directory}/packages").ToArray(),
            packages = products.ToDictionary(product => $"{TypeScriptTransformer.Scope}/{TypeScriptTransformer.Package(product.Name)}",
                product => $"{product.Directory}/{TypeScriptReader.Folder(product.Name)}/index.ts"),
            changes = requested
        };
        // The typescript package that the reader installed in a workspace, or a new install beside the copy.
        var program = products.Select(product => $"{product.Directory}/{Folder}/typescript").FirstOrDefault(folder => File.Exists(Path.Combine(root, folder, "node_modules", "typescript", "package.json")));
        var commands = new List<string[]>();
        if (program == null)
        {
            program = $"{Folder}/typescript";
            commands.Add(["npm", "ci", "--prefix", program, "--ignore-scripts", "--no-audit", "--no-fund", "--loglevel=error"]);
        }
        foreach (var (path, text) in TypeScriptReader.Program)
        {
            var target = Path.Combine(root, program, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, text);
        }
        Directory.CreateDirectory(Path.Combine(root, ".rac"));
        File.WriteAllText(Path.Combine(root, Folder + "-patch.json"), JsonSerializer.Serialize(request));
        commands.Add(["node", $"{program}/{TypeScriptReader.PatcherName}", $"{Folder}-patch.json", $"{Folder}-patched.json"]);
        var output = Path.Combine(root, Folder + "-patched.json");
        var (exitCode, failed) = CodeReaders.Installed("node", null) ? CodeReaders.Local(root, commands) : CodeReaders.InContainer(root, commands, "typescript");
        if (exitCode != 0 || !File.Exists(output)) throw new IOException($"TypeScript's language service did not patch {root}: {string.Join(' ', failed)} exited with {exitCode}.");

        refused.AddRange(Written(root, output, TypeScriptReader.PatcherName, TypeScriptReader.PatcherVersion));
        File.Delete(Path.Combine(root, Folder + "-patch.json"));
        return refused;
    }

    // The rename of pyright's language server, driven by node over every Python workspace. Pyright renames a class but
    // not the module that is named after it, so types keep their names.
    private static IReadOnlyList<string> Python(string root, IReadOnlyList<PatchedProduct> products, IReadOnlyList<CodeChange> changes, string tools)
    {
        var refused = new List<string>();
        var requested = new List<object>();
        foreach (var change in changes.OrderBy(change => change.Fix is CodeRetype ? 0 : 1))
        {
            switch (change.Fix)
            {
                case CodeRetype retype when PythonTransformer.Written(retype.To) is { } to:
                    requested.Add(new { kind = "retype", file = change.File, type = retype.Type, member = PythonTransformer.Snake(retype.Member), to });
                    break;
                case CodeRetype retype:
                    refused.Add($"{retype.Type}.{retype.Member}: {retype.To} names a type of a product, which the file would import. The patch does not write imports.");
                    break;
                case CodeRename { Member: { } member } rename:
                    requested.Add(new { kind = "rename", file = change.File, type = rename.Type, member = PythonTransformer.Snake(member), name = PythonTransformer.Snake(rename.Name) });
                    break;
                case CodeRename rename:
                    refused.Add($"{rename.Type}: pyright renames a class but not its module, {PythonTransformer.Snake(rename.Type)}.py, so the patch does not rename types of Python. Rename it to {rename.Name} with its module yourself.");
                    break;
                default:
                    refused.Add($"{change.Fix}: no change of Python makes it.");
                    break;
            }
        }
        if (requested.Count == 0) return refused;

        // On this computer, pyright is installed once in the tools of the workspace; in the container, beside the copy.
        var local = CodeReaders.Installed("node", null);
        var program = local ? Path.Combine(tools, "python") : $"{RacFolder}/patch-tools/python";
        var commands = new List<string[]>();
        var installed = Path.Combine(local ? program : Path.Combine(root, program), "node_modules", "pyright", "package.json");
        if (!File.Exists(installed) || JsonDocument.Parse(File.ReadAllText(installed)).RootElement.GetProperty("version").GetString() != PythonReader.Renamer)
            commands.Add(["npm", "ci", "--prefix", program, "--ignore-scripts", "--no-audit", "--no-fund", "--loglevel=error"]);
        foreach (var (path, text) in PythonReader.Patcher)
        {
            var target = Path.Combine(local ? program : Path.Combine(root, program), path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, text);
        }
        var request = new
        {
            folders = products.Select(product => $"{product.Directory}/packages").ToArray(),
            sources = products.Select(product => $"{product.Directory}/{Path.GetDirectoryName(PythonReader.Folder(product.Name))!.Replace('\\', '/')}").ToArray(),
            server = $"{program.Replace('\\', '/')}/node_modules/pyright/langserver.index.js",
            changes = requested
        };
        Directory.CreateDirectory(Path.Combine(root, RacFolder));
        File.WriteAllText(Path.Combine(root, RacFolder, "python-patch.json"), JsonSerializer.Serialize(request));
        commands.Add(["node", $"{program.Replace('\\', '/')}/{PythonReader.PatcherName}", $"{RacFolder}/python-patch.json", $"{RacFolder}/python-patched.json"]);
        var output = Path.Combine(root, RacFolder, "python-patched.json");
        var (exitCode, failed) = local ? CodeReaders.Local(root, commands) : CodeReaders.InContainer(root, commands, "typescript");
        if (exitCode != 0 || !File.Exists(output)) throw new IOException($"pyright did not patch {root}: {string.Join(' ', failed)} exited with {exitCode}.");
        refused.AddRange(Written(root, output, PythonReader.PatcherName, PythonReader.PatcherVersion));
        File.Delete(Path.Combine(root, RacFolder, "python-patch.json"));
        return refused;
    }

    private const string RacFolder = ".rac";

    // Writes the files of a patcher's output into the copy, and gives what it refused.
    private static IReadOnlyList<string> Written(string root, string output, string patcher, string version)
    {
        using var answer = JsonDocument.Parse(File.ReadAllText(output));
        if (answer.RootElement.GetProperty("patcher").GetString() != version)
            throw new InvalidDataException($"{patcher} wrote version {answer.RootElement.GetProperty("patcher").GetString()} of its output, and RaC reads {version}.");
        foreach (var file in answer.RootElement.GetProperty("files").EnumerateArray())
        {
            var from = Path.Combine(root, file.GetProperty("path").GetString()!);
            var to = Path.Combine(root, file.GetProperty("newPath").GetString()!);
            if (from != to) File.Delete(from);
            File.WriteAllText(to, file.GetProperty("text").GetString());
        }
        var refused = answer.RootElement.GetProperty("refused").EnumerateArray().Select(reason => reason.GetString()!).ToList();
        File.Delete(output);
        return refused;
    }
}
