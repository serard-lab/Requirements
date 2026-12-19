using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Scaffold.Templates;

// The templates of the files that belong to Git or to RaC rather than to a language, which every pack uses. Their output,
// as that of the packs' templates, is under MIT-0: the files they write owe RaC nothing.

/// <summary>.gitattributes: LF in every text file, as the generated files have.</summary>
public class GitAttributes<TWorkspace> : FileTemplate<TWorkspace>
{
    public override IEnumerable<PlannedFile> Plan(TWorkspace workspace) => [File(".gitattributes", Code.Of($"* text=auto eol=lf"))];
}

/// <summary>
/// .gitignore: what rac and the tools write into the workspace. rac writes test results and copies in .rac/, and the
/// pack names the folders and files of its tools, such as the dependencies that rac install puts where editors find them.
/// </summary>
/// <param name="patterns">The pack's own patterns, such as node_modules/, after .rac/.</param>
public partial class GitIgnore<TWorkspace>(params string[] patterns) : FileTemplate<TWorkspace>
{
    public override IEnumerable<PlannedFile> Plan(TWorkspace workspace) =>
        [File(".gitignore", Code.Join(Code.Of($"\n"), Patterns(workspace).Select(Pattern)))];

    protected virtual IEnumerable<string> Patterns(TWorkspace workspace) => [".rac/", .. patterns];

    // A name or a folder, such as .venv/ or .php-cs-fixer.cache: no space, comment, negation or escape, which Git reads apart.
    private static Code Pattern(string pattern) => SimplePattern().IsMatch(pattern) ? Code.Escaped(pattern)
        : throw new ArgumentException($"'{pattern}' is not a plain name or folder for .gitignore.", nameof(pattern));

    [GeneratedRegex(@"\A[A-Za-z0-9_.*-][A-Za-z0-9_.*/-]*\z")]
    private static partial Regex SimplePattern();
}

/// <summary>
/// rac.toolchain.json: the target, the lines that rac test runs the workspace on, each built from its Containerfile, the
/// lowest by default, and the products that rac publish puts in the local registry.
/// </summary>
public class ToolchainFile<TWorkspace> : FileTemplate<TWorkspace> where TWorkspace : PackWorkspace
{
    public override IEnumerable<PlannedFile> Plan(TWorkspace workspace) => [Json("rac.toolchain.json", Content(workspace))];

    protected virtual JsonObject Content(TWorkspace workspace)
    {
        var versions = new JsonObject();
        foreach (var runtime in workspace.Runtimes) versions[runtime.Version] = new JsonObject { ["build"] = workspace.Containerfile(runtime) };
        var settings = new JsonObject { ["target"] = workspace.Target, ["default"] = workspace.Runtimes[0].Version, ["versions"] = versions };
        if (workspace.Published.Count > 0) settings["publish"] = new JsonArray([.. workspace.Published.Select(name => JsonValue.Create(name))]);
        return settings;
    }
}
