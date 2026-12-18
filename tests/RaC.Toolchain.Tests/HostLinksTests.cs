using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RaC.Toolchain.Tests;

[TestClass]
public sealed class HostLinksTests
{
    [TestMethod]
    public void ALinkPointsIntoTheWorkspaceFromItsFolderOrFromWork()
    {
        using var workspace = new TestWorkspace();
        workspace.Write(HostLinks.List, string.Join('\n',
            "node_modules/@rac-local/builder\t../../packages/builder",
            "node_modules/.bin/tsc\t/work/node_modules/typescript/bin/tsc",
            "node_modules/outside\t../../../elsewhere",
            "node_modules/system\t/usr/bin/node",
            "not a link"));
        string In(string path) => Path.GetFullPath(Path.Combine(workspace.Root, path));

        CollectionAssert.AreEqual(new (string, string?)[]
        {
            (In("node_modules/@rac-local/builder"), In("packages/builder")),
            (In("node_modules/.bin/tsc"), In("node_modules/typescript/bin/tsc")),
            (In("node_modules/outside"), null),
            (In("node_modules/system"), null)
        }, HostLinks.Read(workspace.Root).ToArray());
    }

    [TestMethod]
    public void NoListMeansNoLink()
    {
        using var workspace = new TestWorkspace();
        Assert.IsFalse(HostLinks.Read(workspace.Root).Any());
    }

    [TestMethod]
    public void TheStepListsTheLinksOfEachFolder() =>
        CollectionAssert.AreEqual(new[] { "sh", "-c", $"find 'node_modules' 'vendor' -type l -printf '%p\\t%l\\n' > {HostLinks.List}" },
            HostLinks.ListStep(["node_modules", "vendor"]).Command);
}
