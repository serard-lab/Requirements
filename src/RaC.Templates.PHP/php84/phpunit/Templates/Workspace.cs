using System.Text.Json.Nodes;
using System.Xml.Linq;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PHP.Php84.PHPUnit.Templates;

/// <summary>.gitattributes: LF in every text file, as the generated files have.</summary>
public class GitAttributes : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) => [File(".gitattributes", Code.Of($"* text=auto eol=lf"))];
}

/// <summary>The root composer.json: the requirements package from a path repository, PHPUnit, and the tests' autoloading.</summary>
public class RootComposer : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) => [Json("composer.json", Content(workspace))];

    protected virtual JsonObject Content(PhpWorkspace workspace) => new()
    {
        ["name"] = workspace.RootPackage,
        ["type"] = "project",
        ["require"] = new JsonObject { ["php"] = $">={workspace.Version.Php}", [workspace.RequirementsPackage] = "0.0.0" },
        ["require-dev"] = new JsonObject { ["phpunit/phpunit"] = workspace.Version.PhpUnit },
        ["repositories"] = new JsonArray(new JsonObject { ["type"] = "path", ["url"] = "packages/*" }),
        ["autoload-dev"] = new JsonObject { ["psr-4"] = new JsonObject { [workspace.TestsNamespace + @"\"] = "tests/" } },
        ["scripts"] = new JsonObject { ["test"] = "phpunit" }
    };
}

/// <summary>phpunit.xml: the acceptance tests, and a JUnit report where rac test reads it.</summary>
public class PhpUnitConfig : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) => [Xml("phpunit.xml", Content(workspace))];

    protected virtual XElement Content(PhpWorkspace workspace)
    {
        XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
        return new("phpunit",
            new XAttribute(XNamespace.Xmlns + "xsi", xsi),
            new XAttribute(xsi + "noNamespaceSchemaLocation", "vendor/phpunit/phpunit/phpunit.xsd"),
            new XAttribute("bootstrap", "vendor/autoload.php"),
            new XAttribute("failOnWarning", "true"),
            new XAttribute("failOnRisky", "true"),
            new XElement("testsuites", new XElement("testsuite", new XAttribute("name", "acceptance"), new XElement("directory", "tests/Acceptance"))),
            new XElement("logging", new XElement("junit", new XAttribute("outputFile", ".rac/test-results/php/junit.xml"))));
    }
}

/// <summary>rac.toolchain.json: the PHP lines that rac test runs, each built from a Containerfile of the workspace.</summary>
public class Toolchain : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace)
    {
        var versions = new JsonObject();
        foreach (var runtime in workspace.Version.Runtimes) versions[runtime.Version] = new JsonObject { ["build"] = PhpWorkspace.Containerfile(runtime) };
        return [Json("rac.toolchain.json", new JsonObject { ["target"] = "php", ["default"] = workspace.Version.Php, ["versions"] = versions })];
    }
}

/// <summary>
/// One Containerfile per PHP line: the official PHP image, Composer copied from its own image, and unzip, which Composer
/// needs to unpack packages. Every image is pinned by digest, so the workspace needs nothing else to run.
/// </summary>
public class ToolchainImage : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) =>
        workspace.Version.Runtimes.Select(runtime => File(PhpWorkspace.Containerfile(runtime), Content(workspace, runtime)));

    protected virtual Code Content(PhpWorkspace workspace, PhpRuntime runtime) => Code.Of($$"""
        # The image that rac test runs this workspace in. rac.toolchain.json names this file.
        FROM {{runtime.Image.Reference}}
        COPY --from={{workspace.Version.Composer.Reference}} /usr/bin/composer /usr/bin/composer
        # Composer unpacks packages with unzip.
        RUN apt-get update && apt-get install -y --no-install-recommends unzip && rm -rf /var/lib/apt/lists/*
        """);
}
