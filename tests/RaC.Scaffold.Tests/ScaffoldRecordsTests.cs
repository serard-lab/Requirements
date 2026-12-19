using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Files;

namespace RaC.Scaffold.Tests;

/// <summary>A workspace's record names the specification project that rac lsp builds for it.</summary>
[TestClass]
public sealed class ScaffoldRecordsTests
{
    private static readonly WorkspaceOrigin Origin = new("SAMPLE", "php/php85/phpunit", "1.0.0", "../Sample.Rac/Sample.Rac.csproj");
    private const string Project = "examples/Sample/Sample.Rac/Sample.Rac.csproj";

    private static string Record(string specification) => $$"""{ "component": "SAMPLE", "specification": "{{specification}}" }""";

    [TestMethod]
    public void TheRecordNamesTheSpecificationProjectOnlyWhenItIsKnown()
    {
        using var directory = new TestDirectory();
        new FileWriter(Path.Combine(directory.Root, "named"), Origin).Apply(new([]));
        new FileWriter(Path.Combine(directory.Root, "assembly"), Origin with { Specification = null }).Apply(new([]));
        StringAssert.Contains(File.ReadAllText(Path.Combine(directory.Root, "named", FileWriter.RecordFile)),
            "\"generator\": \"1.0.0\",\n  \"specification\": \"../Sample.Rac/Sample.Rac.csproj\",\n  \"generated\"");
        Assert.IsFalse(File.ReadAllText(Path.Combine(directory.Root, "assembly", FileWriter.RecordFile)).Contains("specification"));
    }

    [TestMethod]
    public void FindsEachProjectOnceWithTheWorkspacesThatNameIt()
    {
        using var directory = new TestDirectory();
        directory.Write(Project, "<Project />").Write("examples/Other/Other.Rac/Other.Rac.csproj", "<Project />")
            .Write("examples/Sample/Sample.Python/" + FileWriter.RecordFile, Record("../Sample.Rac/Sample.Rac.csproj"))
            .Write("examples/Sample/Sample.PHP/" + FileWriter.RecordFile, Record("../Sample.Rac/Sample.Rac.csproj"))
            .Write("examples/Other/Other.Rust/" + FileWriter.RecordFile, Record("../Other.Rac/Other.Rac.csproj"))
            // A record written before records named their specification.
            .Write("examples/Old/Old.PHP/" + FileWriter.RecordFile, """{ "component": "OLD" }""")
            // Dependencies and build files are not searched.
            .Write("examples/Sample/Sample.TypeScript/node_modules/dep/" + FileWriter.RecordFile, Record("../../../Sample.Rac/Sample.Rac.csproj"))
            .Write("examples/Sample/Sample.PHP/vendor/dep/" + FileWriter.RecordFile, Record("missing.csproj"));
        var found = ScaffoldRecords.Specifications(directory.Root, warning => Assert.Fail(warning));
        CollectionAssert.AreEqual(new[] { "examples/Other/Other.Rac/Other.Rac.csproj", Project }, found.Select(spec => Relative(directory, spec.Project)).ToArray());
        CollectionAssert.AreEqual(new[] { "examples/Sample/Sample.PHP", "examples/Sample/Sample.Python" }, found[1].Workspaces.Select(path => Relative(directory, path)).ToArray());
    }

    [TestMethod]
    public void AProjectThatCannotBeBuiltIsReportedAndSkipped()
    {
        using var directory = new TestDirectory();
        directory.Write("inside/Sample.PHP/" + FileWriter.RecordFile, Record("../Missing.Rac/Missing.Rac.csproj"))
            .Write("inside/Sample.Rust/" + FileWriter.RecordFile, Record("../../outside.csproj"))
            .Write("inside/Sample.Python/" + FileWriter.RecordFile, "{")
            .Write("inside/Sample.TypeScript/" + FileWriter.RecordFile, """{ "specification": 1 }""")
            .Write("outside.csproj", "<Project />");
        var warnings = new List<string>();
        Assert.AreEqual(0, ScaffoldRecords.Specifications(Path.Combine(directory.Root, "inside"), warnings.Add).Count);
        Assert.AreEqual(4, warnings.Count);
        Assert.IsTrue(warnings.Any(warning => warning.Contains("does not exist")));
        Assert.IsTrue(warnings.Any(warning => warning.Contains("which is outside")));
        Assert.AreEqual(2, warnings.Count(warning => warning.Contains("cannot be read")));
    }

    private static string Relative(TestDirectory directory, string path) => Path.GetRelativePath(directory.Root, path).Replace('\\', '/');
}
