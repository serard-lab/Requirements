using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Scaffold.Files;

namespace RaC.Scaffold.Tests;

/// <summary>Who owns a file decides what a rerun does to it.</summary>
[TestClass]
public sealed class FileWriterTests
{
    private static readonly WorkspaceOrigin Origin = new("SAMPLE", "rust/rust1100/nextest", "1.0.0");
    private const string Test = "tests/ac_one_001.rs", Ids = "src/ids.rs";

    private static FilePlan Plan(string ids = "ids 1\n", params PlannedFile[] more) => new(
        [new(Test, "fails\n", "SAMPLE:AC-ONE-001"), new(Ids, ids, null, FileOwnership.Generated), .. more]);

    private static FileWriter Writer(TestDirectory directory) => new(directory.Root, Origin);
    private static string Read(TestDirectory directory, string path) => File.ReadAllText(Path.Combine(directory.Root, path));
    private static FileAction Action(IEnumerable<FileChange> changes, string path) => changes.Single(change => change.Path == path).Action;

    private static Dictionary<string, string> Snapshot(TestDirectory directory) => Directory.EnumerateFiles(directory.Root, "*", SearchOption.AllDirectories)
        .ToDictionary(file => file, file => $"{File.GetLastWriteTimeUtc(file).Ticks} {File.ReadAllText(file)}");

    [TestMethod]
    public void PreviewWritesNothing()
    {
        using var directory = new TestDirectory();
        var absent = Path.Combine(directory.Root, "absent");
        Assert.IsTrue(new FileWriter(absent, Origin).Preview(Plan()).All(change => change.Action == FileAction.Create));
        Assert.IsFalse(Directory.Exists(absent));

        directory.Write(Test, "mine");
        var before = Snapshot(directory);
        Assert.AreEqual(FileAction.Preserve, Action(Writer(directory).Preview(Plan()), Test));
        CollectionAssert.AreEquivalent(before, Snapshot(directory));
    }

    [TestMethod]
    public void ASecondRunWritesNothing()
    {
        using var directory = new TestDirectory();
        Writer(directory).Apply(Plan());
        Assert.AreEqual("fails\n", Read(directory, Test));
        var before = Snapshot(directory);
        Assert.IsTrue(Writer(directory).Apply(Plan()).All(change => change.Action == FileAction.Preserve));
        CollectionAssert.AreEquivalent(before, Snapshot(directory));
        Assert.IsFalse(before.Keys.Any(file => file.EndsWith(".rac-tmp", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ANewCriterionLeavesWrittenTestsAlone()
    {
        using var directory = new TestDirectory();
        Writer(directory).Apply(Plan());
        directory.Write(Test, "passes\n");
        var changes = Writer(directory).Apply(Plan("ids 2\n", new PlannedFile("tests/ac_one_002.rs", "fails\n", "SAMPLE:AC-ONE-002")));
        Assert.AreEqual(FileAction.Preserve, Action(changes, Test));
        Assert.AreEqual(FileAction.Update, Action(changes, Ids));
        Assert.AreEqual(FileAction.Create, Action(changes, "tests/ac_one_002.rs"));
        Assert.AreEqual("passes\n", Read(directory, Test));
        Assert.AreEqual("ids 2\n", Read(directory, Ids));
    }

    [TestMethod]
    public void AnEditedGeneratedFileBlocksEveryWrite()
    {
        using var directory = new TestDirectory();
        Writer(directory).Apply(Plan());
        directory.Write(Ids, "edited\n");
        var before = Snapshot(directory);
        var changes = Writer(directory).Apply(Plan("ids 2\n", new PlannedFile("new.rs", "new\n")));
        Assert.AreEqual(FileAction.Conflict, Action(changes, Ids));
        CollectionAssert.AreEquivalent(before, Snapshot(directory));
    }

    [TestMethod]
    public void AFileThatRacDidNotWriteIsNotReplaced()
    {
        using var directory = new TestDirectory();
        directory.Write(Ids, "someone else's\n");
        Assert.AreEqual(FileAction.Conflict, Action(Writer(directory).Apply(Plan()), Ids));
        Assert.IsFalse(File.Exists(Path.Combine(directory.Root, Test)));
    }

    [TestMethod]
    public void LineEndingsFromGitAreNotAnEdit()
    {
        using var directory = new TestDirectory();
        Writer(directory).Apply(Plan());
        directory.Write(Ids, "ids 1\r\n");
        Assert.AreEqual(FileAction.Preserve, Action(Writer(directory).Preview(Plan()), Ids));
        Assert.AreEqual(FileAction.Update, Action(Writer(directory).Apply(Plan("ids 2\n")), Ids));
    }

    [TestMethod]
    public void ARetiredCriterionIsTheUsersDecision()
    {
        using var directory = new TestDirectory();
        Writer(directory).Apply(Plan());
        FilePlan retired = new([new(Ids, "ids 0\n", null, FileOwnership.Generated)]);
        var conflict = Writer(directory).Apply(retired).Single(change => change.Path == Test);
        Assert.AreEqual(FileAction.Conflict, conflict.Action);
        StringAssert.Contains(conflict.Reason, "no longer has SAMPLE:AC-ONE-001");
        Assert.AreEqual("ids 1\n", Read(directory, Ids));

        File.Delete(Path.Combine(directory.Root, Test));
        Assert.AreEqual(FileAction.Update, Action(Writer(directory).Apply(retired), Ids));
        Assert.AreEqual("ids 0\n", Read(directory, Ids));
    }

    [TestMethod]
    public void AWorkspaceHasOneComponentAndOneTarget()
    {
        using var directory = new TestDirectory();
        Writer(directory).Apply(Plan());
        foreach (var other in new[] { Origin with { Component = "OTHER" }, Origin with { Profile = "php/php85/phpunit" } })
            StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => new FileWriter(directory.Root, other).Preview(Plan())).Message, "holds the rust workspace of SAMPLE");
        // A later version of the same target takes the workspace over.
        Assert.AreEqual(FileAction.Preserve, Action(new FileWriter(directory.Root, Origin with { Profile = "rust/rust1200/nextest" }).Preview(Plan()), Ids));
    }

    [TestMethod]
    [DataRow("{")]
    [DataRow("{}")]
    [DataRow("null")]
    public void ABrokenRecordIsReported(string record)
    {
        using var directory = new TestDirectory();
        directory.Write(FileWriter.RecordFile, record);
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => Writer(directory).Preview(Plan())).Message, FileWriter.RecordFile);
    }

    [TestMethod]
    public void AFolderAndAFileInTheWayAreConflicts()
    {
        using var directory = new TestDirectory();
        directory.Write("tests", "a file").Write(Ids + "/x", "a folder");
        var changes = Writer(directory).Apply(Plan());
        StringAssert.Contains(changes.Single(change => change.Path == Test).Reason, "'tests' is a file");
        StringAssert.Contains(changes.Single(change => change.Path == Ids).Reason, "A folder has this name");
    }
}
