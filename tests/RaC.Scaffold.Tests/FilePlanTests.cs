using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Files;

namespace RaC.Scaffold.Tests;

[TestClass]
public sealed class FilePlanTests
{
    private static FilePlan Plan(params string[] paths) => new(paths.Select(path => new PlannedFile(path, "")));

    [TestMethod]
    [DataRow("", "is empty")]
    [DataRow("/etc/a", "is absolute")]
    [DataRow("C:/a", "is absolute")]
    [DataRow("C:a", "is absolute")]
    [DataRow("../a", "'..' parts")]
    [DataRow("a/../../b", "'..' parts")]
    [DataRow("a//b", "must not contain empty")]
    [DataRow("a/", "must not contain empty")]
    [DataRow("..\\a", "Windows does not allow")]
    [DataRow("ab:stream", "Windows does not allow")]
    [DataRow("a\nb", "Windows does not allow")]
    [DataRow("a./b", "ends with a dot")]
    [DataRow("a ", "ends with a dot or a space")]
    [DataRow("src/aux.rs", "Windows reserves, 'aux.rs'")]
    [DataRow("con/a", "Windows reserves")]
    [DataRow("NUL", "Windows reserves")]
    [DataRow("Com1.test.ts", "Windows reserves")]
    [DataRow("lpt².txt", "Windows reserves")]
    [DataRow(".Git/hooks/pre-commit", "Git folder")]
    public void UnsafePathsAreRefused(string path, string message) =>
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => Plan(path)).Message, message);

    [TestMethod]
    public void OrdinaryPathsAreAccepted() =>
        Assert.HasCount(6, Plan("console.ts", "src/auxiliary.rs", "COM10", ".gitignore", "a/b", "a/c d").Files);

    [TestMethod]
    [DataRow("a/b", "a/b", "'a/b' is planned twice")]
    [DataRow("a/b", "a/B", "differ only by case")]
    [DataRow("Tests/a", "tests/b", "differ only by case")]
    [DataRow("a", "a/b", "as a file and as a folder")]
    public void CollisionsAreRefused(string first, string second, string message)
    {
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => Plan(first, second)).Message, message);
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => Plan(second, first)).Message, message);
    }

    [TestMethod]
    public void EveryProblemIsListed()
    {
        var message = Assert.ThrowsExactly<InvalidDataException>(() => Plan("../a", "nul", "b", "B")).Message;
        Assert.HasCount(3, message.Split(Environment.NewLine), message);
    }

    [TestMethod]
    public void PreviewWritesNothing()
    {
        using var directory = new TestDirectory();
        var absent = Path.Combine(directory.Root, "absent");
        var plan = Plan("a/b", "c");
        FileChange[] expected = [new("a/b", FileAction.Create), new("c", FileAction.Create)];
        CollectionAssert.AreEqual(expected, new FileWriter(absent).Preview(plan).ToArray());
        Assert.IsFalse(Directory.Exists(absent));

        directory.Write("c", "mine");
        expected[1] = new("c", FileAction.Preserve);
        CollectionAssert.AreEqual(expected, new FileWriter(directory.Root).Preview(plan).ToArray());
        CollectionAssert.AreEqual(new[] { Path.Combine(directory.Root, "c") }, Directory.GetFileSystemEntries(directory.Root));
        Assert.AreEqual("mine", File.ReadAllText(Path.Combine(directory.Root, "c")));
    }
}
