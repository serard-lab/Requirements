using System.Text.Json.Nodes;
using System.Xml.Linq;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.CSharp.CSharp15.MSTest.Templates;

/// <summary>.gitattributes: LF in every text file, as the generated files have.</summary>
public class GitAttributes : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) => [File(".gitattributes", Code.Of($"* text=auto eol=lf"))];
}

/// <summary>
/// .gitignore: what rac and the tools write into the workspace, such as the test results in .rac and the dependencies
/// that rac install puts where editors find them.
/// </summary>
public class GitIgnore : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) => [File(".gitignore", Code.Of($"""
        .rac/
        bin/
        obj/
        artifacts/
        """))];
}

/// <summary>global.json: the lowest SDK. A later feature band of the same major version is used when it is the one installed.</summary>
public class GlobalJson : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) =>
        [Json("global.json", new JsonObject { ["sdk"] = new JsonObject { ["version"] = workspace.Version.Sdk, ["rollForward"] = "latestFeature" } })];
}

/// <summary>Directory.Build.props: the settings of every project, and the test report that rac test reads.</summary>
public class BuildProps : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) => [Xml("Directory.Build.props", Content(workspace))];

    protected virtual XElement Content(CSharpWorkspace workspace) => new("Project",
        new XElement("PropertyGroup",
            new XElement("TargetFramework", workspace.Version.Framework),
            new XElement("LangVersion", workspace.Version.LangVersion),
            new XElement("Nullable", "enable"),
            new XElement("ImplicitUsings", "enable"),
            new XElement("TreatWarningsAsErrors", "true")),
        new XComment(" dotnet test writes its results in .rac, the folder that rac test reads, and the only one a container can write to. "),
        new XElement("PropertyGroup",
            new XElement("VSTestLogger", "trx"),
            new XElement("VSTestResultsDirectory", "$(MSBuildThisFileDirectory).rac/test-results/csharp")));
}

/// <summary>Directory.Packages.props: one version of each package, for every project.</summary>
public class PackagesProps : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) => [Xml("Directory.Packages.props", Content(workspace))];

    protected virtual IEnumerable<(string Id, string Version)> Packages(CSharpWorkspace workspace) =>
    [
        ("Microsoft.NET.Test.Sdk", workspace.Version.TestSdk),
        ("MSTest.TestAdapter", workspace.Version.MSTest),
        ("MSTest.TestFramework", workspace.Version.MSTest)
    ];

    protected virtual XElement Content(CSharpWorkspace workspace) => new("Project",
        new XElement("PropertyGroup", new XElement("ManagePackageVersionsCentrally", "true")),
        new XElement("ItemGroup", Packages(workspace).Select(package =>
            new XElement("PackageVersion", new XAttribute("Include", package.Id), new XAttribute("Version", package.Version)))));
}

/// <summary>The solution, with every project of the workspace.</summary>
public class SolutionFile : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) =>
    [
        Xml(workspace.Solution, new XElement("Solution", Projects(workspace).Select(project =>
            new XElement("Project", new XAttribute("Path", CSharpWorkspace.ProjectFile(project))))))
    ];

    protected virtual IEnumerable<string> Projects(CSharpWorkspace workspace) => [workspace.RequirementsProject, workspace.TestsProject];
}

/// <summary>rac.toolchain.json: the Containerfile that rac test builds the workspace's image from.</summary>
public class Toolchain : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace)
    {
        var version = workspace.Version;
        return
        [
            Json("rac.toolchain.json", new JsonObject
            {
                ["target"] = "csharp",
                ["default"] = version.Framework,
                ["versions"] = new JsonObject { [version.Framework] = new JsonObject { ["build"] = workspace.Containerfile } }
            })
        ];
    }
}

/// <summary>The Containerfile of the workspace's image, with its base pinned by digest, so that the workspace needs nothing else to run.</summary>
public class ToolchainImage : CSharpTemplate
{
    public override IEnumerable<PlannedFile> Plan(CSharpWorkspace workspace) => [File(workspace.Containerfile, Content(workspace))];

    protected virtual Code Content(CSharpWorkspace workspace) => Code.Of($$"""
        # The image that rac test runs this workspace in. rac.toolchain.json names this file.
        FROM {{workspace.Version.Image.Reference}}
        """);
}
