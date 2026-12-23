using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RaC.Interchange.CSharp;
using RaC.Modeling.Design;
using RaC.Modeling.Transformations;
using RaC.Templates.PHP;
using RaC.Templates.PowerShell;
using RaC.Templates.Python;
using RaC.Templates.Rust;
using RaC.Templates.TypeScript;
using RaC.Toolchain;

/// <summary>
/// The parsers of the languages other than C#, which rac design inspect runs on a workspace. Each one is the language's
/// own, run by the language's tool: the one installed on this computer when it runs Windows and has it, otherwise the
/// one of the workspace's container. Its output stays in .rac/inspect of the workspace with a digest of the files that it
/// read, so that an inspection and its apply run the parser once for files that did not change.
/// </summary>
internal static class CodeReaders
{
    private const string Folder = WorkspaceMounts.Output + "/inspect";

    /// <param name="folder">The name of the workspace of a product, such as Payments.PHP for Payments.</param>
    /// <param name="output">The folder that holds the workspaces, or null for the root of the system workspace.</param>
    public static ProductCode? For(string language, Func<string, string> folder, string? output) => language switch
    {
        "php" => new("php", folder, PhpReader.Version, Php, output),
        "rust" => new("rust", folder, RustReader.Version, Rust, output),
        "powershell" => new("powershell", folder, $"{PowerShellReader.Version}+csharp-{CSharpSourceReader.Version}", PowerShell, output),
        "python" => new("python", folder, PythonReader.Version, Python, output),
        "typescript" => new("typescript", folder, $"{TypeScriptReader.Version}+typescript-{TypeScriptReader.Parser}", TypeScript, output),
        _ => null
    };

    private static CodeRead Php(CodeReading reading)
    {
        var package = PhpReader.Folder(reading.Product);
        var sources = Sources(reading.Workspace, package, "*.php");
        var json = Run(reading.Workspace, "php", PhpReader.Version, sources, [(PhpReader.ScriptName, PhpReader.Script)],
            [["php", $"{Folder}/{PhpReader.ScriptName}", $"{Folder}/php-declarations.json", package]], $"{Folder}/php-declarations.json");
        PhpDeclarations declarations;
        try
        {
            declarations = PhpReader.Parse(json);
        }
        catch (InvalidDataException error)
        {
            return new(new(new(reading.Product, []), new Dictionary<string, string>(), []), sources, [error.Message]);
        }
        var read = PhpReader.Read(reading.Product, reading.Shown, declarations, reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))])
        {
            Ambiguous = [.. read.Ambiguous.Select(each => (each.Location, each.Subject, each.Reason))]
        }, sources, read.Errors);
    }

    // cargo builds the reader in .rac/inspect/rust once, and again only when its files change.
    private static CodeRead Rust(CodeReading reading)
    {
        var crate = RustReader.Folder(reading.Product);
        var sources = Sources(reading.Workspace, crate, "*.rs");
        const string program = Folder + "/rust";
        var json = Run(reading.Workspace, "cargo", RustReader.Version, sources, [.. RustReader.Program.Select(file => ($"rust/{file.Path}", file.Text))],
            [["cargo", "run", "--quiet", "--locked", "--manifest-path", $"{program}/Cargo.toml", "--target-dir", $"{program}/target", "--", $"{Folder}/rust-declarations.json", crate]],
            $"{Folder}/rust-declarations.json");
        RustDeclarations declarations;
        try
        {
            declarations = RustReader.Parse(json);
        }
        catch (InvalidDataException error)
        {
            return new(new(new(reading.Product, []), new Dictionary<string, string>(), []), sources, [error.Message]);
        }
        var read = RustReader.Read(reading.Product, reading.Shown, declarations, reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))]), sources, read.Errors);
    }

    // PowerShell's parser reads the scripts of the module, and RaC's C# reader its C# types, which the module compiles.
    private static CodeRead PowerShell(CodeReading reading)
    {
        var module = PowerShellReader.Folder(reading.Product);
        var scripts = Sources(reading.Workspace, module, "*.psm1").Concat(Sources(reading.Workspace, module, "*.ps1")).OrderBy(file => file.Path, StringComparer.Ordinal).ToList();
        var types = Sources(reading.Workspace, PowerShellReader.TypesFolder(reading.Product), "*.cs").Where(file => PowerShellReader.IsDesigned(file.Path)).ToList();
        var csharp = CSharpSourceReader.Read(reading.Product, PowerShellTransformer.Namespace(reading.Product),
            [.. types.Select(file => new CSharpSource($"{reading.Shown}/{file.Path}", file.Text.Replace("\r\n", "\n", StringComparison.Ordinal)))], reading.Others, PowerShellTransformer.Suffix);
        var json = Run(reading.Workspace, "pwsh", PowerShellReader.Version, scripts, [(PowerShellReader.ScriptName, PowerShellReader.Script)],
            [["pwsh", "-NoProfile", "-NonInteractive", "-File", $"{Folder}/{PowerShellReader.ScriptName}", $"{Folder}/powershell-declarations.json", module]],
            $"{Folder}/powershell-declarations.json");
        IReadOnlyList<(string Path, string Text)> sources = [.. scripts, .. types];
        PowerShellDeclarations declarations;
        try
        {
            declarations = PowerShellReader.Parse(json);
        }
        catch (InvalidDataException error)
        {
            return new(new(new(reading.Product, []), new Dictionary<string, string>(), []), sources, [error.Message]);
        }
        var read = PowerShellReader.Read(reading.Product, reading.Shown, declarations,
            (csharp.Model, csharp.Locations, [.. csharp.Unread.Select(unread => new PowerShellUnread(unread.Location, unread.Subject, unread.Reason))]), reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))]), sources, [.. csharp.Errors, .. read.Errors]);
    }

    // Python's ast reads the package. A Python of this computer older than the toolchain's cannot read all that the
    // transformer writes, so the container's runs then.
    private static CodeRead Python(CodeReading reading)
    {
        var package = PythonReader.Folder(reading.Product);
        var sources = Sources(reading.Workspace, package, "*.py");
        var json = Run(reading.Workspace, "python", PythonReader.Version, sources, [(PythonReader.ScriptName, PythonReader.Script)],
            [["python", "-I", $"{Folder}/{PythonReader.ScriptName}", $"{Folder}/python-declarations.json", package]], $"{Folder}/python-declarations.json", PythonReader.Reads);
        PythonDeclarations declarations;
        try
        {
            declarations = PythonReader.Parse(json);
        }
        catch (InvalidDataException error)
        {
            return new(new(new(reading.Product, []), new Dictionary<string, string>(), []), sources, [error.Message]);
        }
        var read = PythonReader.Read(reading.Product, reading.Shown, declarations, reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))]), sources, read.Errors);
    }

    // TypeScript's parser comes from the typescript package that the reader's lock file pins, which npm installs in
    // .rac/inspect/typescript once. The workspace's own TypeScript gives its syntax tree only through an unstable API.
    private static CodeRead TypeScript(CodeReading reading)
    {
        var package = TypeScriptReader.Folder(reading.Product);
        var sources = Sources(reading.Workspace, package, "*.ts").Where(file => !file.Path.EndsWith(".d.ts", StringComparison.Ordinal)).ToList();
        const string program = Folder + "/typescript";
        var installed = Path.Combine(reading.Workspace, program, "node_modules", "typescript", "package.json");
        var current = File.Exists(installed) && JsonDocument.Parse(File.ReadAllText(installed)).RootElement.GetProperty("version").GetString() == TypeScriptReader.Parser;
        string[][] commands =
        [
            .. current ? [] : new[] { new[] { "npm", "ci", "--prefix", program, "--ignore-scripts", "--no-audit", "--no-fund", "--loglevel=error" } },
            ["node", $"{program}/{TypeScriptReader.ScriptName}", $"{Folder}/typescript-declarations.json", package]
        ];
        var json = Run(reading.Workspace, "node", TypeScriptReader.Version, sources, [.. TypeScriptReader.Program.Select(file => ($"typescript/{file.Path}", file.Text))],
            commands, $"{Folder}/typescript-declarations.json");
        TypeScriptDeclarations declarations;
        try
        {
            declarations = TypeScriptReader.Parse(json);
        }
        catch (InvalidDataException error)
        {
            return new(new(new(reading.Product, []), new Dictionary<string, string>(), []), sources, [error.Message]);
        }
        var read = TypeScriptReader.Read(reading.Product, reading.Shown, declarations, reading.Expected, reading.Others);
        return new(new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))]), sources, read.Errors);
    }

    /// <summary>The files of a folder of the workspace, by their path relative to it, with / between folders.</summary>
    private static IReadOnlyList<(string Path, string Text)> Sources(string workspace, string folder, string pattern)
    {
        var full = Path.Combine(workspace, folder);
        if (!Directory.Exists(full)) return [];
        return [.. Directory.EnumerateFiles(full, pattern, SearchOption.AllDirectories)
            .Select(file => (Path.GetRelativePath(workspace, file).Replace('\\', '/'), File.ReadAllText(file)))
            .OrderBy(file => file.Item1, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Runs a parser on the files of a workspace, unless .rac/inspect holds its output for these files already, and returns
    /// what it wrote.
    /// </summary>
    /// <param name="program">The files of the parser, by their path in .rac/inspect. Each is written when its text changed.</param>
    /// <param name="commands">The commands, in order, with paths relative to the workspace.</param>
    /// <param name="written">The file that the command writes, relative to the workspace.</param>
    /// <param name="accepts">Whether what the installed tool prints for --version names one that can run the parser. Null accepts any.</param>
    private static string Run(string workspace, string tool, string version, IReadOnlyList<(string Path, string Text)> sources, IReadOnlyList<(string Path, string Text)> program,
        IReadOnlyList<string[]> commands, string written, Func<string, bool>? accepts = null)
    {
        var inputs = new StringBuilder($"{tool} {version}\n");
        foreach (var (path, text) in sources) inputs.Append($"{path} {Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}\n");
        var digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(inputs.ToString())));
        var output = Path.Combine(workspace, written);
        var stamp = output + ".sha256";
        if (File.Exists(output) && File.Exists(stamp) && File.ReadAllText(stamp).Trim() == digest) return File.ReadAllText(output);

        foreach (var (path, text) in program)
        {
            var target = Path.Combine(workspace, Folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (!File.Exists(target) || File.ReadAllText(target) != text) File.WriteAllText(target, text);
        }
        if (File.Exists(output)) File.Delete(output);
        var (exitCode, failed) = Installed(tool, accepts) ? Local(workspace, commands) : InContainer(workspace, commands);
        if (exitCode != 0 || !File.Exists(output))
            throw new IOException($"The parser of {tool} did not read {workspace}: {string.Join(' ', failed)} exited with {exitCode}{(File.Exists(output) ? "" : $", and wrote no {written}")}.");
        File.WriteAllText(stamp, digest + "\n");
        return File.ReadAllText(output);
    }

    // Windows runs use the tools that this computer has. Linux and macOS always use the container, as rac test does.
    internal static bool Installed(string tool, Func<string, bool>? accepts)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var result = new HostCommands().RunAsync(tool, ["--version"], CancellationToken.None).GetAwaiter().GetResult();
        return result.ExitCode == 0 && (accepts == null || accepts(result.Output + result.Error));
    }

    /// <returns>The exit code of the last command that ran, and that command.</returns>
    internal static (int ExitCode, string[] Command) Local(string workspace, IReadOnlyList<string[]> commands)
    {
        foreach (var arguments in commands)
        {
            // npm is a script on Windows, which finds npm beside itself only when it is started by its full path.
            var program = OperatingSystem.IsWindows() && arguments[0] == "npm" ? OnPath("npm.cmd") ?? "npm.cmd" : arguments[0];
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(program, arguments[1..])
            {
                WorkingDirectory = workspace, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
            }) ?? throw new IOException($"{arguments[0]} cannot be started.");
            // What the parser prints goes to standard error: standard output may carry --json.
            var printed = process.StandardOutput.ReadToEndAsync();
            Console.Error.Write(process.StandardError.ReadToEnd());
            Console.Error.Write(printed.GetAwaiter().GetResult());
            process.WaitForExit();
            if (process.ExitCode != 0) return (process.ExitCode, arguments);
        }
        return (0, commands[^1]);
    }

    private static string? OnPath(string file) => (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .Select(folder => Path.Combine(folder.Trim('"'), file)).FirstOrDefault(File.Exists);

    /// <param name="target">The target of the toolchain, for a folder that is no workspace of its own, such as one that holds several.</param>
    internal static (int ExitCode, string[] Command) InContainer(string workspace, IReadOnlyList<string[]> commands, string? target = null)
    {
        var overrides = new Overrides(null, null, null, null, null);
        var toolchain = Toolchain.Resolve(Environment.CurrentDirectory, workspace, target, overrides);
        var engine = ContainerEngine.ConnectAsync(new HostCommands(Console.Error), EngineSettings.Resolve(toolchain.Workspace, overrides, Environment.GetEnvironmentVariable), CancellationToken.None)
            .GetAwaiter().GetResult();
        var exitCode = new ToolchainRunner(engine, Console.Error).RunAsync(toolchain, toolchain.Default.Value, [.. commands.Select(arguments => new Step(true, arguments))], [], CancellationToken.None)
            .GetAwaiter().GetResult().ExitCode;
        return (exitCode, commands[^1]);
    }
}
