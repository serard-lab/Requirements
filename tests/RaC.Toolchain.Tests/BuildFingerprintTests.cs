using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RaC.Toolchain.Tests;

[TestClass]
public sealed class BuildFingerprintTests
{
    // A specification that references a library and takes a product of the workspace as a package, beside a project that
    // nothing references, with the host's build of each and a registry whose feed the container replaces.
    private static TestWorkspace Workspace()
    {
        var workspace = new TestWorkspace();
        workspace.Write("spec/Spec.Rac.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\lib\Lib.csproj" />
                <PackageReference Include="Product" />
                <PackageReference Include="Newtonsoft.Json" />
              </ItemGroup>
            </Project>
            """);
        workspace.Write("spec/Spec.cs", "");
        workspace.Write("spec/bin/Release/Spec.Rac.dll", "");
        workspace.Write("spec/obj/rac.inputs", "");
        workspace.Write("lib/Lib.csproj", """<Project Sdk="Microsoft.NET.Sdk" />""");
        workspace.Write("lib/Lib.cs", "");
        workspace.Write("products/Product/Product.csproj", """<Project Sdk="Microsoft.NET.Sdk" />""");
        workspace.Write("products/Product/Product.cs", "");
        workspace.Write("products/Directory.Build.props", "<Project />");
        workspace.Write("other/Other.csproj", """<Project Sdk="Microsoft.NET.Sdk" />""");
        workspace.Write("other/Other.cs", "");
        workspace.Write("other/Directory.Build.props", "<Project />");
        workspace.Write("Directory.Build.props", "<Project />");
        workspace.Write("global.json", "{}");
        workspace.Write("README.md", "");
        workspace.Write("Registries/.nuget/nuget.config", "<configuration />");
        workspace.Write("Registries/.nuget/feed/Product.1.0.0.nupkg", "");
        workspace.Write("Registries/.npm/feed/product-1.0.0.tgz", "");
        return workspace;
    }

    private static BuildFingerprint Print(TestWorkspace workspace, string setting = "dotnet build") =>
        BuildFingerprint.Compute(workspace.Root, ["spec/Spec.Rac.csproj"], ["Registries/.nuget", "missing"], ["Registries/.nuget/feed"], [setting]);

    private static void Touch(TestWorkspace workspace, string path)
    {
        var file = Path.Combine(workspace.Root, path);
        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddSeconds(1));
    }

    [TestMethod]
    public void TheProjectsAreThoseReferencedOrMadeIntoAPackageOfTheWorkspace()
    {
        using var workspace = Workspace();
        var print = Print(workspace);
        CollectionAssert.AreEqual(new[] { "lib/Lib.csproj", "products/Product/Product.csproj", "spec/Spec.Rac.csproj" }, print.Projects.ToArray());
        StringAssert.Matches(print.Value, new("^[0-9a-f]{16}$"));
        // The sources and project files of the three projects, the files that MSBuild and NuGet find above them, and the registry.
        Assert.AreEqual(10, print.Files);
        Assert.AreEqual(print.Value, Print(workspace).Value);
    }

    [TestMethod]
    [DataRow("lib/Lib.cs")]
    [DataRow("products/Product/Product.cs")]
    [DataRow("products/Directory.Build.props")]
    [DataRow("spec/Spec.Rac.csproj")]
    [DataRow("Directory.Build.props")]
    [DataRow("global.json")]
    [DataRow("Registries/.nuget/nuget.config")]
    public void AChangeToWhatTheBuildReadsChangesTheFingerprint(string path)
    {
        using var workspace = Workspace();
        var before = Print(workspace).Value;
        Touch(workspace, path);
        Assert.AreNotEqual(before, Print(workspace).Value);
    }

    [TestMethod]
    [DataRow("README.md")]
    [DataRow("other/Other.cs")]
    [DataRow("other/Directory.Build.props")]
    [DataRow("spec/bin/Release/Spec.Rac.dll")]
    [DataRow("spec/obj/rac.inputs")]
    [DataRow("Registries/.nuget/feed/Product.1.0.0.nupkg")]
    [DataRow("Registries/.npm/feed/product-1.0.0.tgz")]
    public void AChangeToWhatTheBuildDoesNotReadKeepsTheFingerprint(string path)
    {
        using var workspace = Workspace();
        var before = Print(workspace).Value;
        Touch(workspace, path);
        Assert.AreEqual(before, Print(workspace).Value);
    }

    [TestMethod]
    public void ANewOrRemovedFileOrAnotherSettingChangesTheFingerprint()
    {
        using var workspace = Workspace();
        var before = Print(workspace).Value;
        workspace.Write("spec/More.cs", "");
        var added = Print(workspace).Value;
        Assert.AreNotEqual(before, added);
        File.Delete(Path.Combine(workspace.Root, "lib", "Lib.cs"));
        Assert.AreNotEqual(added, Print(workspace).Value);
        Assert.AreNotEqual(Print(workspace).Value, Print(workspace, "dotnet build -c Debug").Value);
    }

    [TestMethod]
    public void AProjectThatCannotBeFollowedIsExplained()
    {
        using var workspace = Workspace();
        workspace.Write("lib/Lib.csproj", """<Project><ItemGroup><ProjectReference Include="$(Shared)Shared.csproj" /></ItemGroup></Project>""");
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => Print(workspace)).Message,
            "lib/Lib.csproj names $(Shared)Shared.csproj through a property, an item or a wildcard");
        workspace.Write("lib/Lib.csproj", """<Project><ItemGroup><ProjectReference Include="../gone/Gone.csproj" /></ItemGroup></Project>""");
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => Print(workspace)).Message, "Gone.csproj cannot be read");
    }

    [TestMethod]
    public void ASolutionGivesItsProjects()
    {
        using var workspace = new TestWorkspace();
        var solution = workspace.Write("All.slnx", """<Solution><Folder Name="/src/"><Project Path="src/A/A.csproj" /></Folder><Project Path="B\B.csproj" /></Solution>""");
        CollectionAssert.AreEqual(new[] { Path.Combine(workspace.Root, "src", "A", "A.csproj"), Path.Combine(workspace.Root, "B", "B.csproj") },
            BuildFingerprint.SolutionProjects(solution).ToArray());
        Assert.ThrowsExactly<InvalidDataException>(() => BuildFingerprint.SolutionProjects(workspace.Write("All.sln", "")));
        Assert.ThrowsExactly<InvalidDataException>(() => BuildFingerprint.SolutionProjects(Path.Combine(workspace.Root, "Missing.slnx")));
    }
}
