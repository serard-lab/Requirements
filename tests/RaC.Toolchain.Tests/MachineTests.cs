using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RaC.Toolchain.Tests;

[TestClass]
public sealed class MachineTests
{
    private const long GiB = 1 << 30;
    private static readonly MachineSettings Wanted = new() { Name = "rac", Cpus = 8, Memory = "12GiB", Disk = "100GiB", Rootful = false };
    private static string List(string provider) => $$"""[{"Name":"other","VMType":"{{provider}}"},{"Name":"rac","VMType":"{{provider}}"}]""";
    private const string Inspect = """[{"Name":"rac","State":"stopped","Rootful":true,"Resources":{"CPUs":6,"Memory":2048,"DiskSize":50}}]""";

    [TestMethod]
    public void AMachineThatIsLargeEnoughMatches()
    {
        // A system reports a little less memory than its machine was given.
        var actual = new MachineState("rac", "hyperv", true, false, 12, (long)(11.6 * GiB), 200 * GiB);
        Assert.AreEqual(0, Machine.Compare(Wanted, actual).Count);
        Assert.AreEqual(0, Machine.ApplyCommands(actual, []).Count);
    }

    [TestMethod]
    public void PodmanCanFixAMachineOfItsOwn()
    {
        var actual = Machine.Read(List("hyperv"), Inspect, "rac", null);
        var differences = Machine.Compare(Wanted, actual);
        CollectionAssert.AreEqual(new[] { "rootful", "cpus", "memory", "disk" }, differences.Select(d => d.Setting).ToArray());
        var commands = Machine.ApplyCommands(actual, differences).Select(c => string.Join(' ', c)).ToArray();
        CollectionAssert.AreEqual(new[] { "machine set --rootful=false --cpus 8 --memory 12288 --disk-size 100 rac" }, commands);
        Assert.AreEqual(3, Machine.ApplyCommands(actual with { Running = true }, differences).Count, "A running machine is stopped, changed and started.");
        Assert.IsNull(Machine.WslConfig(Wanted, actual, differences));
    }

    [TestMethod]
    public void WslCapacityIsOnlyKnownWhileRunningAndNotChangedByPodman()
    {
        var stopped = Machine.Read(List("wsl"), Inspect, "rac", null);
        Assert.IsNull(stopped.Cpus, "Podman's record of a WSL machine is not its real size.");
        CollectionAssert.AreEqual(new[] { "rootful" }, Machine.Compare(Wanted, stopped).Select(d => d.Setting).ToArray());

        var small = stopped with { Running = true, Rootful = false, Cpus = 4, Memory = 4 * GiB };
        var differences = Machine.Compare(Wanted, small);
        Assert.AreEqual(0, Machine.ApplyCommands(small, differences).Count);
        Assert.AreEqual("[wsl2]\nprocessors=8\nmemory=12288MB", Machine.WslConfig(Wanted, small, differences));
    }

    [TestMethod]
    public void CreatingAMachineKeepsTheDefaultConnection()
    {
        Assert.AreEqual("machine init --update-connection=false --provider hyperv --cpus 8 --memory 12288 --disk-size 100 rac",
            string.Join(' ', Machine.CreateCommand(Wanted with { Provider = "hyperv" })));
        Assert.IsTrue(Machine.Exists(List("wsl"), "rac"));
        Assert.IsFalse(Machine.Exists(List("wsl"), "ra"));
    }
}
