using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RaC.Toolchain.Tests;

[TestClass]
public sealed class SpecificationTestsTests
{
    private static string Project(string items, string sdk = "Microsoft.NET.Sdk", string properties = "") =>
        $"""<Project Sdk="{sdk}"><PropertyGroup>{properties}</PropertyGroup><ItemGroup>{items}</ItemGroup></Project>""";

    // A specification of a product, as Saga.Rac of Saga.CSharp, the tests that name its criteria, and the projects around
    // them that are no such tests.
    private static TestWorkspace Workspace()
    {
        var workspace = new TestWorkspace();
        workspace.Write("src/Sdk/Sdk.csproj", Project(""));
        workspace.Write("src/Tool/Tool.csproj", Project(""));
        workspace.Write("examples/Spec/Spec.CSharp/Spec.CSharp.csproj", Project(""));
        workspace.Write("examples/Spec/Spec.Rac/Spec.Rac.csproj", Project("""
            <ProjectReference Include="..\..\..\src\Sdk\Sdk.csproj" />
            <ProjectReference Include="../Spec.CSharp/Spec.CSharp.csproj" />
            """));
        // Tests of the specification: they reference what it references, and nothing else.
        workspace.Write("tests/Spec.Tests/Spec.Tests.csproj", Project("""
            <PackageReference Include="MSTest.TestFramework" />
            <ProjectReference Include="../../examples/Spec/Spec.Rac/Spec.Rac.csproj" />
            <ProjectReference Include="../../examples/Spec/Spec.CSharp/Spec.CSharp.csproj" />
            """, properties: "<IsTestProject>true</IsTestProject>"));
        workspace.Write("tests/Sdk.Tests/Sdk.Tests.csproj", Project("""<ProjectReference Include="../../examples/Spec/Spec.Rac/Spec.Rac.csproj" />""",
            sdk: "MSTest.Sdk/4.0.0"));
        workspace.Write("tests/Package.Tests/Package.Tests.csproj", Project("""
            <PackageReference Include="Microsoft.NET.Test.Sdk" />
            <PackageReference Include="Spec.Rac" />
            """));
        // A test of the tool that reads the specification brings the tool.
        workspace.Write("tests/Tool.Tests/Tool.Tests.csproj", Project("""
            <ProjectReference Include="../../examples/Spec/Spec.Rac/Spec.Rac.csproj" />
            <ProjectReference Include="../../src/Tool/Tool.csproj" />
            """, properties: "<IsTestProject>true</IsTestProject>"));
        // A program that runs the specification is no test, and the product's own tests name no criterion.
        workspace.Write("tests/Checks/Checks.csproj", Project("""<ProjectReference Include="../../examples/Spec/Spec.Rac/Spec.Rac.csproj" />""",
            properties: "<OutputType>Exe</OutputType>"));
        workspace.Write("examples/Spec/Spec.CSharp.Tests/Spec.CSharp.Tests.csproj", Project("""
            <PackageReference Include="Microsoft.NET.Test.Sdk" />
            <ProjectReference Include="../Spec.CSharp/Spec.CSharp.csproj" />
            """));
        // What builds and installs write is not read.
        workspace.Write("tests/Spec.Tests/bin/Copy/Copy.Tests.csproj", Project("""<ProjectReference Include="../../../../examples/Spec/Spec.Rac/Spec.Rac.csproj" />""",
            properties: "<IsTestProject>true</IsTestProject>"));
        return workspace;
    }

    private static string Full(TestWorkspace workspace, string path) => Path.GetFullPath(Path.Combine(workspace.Root, path));

    [TestMethod]
    public void TheTestsOfASpecificationReferenceItAndNothingElseThatItDoesNot()
    {
        using var workspace = Workspace();
        var found = SpecificationTests.Find(workspace.Root, ["examples/Spec/Spec.Rac/Spec.Rac.csproj"], warning => Assert.Fail(warning));
        CollectionAssert.AreEqual(new[]
        {
            Full(workspace, "tests/Package.Tests/Package.Tests.csproj"),
            Full(workspace, "tests/Sdk.Tests/Sdk.Tests.csproj"),
            Full(workspace, "tests/Spec.Tests/Spec.Tests.csproj")
        }, found.ToArray());
    }

    [TestMethod]
    public void NoSpecificationHasNoTests()
    {
        using var workspace = Workspace();
        Assert.AreEqual(0, SpecificationTests.Find(workspace.Root, []).Count);
    }

    [TestMethod]
    public void ATestThatCannotBeFollowedIsLeftOutAndExplained()
    {
        using var workspace = Workspace();
        workspace.Write("tests/Shared.Tests/Shared.Tests.csproj", Project("""
            <ProjectReference Include="../../examples/Spec/Spec.Rac/Spec.Rac.csproj" />
            <ProjectReference Include="$(Shared)Shared.csproj" />
            """, properties: "<IsTestProject>true</IsTestProject>"));
        // A project file that cannot be read is no test that rac could build either.
        workspace.Write("tests/Broken/Broken.csproj", "<Project");
        var warnings = new List<string>();
        var found = SpecificationTests.Find(workspace.Root, [Full(workspace, "examples/Spec/Spec.Rac/Spec.Rac.csproj")], warnings.Add);
        Assert.HasCount(3, found);
        Assert.HasCount(1, warnings);
        StringAssert.Contains(warnings[0], "Shared.Tests.csproj tests a specification, but rac cannot follow what it references");
    }
}
